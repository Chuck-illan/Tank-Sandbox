/// <summary>
/// Terrain-aware procedural map generator. The dependency is INVERTED vs the old fixed-zone system:
///   1. Select a biome deterministically from the seed (BiomeSelector).
///   2. Generate ONE continuous landscape from that biome with cellular automata (no zone rectangles,
///      no empty bands) — ground (Perlin + smoothing), water + obstacles (CA + cluster cleanup).
///   3. Analyse the terrain (TacticalAnalyzer): defensibility, chokepoints, cover, openness, distance.
///   4. Place strategically (StrategicPlacer + DifficultyProfile): spawn, enemy base, objective,
///      extraction, approach vector, turret/enemy/cover positions — difficulty-scaled.
///   5. Label descriptive output regions, guarantee spawn->objective->extraction connectivity, commit.
/// Everything is deterministic from the seed. Stable seams (MapData spawn/objective/extraction,
/// MapGeneratedEvent, WorldManager queries) are unchanged. Generate(seed, difficulty) is the Stage 5 seam.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.World
{
    [RequireComponent(typeof(WorldManager))]
    public class MapGenerator : MonoBehaviour
    {
        [Header("Config")]
        [SerializeField] private MapGenerationConfig _config;
        [SerializeField] private WorldManager _worldManager;

        [Header("Generation Options")]
        [SerializeField] private bool _overrideSeed = false;
        [SerializeField] private int _seedOverride = 0;
        [Tooltip("Generate automatically on Play — WorldManager's data layers aren't serialised.")]
        [SerializeField] private bool _generateOnStart = true;
        [Tooltip("Corridor half-width carved for the connectivity guarantee (1 => 3-cell-wide).")]
        [SerializeField] private int _corridorHalfWidth = 1;

        // Working buffers (cell-indexed). Rebuilt each generation.
        private BlockDefinition[,] _terrain;
        private BlockDefinition[,] _obstacle;
        private bool[,] _passable;
        private bool[,] _breakable;

        private MapData _lastResult;
        private TacticalAnalyzer _lastAnalyzer;
        public MapData LastResult => _lastResult;

        private WorldManager World => _worldManager != null ? _worldManager : WorldManager.Instance;

        private void Start()
        {
            if (_generateOnStart && Application.isPlaying)
                Generate();
        }

        /// <summary>Generates using the config's seed + difficulty.</summary>
        [ContextMenu("Generate Map")]
        public void Generate()
        {
            int seed = _overrideSeed ? _seedOverride : (_config != null ? _config.seed : 0);
            float difficulty = _config != null ? _config.difficulty : 0.5f;
            Generate(seed, difficulty);
        }

        /// <summary>Picks a fresh random seed and regenerates — quick variety while eyeballing placement.</summary>
        [ContextMenu("Reroll Seed & Generate")]
        public void RerollAndGenerate()
        {
            _overrideSeed = true;
            _seedOverride = new System.Random().Next(int.MinValue, int.MaxValue);
            Generate();
        }

        /// <summary>
        /// Stage 5 seam: generate a specific seed at a specific difficulty (0..1). The per-level
        /// difficulty source will be LevelController later; for now config.difficulty is the stub.
        /// </summary>
        public void Generate(int seed, float difficulty, BiomeDefinition forcedBiome = null)
        {
            if (_config == null) { Debug.LogError("[MapGenerator] No MapGenerationConfig assigned."); return; }
            if (World == null)   { Debug.LogError("[MapGenerator] No WorldManager available."); return; }
            if (World.Registry != null) World.Registry.Initialize();

            // LevelController may pass a per-level forced biome; else fall back to the config's.
            BiomeDefinition biome = BiomeSelector.Select(seed, _config.biomes,
                forcedBiome != null ? forcedBiome : _config.forcedBiome);
            if (biome == null) { Debug.LogError("[MapGenerator] No biome available (assign biomes on the config)."); return; }
            EventBus.Publish(new BiomeSelectedEvent { BiomeId = biome.biomeId, Seed = seed });

            int w = _config.width, h = _config.height;
            _terrain   = new BlockDefinition[w, h];
            _obstacle  = new BlockDefinition[w, h];
            _passable  = new bool[w, h];
            _breakable = new bool[w, h];

            var rng = new System.Random(seed);
            float offsetX = (float)rng.NextDouble() * 10000f;
            float offsetY = (float)rng.NextDouble() * 10000f;

            // ── 2. Terrain-first, biome-driven, whole-map CA ──
            BuildBorder(w, h);
            int caIters = biome.caIterationsOverride > 0 ? biome.caIterationsOverride : _config.caIterations;
            bool[,] obstacleMap = BuildCellularMap(w, h, rng, ObstacleFill(biome), caIters);
            bool[,] waterMap    = BuildCellularMap(w, h, rng, WaterFill(biome), caIters);
            RemoveSmallClusters(obstacleMap, w, h, _config.minObstacleClusterSize);
            RemoveSmallClusters(waterMap, w, h, _config.minWaterClusterSize);

            AssignGround(w, h, biome, offsetX, offsetY);
            SmoothGround(w, h);
            ApplyWaterAndObstacles(w, h, biome, waterMap, obstacleMap, rng);
            RecomputePassable(w, h);

            // ── 3. Tactical analysis ──
            var analyzer = new TacticalAnalyzer(_passable, _breakable,
                _config.defensibilityRadius, _config.chokepointRadius, _config.coverRadius);
            analyzer.Analyze();
            _lastAnalyzer = analyzer;

            // ── 4. Strategic placement ──
            ResolvedDifficulty profile = _config.difficultyProfile != null
                ? _config.difficultyProfile.Resolve(difficulty)
                : FallbackDifficulty(difficulty);
            var placementRng = new System.Random(unchecked(seed * 19349663));
            var placer = new StrategicPlacer(analyzer, profile, IsNavigable, w, h, placementRng);
            StrategicPlacer.PlacementResult placement = placer.Place();

            // Stamp extra cover (breakable) around the base before connectivity.
            StampExtraCover(biome, placement);

            // ── 5. Build result + guarantee connectivity ──
            var result = new MapData { Seed = seed, Biome = biome, Difficulty = profile.Difficulty };
            result.SpawnCell = placement.SpawnCell;
            result.ObjectiveCell = placement.ObjectiveCell;
            result.ExtractionCell = placement.ExtractionCell;
            result.EnemyBaseCell = placement.BaseCell;
            result.ApproachVector = placement.ApproachDir;

            ClearAreaForGameplay(result.SpawnCell, 1);
            ClearAreaForGameplay(result.ObjectiveCell, 1);
            ClearAreaForGameplay(result.ExtractionCell, 1);

            EnsureConnectivity(result.SpawnCell, result.ObjectiveCell);
            EnsureConnectivity(result.SpawnCell, result.ExtractionCell);

            AssignRegions(result, placement, analyzer);
            CommitToWorld(w, h);
            FinalizeResult(result, placement);

            _lastResult = result;

            EventBus.Publish(new MapGeneratedEvent
            {
                Seed = seed,
                SpawnPoint = result.SpawnPoint,
                ObjectivePoint = result.ObjectivePoint,
                ExtractionPoint = result.ExtractionPoint
            });

            Debug.Log($"[MapGenerator] {w}x{h} seed {seed}, biome '{biome.displayName}', difficulty {profile.Difficulty:0.00}. " +
                      $"Spawn {result.SpawnCell}, Base {result.EnemyBaseCell}, turrets {placement.TurretCells.Count}, enemies {placement.EnemyCells.Count}.");
        }

        // ── Biome-driven fill ─────────────────────────────────────────────────

        private float ObstacleFill(BiomeDefinition biome)
        {
            if (biome.caObstacleFillOverride > 0f) return biome.caObstacleFillOverride;
            return Mathf.Lerp(_config.caObstacleFillMin, _config.caObstacleFillMax, Mathf.Clamp01(biome.obstacleDensity));
        }

        private float WaterFill(BiomeDefinition biome)
            => biome.waterBlock != null ? Mathf.Clamp01(biome.waterAmount) : 0f;

        // ── Terrain CA ────────────────────────────────────────────────────────

        private void BuildBorder(int w, int h)
        {
            if (_config.borderBlock == null) return;
            for (int x = 0; x < w; x++) { SetObstacle(x, 0, _config.borderBlock); SetObstacle(x, h - 1, _config.borderBlock); }
            for (int y = 0; y < h; y++) { SetObstacle(0, y, _config.borderBlock); SetObstacle(w - 1, y, _config.borderBlock); }
        }

        private bool[,] BuildCellularMap(int w, int h, System.Random rng, float fillChance, int iterations)
        {
            var map = new bool[w, h];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    double roll = rng.NextDouble(); // consume per interior cell — deterministic
                    if (fillChance > 0f && roll < fillChance) map[x, y] = true;
                }
            SmoothCellular(map, w, h, iterations, _config.caBirthLimit, _config.caSurvivalLimit);
            return map;
        }

        private void SmoothCellular(bool[,] map, int w, int h, int iterations, int birth, int survival)
        {
            for (int it = 0; it < iterations; it++)
            {
                var next = new bool[w, h];
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        int solid = CountSolidNeighbours(map, w, h, x, y);
                        next[x, y] = map[x, y] ? solid >= survival : solid >= birth;
                    }
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                        map[x, y] = next[x, y];
            }
        }

        private int CountSolidNeighbours(bool[,] map, int w, int h, int cx, int cy)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx <= 0 || ny <= 0 || nx >= w - 1 || ny >= h - 1) { count++; continue; }
                    if (map[nx, ny]) count++;
                }
            return count;
        }

        private void RemoveSmallClusters(bool[,] map, int w, int h, int minSize)
        {
            if (minSize <= 1) return;
            var visited = new bool[w, h];
            var region = new List<Vector2Int>();
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    if (!map[x, y] || visited[x, y]) continue;
                    region.Clear();
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(new Vector2Int(x, y));
                    visited[x, y] = true;
                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        region.Add(c);
                        foreach (var d in dirs)
                        {
                            int nx = c.x + d.x, ny = c.y + d.y;
                            if (nx <= 0 || ny <= 0 || nx >= w - 1 || ny >= h - 1) continue;
                            if (map[nx, ny] && !visited[nx, ny]) { visited[nx, ny] = true; queue.Enqueue(new Vector2Int(nx, ny)); }
                        }
                    }
                    if (region.Count < minSize)
                        foreach (var c in region) map[c.x, c.y] = false;
                }
        }

        // ── Terrain assignment ────────────────────────────────────────────────

        private void AssignGround(int w, int h, BiomeDefinition biome, float offsetX, float offsetY)
        {
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    if (_obstacle[x, y] == null)
                    {
                        float noise = Mathf.Clamp01(Mathf.PerlinNoise(
                            (x + offsetX) * _config.terrainNoiseScale, (y + offsetY) * _config.terrainNoiseScale));
                        _terrain[x, y] = biome.PickGround(noise);
                    }
        }

        private void SmoothGround(int w, int h)
        {
            for (int it = 0; it < _config.terrainSmoothingIterations; it++)
            {
                var next = (BlockDefinition[,])_terrain.Clone();
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        if (_obstacle[x, y] != null) continue;
                        var ground = _terrain[x, y];
                        if (ground == null || IsImpassableTerrain(ground)) continue;
                        var majority = MajorityGround(x, y, w, h);
                        if (majority != null) next[x, y] = majority;
                    }
                _terrain = next;
            }
        }

        private BlockDefinition MajorityGround(int cx, int cy, int w, int h)
        {
            var counts = new Dictionary<BlockDefinition, int>();
            BlockDefinition best = null;
            int bestCount = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 1 || ny < 1 || nx >= w - 1 || ny >= h - 1) continue;
                    if (_obstacle[nx, ny] != null) continue;
                    var t = _terrain[nx, ny];
                    if (t == null || IsImpassableTerrain(t)) continue;
                    counts.TryGetValue(t, out int c); c++; counts[t] = c;
                    if (c > bestCount) { bestCount = c; best = t; }
                }
            return best;
        }

        private void ApplyWaterAndObstacles(int w, int h, BiomeDefinition biome,
            bool[,] waterMap, bool[,] obstacleMap, System.Random rng)
        {
            // Depth-by-distance-to-shore (zero RNG): build the shore-distance field over the finished
            // water mask, then shallow/deep falls out by threshold. Skipped when the biome has no shallow
            // block (all-deep fallback). Small puddles end up entirely shallow (no cell is far enough from
            // shore); large bodies get deep cores with shallow margins that scale with the body's size.
            int margin = biome.shallowMarginOverride > 0 ? biome.shallowMarginOverride : _config.shallowMarginCells;
            int[,] shoreDist = biome.shallowWaterBlock != null
                ? ComputeShoreDistance(waterMap, obstacleMap, w, h) : null;

            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    if (_obstacle[x, y] != null) continue; // border
                    if (obstacleMap[x, y])
                    {
                        var block = ObstacleBlockFor(biome, rng);
                        if (block != null)
                        {
                            _obstacle[x, y] = block;
                            if (block is BreakableBlockDefinition) _breakable[x, y] = true;
                        }
                    }
                    else if (waterMap[x, y] && biome.waterBlock != null)
                    {
                        _terrain[x, y] = ClassifyWaterBlock(x, y, biome, shoreDist, margin);
                    }
                }
        }

        /// <summary>
        /// Multi-source BFS distance transform: every painted-water cell's 4-connected distance to the
        /// nearest non-water cell (land / obstacle / border = sources at distance 0). Pure function of the
        /// finished masks — consumes ZERO RNG, so it is reproducible from the seed.
        /// </summary>
        private static int[,] ComputeShoreDistance(bool[,] waterMap, bool[,] obstacleMap, int w, int h)
        {
            var dist = new int[w, h];
            var queue = new Queue<Vector2Int>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (IsPaintedWater(x, y, w, h, waterMap, obstacleMap)) dist[x, y] = -1; // unfilled water
                    else { dist[x, y] = 0; queue.Enqueue(new Vector2Int(x, y)); } // shore source
                }

            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in dirs)
                {
                    int nx = c.x + d.x, ny = c.y + d.y;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    if (dist[nx, ny] == -1) { dist[nx, ny] = dist[c.x, c.y] + 1; queue.Enqueue(new Vector2Int(nx, ny)); }
                }
            }
            return dist;
        }

        /// <summary>True if the cell ends up painted as water (interior, in the water mask, not overridden by an obstacle).</summary>
        private static bool IsPaintedWater(int x, int y, int w, int h, bool[,] waterMap, bool[,] obstacleMap)
            => x >= 1 && y >= 1 && x < w - 1 && y < h - 1 && waterMap[x, y] && !obstacleMap[x, y];

        /// <summary>Shallow within <paramref name="margin"/> cells of shore, deep beyond; all-deep when no shallow block.</summary>
        private static BlockDefinition ClassifyWaterBlock(int x, int y, BiomeDefinition biome, int[,] shoreDist, int margin)
        {
            if (biome.shallowWaterBlock == null || shoreDist == null) return biome.waterBlock;
            return shoreDist[x, y] <= margin ? biome.shallowWaterBlock : biome.waterBlock;
        }

        private void RecomputePassable(int w, int h)
        {
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    _passable[x, y] = _obstacle[x, y] == null && !IsImpassableTerrain(_terrain[x, y]);
        }

        private BlockDefinition ObstacleBlockFor(BiomeDefinition biome, System.Random rng)
        {
            if (biome.obstaclePalette == null || biome.obstaclePalette.Count == 0) return null;
            return biome.obstaclePalette[rng.Next(biome.obstaclePalette.Count)];
        }

        // ── Strategic outputs ─────────────────────────────────────────────────

        private void StampExtraCover(BiomeDefinition biome, StrategicPlacer.PlacementResult placement)
        {
            var cover = FirstBreakable(biome);
            if (cover == null) return;
            foreach (var cell in placement.CoverCells)
            {
                if (!InInterior(cell.x, cell.y)) continue;
                if (placement.TurretCells.Contains(cell) || placement.EnemyCells.Contains(cell)) continue;
                _obstacle[cell.x, cell.y] = cover;
                _breakable[cell.x, cell.y] = true;
                _passable[cell.x, cell.y] = false;
            }
        }

        private void AssignRegions(MapData result, StrategicPlacer.PlacementResult placement, TacticalAnalyzer analyzer)
        {
            // Whole-map open field (baseline descriptor).
            result.Regions.Add(new ZoneDefinition("Open Field", ZoneType.OpenField,
                new RectInt(1, 1, _config.width - 2, _config.height - 2)));

            // Enemy base region around the base centre.
            int br = 9;
            var b = placement.BaseCell;
            result.Regions.Add(new ZoneDefinition("Enemy Base", ZoneType.EnemyBase,
                new RectInt(b.x - br, b.y - br, br * 2, br * 2)));

            // Canyon regions at the strongest chokepoints.
            var chokes = analyzer.GetTopScoringCells(c => analyzer.GetChokepoint(c), 3,
                c => analyzer.GetChokepoint(c) > 0.3f);
            foreach (var c in chokes)
                result.Regions.Add(new ZoneDefinition("Canyon", ZoneType.Canyon,
                    new RectInt(c.x - 2, c.y - 2, 4, 4)));
        }

        // ── Connectivity ──────────────────────────────────────────────────────

        private void EnsureConnectivity(Vector3Int from, Vector3Int to)
        {
            if (FloodReaches(from, to, IsNavigable)) return;
            Debug.LogWarning($"[MapGenerator] {from} -> {to} not navigable — carving a corridor.");
            CarveCorridor(from, to, _corridorHalfWidth);
            if (!FloodReaches(from, to, IsNavigable))
                Debug.LogError($"[MapGenerator] Failed to connect {from} -> {to}.");
        }

        private void CommitToWorld(int w, int h)
        {
            World.ClearWorld();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    if (_obstacle[x, y] != null) World.PlaceBlock(cell, _obstacle[x, y]);
                    else if (_terrain[x, y] != null) World.PlaceBlock(cell, _terrain[x, y]);
                }
        }

        private void FinalizeResult(MapData result, StrategicPlacer.PlacementResult placement)
        {
            result.SpawnPoint      = World.CellToWorld(result.SpawnCell);
            result.ObjectivePoint  = World.CellToWorld(result.ObjectiveCell);
            result.ExtractionPoint = World.CellToWorld(result.ExtractionCell);
            result.EnemyBaseCenter = World.CellToWorld(result.EnemyBaseCell);

            foreach (var c in placement.TurretCells) result.TurretPositions.Add(World.CellToWorld(c));
            foreach (var c in placement.EnemyCells) result.EnemySpawnPositions.Add(World.CellToWorld(c));
        }

        // ── Block helpers ─────────────────────────────────────────────────────

        private bool IsImpassableTerrain(BlockDefinition block)
            => block is TerrainBlockDefinition t && t.effect != null && t.effect.isImpassableToGround;

        private void SetObstacle(int x, int y, BlockDefinition block) { _obstacle[x, y] = block; _passable[x, y] = false; }

        private BlockDefinition FirstPassableTerrain()
        {
            foreach (var b in _config.biomes ?? new List<BiomeDefinition>())
                if (b != null)
                    foreach (var band in b.groundBands)
                        if (band?.terrain != null && !IsImpassableTerrain(band.terrain)) return band.terrain;
            return null;
        }

        private BlockDefinition FirstBreakable(BiomeDefinition biome)
        {
            if (biome.obstaclePalette == null) return null;
            foreach (var b in biome.obstaclePalette)
                if (b is BreakableBlockDefinition) return b;
            return null;
        }

        // ── Navigability + carving (clearance-aware, from stabilization pass) ──

        private void ClearAreaForGameplay(Vector3Int cell, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = cell.x + dx, y = cell.y + dy;
                    if (!InInterior(x, y)) continue;
                    _obstacle[x, y] = null;
                    _breakable[x, y] = false;
                    if (IsImpassableTerrain(_terrain[x, y])) _terrain[x, y] = FirstPassableTerrain();
                    _passable[x, y] = true;
                }
        }

        private bool IsNavigable(Vector3Int c) => IsNavigable(c.x, c.y);

        private bool IsNavigable(int x, int y)
        {
            if (!InBounds(x, y) || !_passable[x, y]) return false;
            return Open2x2(x, y) || Open2x2(x - 1, y) || Open2x2(x, y - 1) || Open2x2(x - 1, y - 1);
        }

        private bool Open2x2(int x, int y)
            => InBounds(x, y) && InBounds(x + 1, y + 1) &&
               _passable[x, y] && _passable[x + 1, y] && _passable[x, y + 1] && _passable[x + 1, y + 1];

        private bool FloodReaches(Vector3Int start, Vector3Int target, System.Func<Vector3Int, bool> passable)
        {
            int w = _passable.GetLength(0), h = _passable.GetLength(1);
            if (!passable(start)) return false;
            var visited = new bool[w, h];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(start.x, start.y));
            visited[start.x, start.y] = true;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c.x == target.x && c.y == target.y) return true;
                foreach (var d in dirs)
                {
                    int nx = c.x + d.x, ny = c.y + d.y;
                    if (InBounds(nx, ny) && !visited[nx, ny] && passable(new Vector3Int(nx, ny, 0)))
                    { visited[nx, ny] = true; queue.Enqueue(new Vector2Int(nx, ny)); }
                }
            }
            return false;
        }

        private void CarveCorridor(Vector3Int from, Vector3Int to, int halfWidth)
        {
            int x = from.x, y = from.y;
            int guard = 0, maxSteps = _passable.GetLength(0) * _passable.GetLength(1);
            while ((x != to.x || y != to.y) && guard++ < maxSteps)
            {
                CarveBrush(x, y, halfWidth);
                if (x != to.x) x += (to.x > x) ? 1 : -1;
                else if (y != to.y) y += (to.y > y) ? 1 : -1;
            }
            CarveBrush(to.x, to.y, halfWidth);
        }

        private void CarveBrush(int cx, int cy, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (!InInterior(x, y)) continue;
                    _obstacle[x, y] = null;
                    _breakable[x, y] = false;
                    if (IsImpassableTerrain(_terrain[x, y])) _terrain[x, y] = FirstPassableTerrain();
                    _passable[x, y] = true;
                }
        }

        private bool InBounds(int x, int y) => _passable != null && x >= 0 && y >= 0 && x < _passable.GetLength(0) && y < _passable.GetLength(1);
        private bool InInterior(int x, int y) => _passable != null && x >= 1 && y >= 1 && x < _passable.GetLength(0) - 1 && y < _passable.GetLength(1) - 1;

        private static ResolvedDifficulty FallbackDifficulty(float d)
        {
            d = Mathf.Clamp01(d);
            return new ResolvedDifficulty
            {
                Difficulty = d,
                DefensibilityWeight = Mathf.Lerp(0.4f, 1.0f, d),
                ChokepointWeight = Mathf.Lerp(0.2f, 0.8f, d),
                DistanceFromSpawnWeight = Mathf.Lerp(0.6f, 0.5f, d),
                CoverWeight = Mathf.Lerp(0.2f, 0.7f, d),
                TurretCount = Mathf.RoundToInt(Mathf.Lerp(1, 5, d)),
                EnemyCount = Mathf.RoundToInt(Mathf.Lerp(2, 6, d)),
                FlankDenialBias = Mathf.Lerp(0.15f, 1.0f, d),
                ExtraCover = Mathf.RoundToInt(Mathf.Lerp(0, 8, d)),
            };
        }

        // ── Debug gizmos ──────────────────────────────────────────────────────

        private enum AnalysisLayer { Defensibility, Cover, Openness, Distance, Chokepoint }

        [Header("Gizmos")]
        [SerializeField] private bool _drawGizmos = true;
        [SerializeField] private bool _drawHeatmap = true;
        [SerializeField] private AnalysisLayer _heatmapLayer = AnalysisLayer.Defensibility;

        private void OnDrawGizmos()
        {
            if (!_drawGizmos || _config == null) return;
            var wm = _worldManager;
            float cs = (wm != null && wm.Grid != null) ? wm.Grid.cellSize.x : 1f;
            Vector3 origin = (wm != null && wm.Grid != null) ? wm.Grid.transform.position : Vector3.zero;
            Vector3 CellCenter(Vector3Int c) => origin + new Vector3((c.x + 0.5f) * cs, (c.y + 0.5f) * cs, 0f);
            Vector3 WorldPt(Vector2 p) => new Vector3(p.x, p.y, 0f);

            // Heatmap of the selected analysis layer.
            if (_drawHeatmap && _lastAnalyzer != null)
            {
                for (int y = 0; y < _lastAnalyzer.Height; y++)
                    for (int x = 0; x < _lastAnalyzer.Width; x++)
                    {
                        var c = new Vector3Int(x, y, 0);
                        float v = SampleLayer(c);
                        if (v <= 0.05f) continue;
                        Gizmos.color = new Color(v, 0.15f, 1f - v, 0.30f);
                        Gizmos.DrawCube(CellCenter(c), new Vector3(cs, cs, 0.01f));
                    }
            }

            if (_lastResult == null) return;

            // Approach vector spawn -> base.
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(WorldPt(_lastResult.SpawnPoint), WorldPt(_lastResult.EnemyBaseCenter));

            // Key points.
            DrawMarker(WorldPt(_lastResult.SpawnPoint), Color.green, 0.6f);
            DrawMarker(WorldPt(_lastResult.EnemyBaseCenter), new Color(1f, 0.4f, 0f), 0.8f);
            DrawMarker(WorldPt(_lastResult.ObjectivePoint), Color.red, 0.5f);
            DrawMarker(WorldPt(_lastResult.ExtractionPoint), Color.cyan, 0.5f);

            Gizmos.color = Color.magenta;
            foreach (var t in _lastResult.TurretPositions) Gizmos.DrawWireCube(WorldPt(t), Vector3.one * 0.7f);
            Gizmos.color = new Color(1f, 0.2f, 0.2f);
            foreach (var e in _lastResult.EnemySpawnPositions) Gizmos.DrawWireSphere(WorldPt(e), 0.4f);

            // Region bounds.
            foreach (var z in _lastResult.Regions)
            {
                Gizmos.color = ZoneColor(z.zoneType);
                Vector3 c = origin + new Vector3((z.bounds.x + z.bounds.width * 0.5f) * cs, (z.bounds.y + z.bounds.height * 0.5f) * cs, 0f);
                Gizmos.DrawWireCube(c, new Vector3(z.bounds.width * cs, z.bounds.height * cs, 0f));
            }
        }

        private float SampleLayer(Vector3Int c) => _heatmapLayer switch
        {
            AnalysisLayer.Defensibility => _lastAnalyzer.GetDefensibility(c),
            AnalysisLayer.Cover         => _lastAnalyzer.GetCover(c),
            AnalysisLayer.Openness      => _lastAnalyzer.GetOpenness(c),
            AnalysisLayer.Distance      => _lastAnalyzer.GetNormalizedDistance(c),
            AnalysisLayer.Chokepoint    => _lastAnalyzer.GetChokepoint(c),
            _                           => 0f,
        };

        private static Color ZoneColor(ZoneType type) => type switch
        {
            ZoneType.EnemyBase => new Color(1f, 0.3f, 0.3f, 0.8f),
            ZoneType.Canyon    => new Color(0.9f, 0.7f, 0.2f, 0.8f),
            _                  => new Color(0.4f, 0.9f, 0.5f, 0.3f),
        };

        private static void DrawMarker(Vector3 pos, Color color, float size)
        {
            Gizmos.color = color;
            Gizmos.DrawSphere(pos, size);
        }
    }
}
