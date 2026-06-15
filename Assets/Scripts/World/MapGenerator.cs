/// <summary>
/// Procedural map generator. Reads a MapGenerationConfig and produces a fully deterministic map
/// (same config + same seed = identical layout): an indestructible border, per-zone terrain via
/// Perlin noise bands, scattered obstacles, and a guaranteed-navigable path from spawn to objective
/// (verified by flood fill, carved if missing). The result is written into WorldManager and a
/// MapGeneratedEvent is published. Run it from the inspector via the "Generate Map" context menu.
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
            FillZones(w, h, offsetX, offsetY, rng);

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

        // ── Generation steps ──────────────────────────────────────────────────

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

        private void FillZones(int w, int h, float offsetX, float offsetY, System.Random rng)
        {
            // Fixed row-major iteration order keeps RNG consumption deterministic.
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    if (_obstacle[x, y] != null) continue; // border already placed

                    ZoneDefinition zone = GetZoneAt(x, y);

                    // Terrain band selection (no RNG — pure noise, fully reproducible).
                    BlockDefinition terrain = PickTerrain(zone, x, y, offsetX, offsetY);
                    _terrain[x, y] = terrain;

                    bool terrainPassable = !IsImpassableTerrain(terrain);
                    _passable[x, y] = terrainPassable;

                    // Obstacle scatter (RNG consumed in fixed order regardless of zone).
                    double roll = rng.NextDouble();
                    if (zone != null && terrainPassable && zone.obstaclePalette.Count > 0 &&
                        roll < zone.obstacleDensity)
                    {
                        int idx = rng.Next(zone.obstaclePalette.Count);
                        BlockDefinition obstacle = zone.obstaclePalette[idx];
                        if (obstacle != null)
                        {
                            _obstacle[x, y] = obstacle;
                            _passable[x, y] = false;
                        }
                    }
                }
            }
        }

        private void ChooseKeyPoints(int w, int h, MapData result)
        {
            // Spawn: near bottom-centre.
            result.SpawnCell = FindNearestPassable(new Vector3Int(w / 2, 2, 0), w, h);

            // Objective: centre of the first EnemyBase zone, else first Canyon, else map centre.
            ZoneDefinition objectiveZone = FindZoneByType(ZoneType.EnemyBase) ?? FindZoneByType(ZoneType.Canyon);
            Vector3Int objectiveSeed = objectiveZone != null
                ? new Vector3Int(objectiveZone.bounds.x + objectiveZone.bounds.width / 2,
                                 objectiveZone.bounds.y + objectiveZone.bounds.height / 2, 0)
                : new Vector3Int(w / 2, h - 3, 0);
            result.ObjectiveCell = FindNearestPassable(objectiveSeed, w, h);

            // Extraction: a few cells from spawn (near the insertion point for a "grab & extract" loop).
            Vector3Int extractionSeed = result.SpawnCell + new Vector3Int(3, 3, 0);
            result.ExtractionCell = FindNearestPassable(extractionSeed, w, h);

            // Make sure the key cells themselves are clear and passable.
            ClearCellForGameplay(result.SpawnCell);
            ClearCellForGameplay(result.ObjectiveCell);
            ClearCellForGameplay(result.ExtractionCell);
        }

        private void EnsureConnectivity(MapData result)
        {
            if (FloodReaches(result.SpawnCell, result.ObjectiveCell)) return;

            Debug.LogWarning("[MapGenerator] Objective unreachable — carving a guaranteed corridor.");
            CarveCorridor(result.SpawnCell, result.ObjectiveCell);

            if (!FloodReaches(result.SpawnCell, result.ObjectiveCell))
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
                    // Obstacle (collidable) takes precedence over the terrain it sits on.
                    if (_obstacle[x, y] != null)
                        World.PlaceBlock(cell, _obstacle[x, y]);
                    else if (_terrain[x, y] != null)
                        World.PlaceBlock(cell, _terrain[x, y]);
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

        // ── Helpers ───────────────────────────────────────────────────────────

        private ZoneDefinition GetZoneAt(int x, int y)
        {
            if (_config.zones == null) return null;
            // Last matching zone wins, allowing later zones to overlay earlier ones.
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

        private BlockDefinition PickTerrain(ZoneDefinition zone, int x, int y, float offsetX, float offsetY)
        {
            if (zone == null || zone.terrainPalette.Count == 0) return null;

            float noise = Mathf.PerlinNoise(
                (x + offsetX) * _config.terrainNoiseScale,
                (y + offsetY) * _config.terrainNoiseScale);
            noise = Mathf.Clamp01(noise);

            int count = zone.terrainPalette.Count;
            int index;
            var thresholds = _config.terrainBandThresholds;
            if (thresholds != null && thresholds.Count >= count - 1 && count > 1)
            {
                index = count - 1;
                for (int i = 0; i < count - 1; i++)
                {
                    if (noise < thresholds[i]) { index = i; break; }
                }
            }
            else
            {
                index = Mathf.Clamp((int)(noise * count), 0, count - 1);
            }
            return zone.terrainPalette[index];
        }

        private bool IsImpassableTerrain(BlockDefinition block)
            => block is TerrainBlockDefinition t && t.effect != null && t.effect.isImpassableToGround;

        private void SetObstacle(int x, int y, BlockDefinition block)
        {
            _obstacle[x, y] = block;
            _passable[x, y] = false;
        }

        /// <summary>Removes any obstacle and impassable terrain from a cell so an entity can stand there.</summary>
        private void ClearCellForGameplay(Vector3Int cell)
        {
            int x = cell.x, y = cell.y;
            if (!InBounds(x, y)) return;
            _obstacle[x, y] = null;
            if (IsImpassableTerrain(_terrain[x, y]))
                _terrain[x, y] = FirstPassableTerrain();
            _passable[x, y] = true;
        }

        private BlockDefinition FirstPassableTerrain()
        {
            if (_config.zones == null) return null;
            foreach (var z in _config.zones)
                foreach (var t in z.terrainPalette)
                    if (!IsImpassableTerrain(t)) return t;
            return null;
        }

        private Vector3Int FindNearestPassable(Vector3Int origin, int w, int h)
        {
            origin.x = Mathf.Clamp(origin.x, 1, w - 2);
            origin.y = Mathf.Clamp(origin.y, 1, h - 2);
            if (InBounds(origin.x, origin.y) && _passable[origin.x, origin.y]) return origin;

            // Expanding ring search.
            int maxR = Mathf.Max(w, h);
            for (int r = 1; r < maxR; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue; // ring only
                        int nx = origin.x + dx, ny = origin.y + dy;
                        if (InBounds(nx, ny) && _passable[nx, ny])
                            return new Vector3Int(nx, ny, 0);
                    }
                }
            }
            return origin; // fallback — should not happen on a valid map
        }

        private bool FloodReaches(Vector3Int start, Vector3Int target)
        {
            int w = _passable.GetLength(0), h = _passable.GetLength(1);
            if (!InBounds(start.x, start.y) || !_passable[start.x, start.y]) return false;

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
                    if (InBounds(nx, ny) && !visited[nx, ny] && _passable[nx, ny])
                    {
                        visited[nx, ny] = true;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }
            }
            return false;
        }

        /// <summary>Carves a 1-cell-wide L/diagonal corridor between two cells, clearing obstacles.</summary>
        private void CarveCorridor(Vector3Int from, Vector3Int to)
        {
            int x = from.x, y = from.y;
            int guard = 0, maxSteps = _passable.GetLength(0) * _passable.GetLength(1);
            while ((x != to.x || y != to.y) && guard++ < maxSteps)
            {
                CarveCell(x, y);
                if (x != to.x) x += (to.x > x) ? 1 : -1;
                else if (y != to.y) y += (to.y > y) ? 1 : -1;
            }
            CarveCell(to.x, to.y);
        }

        private void CarveCell(int x, int y)
        {
            if (!InBounds(x, y)) return;
            // Never carve through the indestructible border.
            if (x == 0 || y == 0 || x == _passable.GetLength(0) - 1 || y == _passable.GetLength(1) - 1) return;
            _obstacle[x, y] = null;
            if (IsImpassableTerrain(_terrain[x, y]))
                _terrain[x, y] = FirstPassableTerrain();
            _passable[x, y] = true;
        }

        private bool InBounds(int x, int y)
            => _passable != null && x >= 0 && y >= 0 && x < _passable.GetLength(0) && y < _passable.GetLength(1);

        // ── Debug gizmos ──────────────────────────────────────────────────────

        [Header("Gizmos")]
        [SerializeField] private bool _drawGizmos = true;

        private void OnDrawGizmos()
        {
            if (!_drawGizmos || _config == null) return;

            // Use the wired reference only (never the auto-creating Instance) so edit-mode gizmos
            // can't spawn a singleton GameObject.
            var wm = _worldManager;
            float cs = (wm != null && wm.Grid != null) ? wm.Grid.cellSize.x : 1f;
            Vector3 origin = (wm != null && wm.Grid != null) ? wm.Grid.transform.position : Vector3.zero;

            // Zone bounds.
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
