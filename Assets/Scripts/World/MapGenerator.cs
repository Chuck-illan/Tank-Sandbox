/// <summary>
/// Procedural map generator. Produces a fully deterministic map (same config + same seed = identical
/// layout). Obstacles and water are placed with CELLULAR AUTOMATA — random fill, smoothing iterations,
/// then small-cluster removal — so the world is made of coherent contiguous masses instead of scattered
/// single blocks. Ground terrain (grass/mud/sand) is Perlin-based and majority-smoothed to remove
/// speckle. After generation, a clearance-aware connectivity check guarantees a tank-navigable path from
/// spawn to objective (a wide corridor is carved if cellular automata walled it off). The result is
/// written into WorldManager and a MapGeneratedEvent is published. Run via the "Generate Map" context menu.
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
        [Tooltip("If set, overrides the config seed (handy for quickly trying variants).")]
        [SerializeField] private bool _overrideSeed = false;
        [SerializeField] private int _seedOverride = 0;

        [Tooltip("Generate the map automatically when entering Play mode. Required because " +
                 "WorldManager's per-cell data layers are not serialised — they must be rebuilt " +
                 "at runtime before terrain queries (and spawning) work.")]
        [SerializeField] private bool _generateOnStart = true;

        [Tooltip("Width (cells) the tank needs to pass. The connectivity guarantee and carved corridors " +
                 "honour this so a tank (~1.3 units) is never blocked by a 1-cell pinch.")]
        [SerializeField] private int _corridorHalfWidth = 1; // 1 => 3-cell-wide corridor

        // Working buffers (cell-indexed). Rebuilt each generation.
        private BlockDefinition[,] _terrain;
        private BlockDefinition[,] _obstacle;
        private bool[,] _passable;

        private MapData _lastResult;
        public MapData LastResult => _lastResult;

        private WorldManager World => _worldManager != null ? _worldManager : WorldManager.Instance;

        private void Start()
        {
            // Play-mode only: rebuild the world so terrain queries and the player spawn have data.
            if (_generateOnStart && Application.isPlaying)
                Generate();
        }

        /// <summary>Generates a map and writes it into WorldManager. Safe to call from the editor.</summary>
        [ContextMenu("Generate Map")]
        public void Generate()
        {
            if (_config == null) { Debug.LogError("[MapGenerator] No MapGenerationConfig assigned."); return; }
            if (World == null)   { Debug.LogError("[MapGenerator] No WorldManager available."); return; }
            if (World.Registry != null) World.Registry.Initialize();

            int seed = _overrideSeed ? _seedOverride : _config.seed;
            int w = _config.width, h = _config.height;

            _terrain  = new BlockDefinition[w, h];
            _obstacle = new BlockDefinition[w, h];
            _passable = new bool[w, h];

            var rng = new System.Random(seed);
            // Derive Perlin offsets from the seed so the noise field is reproducible.
            float offsetX = (float)rng.NextDouble() * 10000f;
            float offsetY = (float)rng.NextDouble() * 10000f;

            BuildBorder(w, h);

            // ── Cellular-automata placement (deterministic; RNG consumed in fixed order) ──
            bool[,] obstacleMap = BuildCellularMap(w, h, rng, ObstacleFillChance, seedAlways: true);
            bool[,] waterMap    = BuildCellularMap(w, h, rng, WaterFillChance, seedAlways: false);
            RemoveSmallClusters(obstacleMap, w, h, _config.minObstacleClusterSize);
            RemoveSmallClusters(waterMap, w, h, _config.minWaterClusterSize);

            AssignGround(w, h, offsetX, offsetY);
            SmoothGround(w, h);
            ApplyWaterAndObstacles(w, h, waterMap, obstacleMap, rng);
            RecomputePassable(w, h);

            var result = new MapData { Seed = seed };
            ChooseKeyPoints(w, h, result);
            EnsureConnectivity(result);

            CommitToWorld(w, h);
            FinalizeResult(result);

            _lastResult = result;

            EventBus.Publish(new MapGeneratedEvent
            {
                Seed = seed,
                SpawnPoint = result.SpawnPoint,
                ObjectivePoint = result.ObjectivePoint,
                ExtractionPoint = result.ExtractionPoint
            });

            Debug.Log($"[MapGenerator] Generated {w}x{h} map (seed {seed}). " +
                      $"Spawn {result.SpawnCell}, Objective {result.ObjectiveCell}, Extraction {result.ExtractionCell}.");
        }

        // ── Border ──────────────────────────────────────────────────────────────

        private void BuildBorder(int w, int h)
        {
            if (_config.borderBlock == null) return;
            for (int x = 0; x < w; x++)
            {
                SetObstacle(x, 0, _config.borderBlock);
                SetObstacle(x, h - 1, _config.borderBlock);
            }
            for (int y = 0; y < h; y++)
            {
                SetObstacle(0, y, _config.borderBlock);
                SetObstacle(w - 1, y, _config.borderBlock);
            }
        }

        // ── Cellular automata ─────────────────────────────────────────────────

        /// <summary>
        /// Builds a smoothed boolean map. RNG is consumed for EVERY interior cell (fixed order) so the
        /// result is deterministic; <paramref name="fillChance"/> decides the per-cell seed probability.
        /// </summary>
        private bool[,] BuildCellularMap(int w, int h, System.Random rng,
            System.Func<ZoneDefinition, float> fillChance, bool seedAlways)
        {
            var map = new bool[w, h];

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    double roll = rng.NextDouble(); // consume per interior cell — keeps determinism stable
                    var zone = GetZoneAt(x, y);
                    float chance = zone != null ? fillChance(zone) : 0f;
                    if (chance > 0f && roll < chance)
                        map[x, y] = true;
                    else if (!seedAlways)
                        map[x, y] = false;
                }
            }

            SmoothCellular(map, w, h, _config.caIterations, _config.caBirthLimit, _config.caSurvivalLimit);
            return map;
        }

        private float ObstacleFillChance(ZoneDefinition zone)
        {
            if (zone == null || zone.obstaclePalette == null || zone.obstaclePalette.Count == 0) return 0f;
            return Mathf.Lerp(_config.caObstacleFillMin, _config.caObstacleFillMax, Mathf.Clamp01(zone.obstacleDensity));
        }

        private float WaterFillChance(ZoneDefinition zone)
        {
            // Only zones whose palette contains an impassable terrain can spawn water.
            return WaterBlockFor(zone) != null ? _config.caWaterFill : 0f;
        }

        private void SmoothCellular(bool[,] map, int w, int h, int iterations, int birth, int survival)
        {
            for (int it = 0; it < iterations; it++)
            {
                var next = new bool[w, h];
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        int solid = CountSolidNeighbours(map, w, h, x, y);
                        next[x, y] = map[x, y] ? solid >= survival : solid >= birth;
                    }
                }
                // Copy interior back.
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                        map[x, y] = next[x, y];
            }
        }

        /// <summary>Counts solid 8-neighbours; the border and out-of-bounds count as solid (walls hug the edge).</summary>
        private int CountSolidNeighbours(bool[,] map, int w, int h, int cx, int cy)
        {
            int count = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = cx + dx, ny = cy + dy;
                    if (nx <= 0 || ny <= 0 || nx >= w - 1 || ny >= h - 1) { count++; continue; } // border/oob = solid
                    if (map[nx, ny]) count++;
                }
            }
            return count;
        }

        /// <summary>Removes connected (4-neighbour) true-regions smaller than <paramref name="minSize"/>.</summary>
        private void RemoveSmallClusters(bool[,] map, int w, int h, int minSize)
        {
            if (minSize <= 1) return;
            var visited = new bool[w, h];
            var region = new List<Vector2Int>();
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            for (int y = 1; y < h - 1; y++)
            {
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
                            if (map[nx, ny] && !visited[nx, ny])
                            {
                                visited[nx, ny] = true;
                                queue.Enqueue(new Vector2Int(nx, ny));
                            }
                        }
                    }

                    if (region.Count < minSize)
                        foreach (var c in region) map[c.x, c.y] = false;
                }
            }
        }

        // ── Terrain assignment ────────────────────────────────────────────────

        private void AssignGround(int w, int h, float offsetX, float offsetY)
        {
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    if (_obstacle[x, y] == null)
                        _terrain[x, y] = PickGroundTerrain(GetZoneAt(x, y), x, y, offsetX, offsetY);
        }

        /// <summary>Majority-smooths ground terrain references to remove single-cell speckle.</summary>
        private void SmoothGround(int w, int h)
        {
            for (int it = 0; it < _config.terrainSmoothingIterations; it++)
            {
                var next = (BlockDefinition[,])_terrain.Clone();
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        if (_obstacle[x, y] != null) continue;
                        BlockDefinition ground = _terrain[x, y];
                        if (ground == null || IsImpassableTerrain(ground)) continue; // skip water/empty

                        BlockDefinition majority = MajorityGround(x, y, w, h);
                        if (majority != null) next[x, y] = majority;
                    }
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
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = cx + dx, ny = cy + dy;
                    if (nx < 1 || ny < 1 || nx >= w - 1 || ny >= h - 1) continue;
                    if (_obstacle[nx, ny] != null) continue;
                    var t = _terrain[nx, ny];
                    if (t == null || IsImpassableTerrain(t)) continue;
                    counts.TryGetValue(t, out int c);
                    c++;
                    counts[t] = c;
                    if (c > bestCount) { bestCount = c; best = t; }
                }
            }
            return best;
        }

        /// <summary>Overlays water (terrain) and obstacles (precedence) onto the assigned ground.</summary>
        private void ApplyWaterAndObstacles(int w, int h, bool[,] waterMap, bool[,] obstacleMap, System.Random rng)
        {
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    if (_obstacle[x, y] != null) continue; // border

                    if (obstacleMap[x, y])
                    {
                        var zone = GetZoneAt(x, y);
                        BlockDefinition block = ObstacleBlockFor(zone, rng);
                        if (block != null) _obstacle[x, y] = block;
                    }
                    else if (waterMap[x, y])
                    {
                        BlockDefinition water = WaterBlockFor(GetZoneAt(x, y));
                        if (water != null) _terrain[x, y] = water;
                    }
                }
            }
        }

        private void RecomputePassable(int w, int h)
        {
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                    _passable[x, y] = _obstacle[x, y] == null && !IsImpassableTerrain(_terrain[x, y]);
        }

        // ── Key points + connectivity ─────────────────────────────────────────

        private void ChooseKeyPoints(int w, int h, MapData result)
        {
            result.SpawnCell = FindNearestPassable(new Vector3Int(w / 2, 2, 0), w, h);

            ZoneDefinition objectiveZone = FindZoneByType(ZoneType.EnemyBase) ?? FindZoneByType(ZoneType.Canyon);
            Vector3Int objectiveSeed = objectiveZone != null
                ? new Vector3Int(objectiveZone.bounds.x + objectiveZone.bounds.width / 2,
                                 objectiveZone.bounds.y + objectiveZone.bounds.height / 2, 0)
                : new Vector3Int(w / 2, h - 3, 0);
            result.ObjectiveCell = FindNearestPassable(objectiveSeed, w, h);

            Vector3Int extractionSeed = result.SpawnCell + new Vector3Int(3, 3, 0);
            result.ExtractionCell = FindNearestPassable(extractionSeed, w, h);

            // Clear a small area around each key cell so a full-size tank fits there.
            ClearAreaForGameplay(result.SpawnCell, 1);
            ClearAreaForGameplay(result.ObjectiveCell, 1);
            ClearAreaForGameplay(result.ExtractionCell, 1);
        }

        private void EnsureConnectivity(MapData result)
        {
            if (FloodReaches(result.SpawnCell, result.ObjectiveCell, IsNavigable)) return;

            Debug.LogWarning("[MapGenerator] Objective not tank-navigable — carving a wide corridor.");
            CarveCorridor(result.SpawnCell, result.ObjectiveCell, _corridorHalfWidth);

            if (!FloodReaches(result.SpawnCell, result.ObjectiveCell, IsNavigable))
                Debug.LogError("[MapGenerator] Corridor carving failed to connect spawn to objective.");
        }

        private void CommitToWorld(int w, int h)
        {
            World.ClearWorld();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    if (_obstacle[x, y] != null) World.PlaceBlock(cell, _obstacle[x, y]);
                    else if (_terrain[x, y] != null) World.PlaceBlock(cell, _terrain[x, y]);
                }
            }
        }

        private void FinalizeResult(MapData result)
        {
            result.SpawnPoint      = World.CellToWorld(result.SpawnCell);
            result.ObjectivePoint  = World.CellToWorld(result.ObjectiveCell);
            result.ExtractionPoint = World.CellToWorld(result.ExtractionCell);

            if (_config.zones != null)
                foreach (var z in _config.zones)
                    result.Zones.Add((z.zoneName, z.bounds, z.zoneType));
        }

        // ── Zone / palette helpers ────────────────────────────────────────────

        private ZoneDefinition GetZoneAt(int x, int y)
        {
            if (_config.zones == null) return null;
            ZoneDefinition match = null;
            foreach (var z in _config.zones)
                if (z.bounds.Contains(new Vector2Int(x, y))) match = z;
            return match;
        }

        private ZoneDefinition FindZoneByType(ZoneType type)
        {
            if (_config.zones == null) return null;
            foreach (var z in _config.zones)
                if (z.zoneType == type) return z;
            return null;
        }

        private BlockDefinition PickGroundTerrain(ZoneDefinition zone, int x, int y, float offsetX, float offsetY)
        {
            if (zone == null || zone.terrainPalette == null || zone.terrainPalette.Count == 0) return null;

            // Passable ground entries only — water is placed by the CA pass, not the noise bands.
            var ground = new List<BlockDefinition>();
            foreach (var t in zone.terrainPalette)
                if (t != null && !IsImpassableTerrain(t)) ground.Add(t);
            if (ground.Count == 0) return null;

            float noise = Mathf.Clamp01(Mathf.PerlinNoise(
                (x + offsetX) * _config.terrainNoiseScale,
                (y + offsetY) * _config.terrainNoiseScale));

            int count = ground.Count;
            var thresholds = _config.terrainBandThresholds;
            int index;
            if (thresholds != null && thresholds.Count >= count - 1 && count > 1)
            {
                index = count - 1;
                for (int i = 0; i < count - 1; i++)
                    if (noise < thresholds[i]) { index = i; break; }
            }
            else
            {
                index = Mathf.Clamp((int)(noise * count), 0, count - 1);
            }
            return ground[index];
        }

        private BlockDefinition ObstacleBlockFor(ZoneDefinition zone, System.Random rng)
        {
            if (zone == null || zone.obstaclePalette == null || zone.obstaclePalette.Count == 0) return null;
            int idx = rng.Next(zone.obstaclePalette.Count);
            return zone.obstaclePalette[idx];
        }

        private BlockDefinition WaterBlockFor(ZoneDefinition zone)
        {
            if (zone == null || zone.terrainPalette == null) return null;
            foreach (var t in zone.terrainPalette)
                if (IsImpassableTerrain(t)) return t;
            return null;
        }

        private bool IsImpassableTerrain(BlockDefinition block)
            => block is TerrainBlockDefinition t && t.effect != null && t.effect.isImpassableToGround;

        private void SetObstacle(int x, int y, BlockDefinition block)
        {
            _obstacle[x, y] = block;
            _passable[x, y] = false;
        }

        private BlockDefinition FirstPassableTerrain()
        {
            if (_config.zones == null) return null;
            foreach (var z in _config.zones)
                foreach (var t in z.terrainPalette)
                    if (!IsImpassableTerrain(t)) return t;
            return null;
        }

        // ── Navigability + carving ────────────────────────────────────────────

        /// <summary>Clears obstacles + impassable terrain in a (2*radius+1) box so a tank fits.</summary>
        private void ClearAreaForGameplay(Vector3Int cell, int radius)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = cell.x + dx, y = cell.y + dy;
                    if (!InInterior(x, y)) continue;
                    _obstacle[x, y] = null;
                    if (IsImpassableTerrain(_terrain[x, y]))
                        _terrain[x, y] = FirstPassableTerrain();
                    _passable[x, y] = true;
                }
            }
        }

        /// <summary>True if a ~2-wide agent (tank) can occupy this cell — i.e. some 2x2 block around it is open.</summary>
        private bool IsNavigable(int x, int y)
        {
            if (!_passable[x, y]) return false;
            return Open2x2(x, y) || Open2x2(x - 1, y) || Open2x2(x, y - 1) || Open2x2(x - 1, y - 1);
        }

        private bool Open2x2(int x, int y)
        {
            return InBounds(x, y) && InBounds(x + 1, y + 1) &&
                   _passable[x, y] && _passable[x + 1, y] && _passable[x, y + 1] && _passable[x + 1, y + 1];
        }

        private Vector3Int FindNearestPassable(Vector3Int origin, int w, int h)
        {
            origin.x = Mathf.Clamp(origin.x, 1, w - 2);
            origin.y = Mathf.Clamp(origin.y, 1, h - 2);
            if (InBounds(origin.x, origin.y) && _passable[origin.x, origin.y]) return origin;

            int maxR = Mathf.Max(w, h);
            for (int r = 1; r < maxR; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        int nx = origin.x + dx, ny = origin.y + dy;
                        if (InBounds(nx, ny) && _passable[nx, ny])
                            return new Vector3Int(nx, ny, 0);
                    }
                }
            }
            return origin;
        }

        private bool FloodReaches(Vector3Int start, Vector3Int target, System.Func<int, int, bool> passable)
        {
            int w = _passable.GetLength(0), h = _passable.GetLength(1);
            if (!InBounds(start.x, start.y) || !passable(start.x, start.y)) return false;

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
                    if (InBounds(nx, ny) && !visited[nx, ny] && passable(nx, ny))
                    {
                        visited[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }
            }
            return false;
        }

        /// <summary>Carves a corridor (2*halfWidth+1 wide) between two cells, clearing obstacles + water.</summary>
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
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (!InInterior(x, y)) continue; // never carve the border
                    _obstacle[x, y] = null;
                    if (IsImpassableTerrain(_terrain[x, y]))
                        _terrain[x, y] = FirstPassableTerrain();
                    _passable[x, y] = true;
                }
            }
        }

        private bool InBounds(int x, int y)
            => _passable != null && x >= 0 && y >= 0 && x < _passable.GetLength(0) && y < _passable.GetLength(1);

        private bool InInterior(int x, int y)
            => _passable != null && x >= 1 && y >= 1 && x < _passable.GetLength(0) - 1 && y < _passable.GetLength(1) - 1;

        // ── Debug gizmos ──────────────────────────────────────────────────────

        [Header("Gizmos")]
        [SerializeField] private bool _drawGizmos = true;

        private void OnDrawGizmos()
        {
            if (!_drawGizmos || _config == null) return;

            var wm = _worldManager;
            float cs = (wm != null && wm.Grid != null) ? wm.Grid.cellSize.x : 1f;
            Vector3 origin = (wm != null && wm.Grid != null) ? wm.Grid.transform.position : Vector3.zero;

            if (_config.zones != null)
            {
                foreach (var z in _config.zones)
                {
                    Gizmos.color = ZoneColor(z.zoneType);
                    Vector3 c = origin + new Vector3((z.bounds.x + z.bounds.width * 0.5f) * cs,
                                                     (z.bounds.y + z.bounds.height * 0.5f) * cs, 0f);
                    Gizmos.DrawWireCube(c, new Vector3(z.bounds.width * cs, z.bounds.height * cs, 0f));
                }
            }

            if (_lastResult == null) return;
            DrawPoint(_lastResult.SpawnPoint, Color.green);
            DrawPoint(_lastResult.ObjectivePoint, Color.red);
            DrawPoint(_lastResult.ExtractionPoint, Color.cyan);
        }

        private static Color ZoneColor(ZoneType type) => type switch
        {
            ZoneType.EnemyBase => new Color(1f, 0.3f, 0.3f, 0.6f),
            ZoneType.Canyon    => new Color(0.9f, 0.7f, 0.2f, 0.6f),
            _                  => new Color(0.4f, 0.9f, 0.5f, 0.4f),
        };

        private static void DrawPoint(Vector2 worldPos, Color color)
        {
            Gizmos.color = color;
            Gizmos.DrawSphere(new Vector3(worldPos.x, worldPos.y, 0f), 0.5f);
        }
    }
}
