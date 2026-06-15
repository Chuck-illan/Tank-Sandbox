/// <summary>
/// Reads a generated terrain (passable + breakable grids) and produces per-cell tactical scoring
/// grids used by StrategicPlacer to decide where the enemy base, turrets, and spawns go. Runs AFTER
/// terrain generation and BEFORE placement. Every grid is a pure, deterministic function of the
/// terrain (no RNG), so the same terrain always yields the same analysis.
///
/// Grids:
///  - Defensibility: fraction of the surrounding neighbourhood that is impassable (backed by cover).
///  - Chokepoint:    strength of opposing impassable masses across the cell (narrow gaps).
///  - Cover:         local density of breakable blocks (destructible cover the enemy can use).
///  - Openness:      normalised size of the contiguous passable region the cell belongs to.
///  - DistanceFromSpawn: BFS step distance over passable cells (computed once the spawn is chosen).
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    public class TacticalAnalyzer
    {
        private readonly bool[,] _passable;
        private readonly bool[,] _breakable;
        private readonly int _w, _h;

        private readonly int _defensibilityRadius;
        private readonly int _chokepointRadius;
        private readonly int _coverRadius;

        private float[,] _defensibility;
        private float[,] _chokepoint;
        private float[,] _cover;
        private float[,] _openness;
        private int[,] _distance;
        private int _maxDistance = 1;

        public int Width => _w;
        public int Height => _h;

        public TacticalAnalyzer(bool[,] passable, bool[,] breakable,
            int defensibilityRadius, int chokepointRadius, int coverRadius)
        {
            _passable = passable;
            _breakable = breakable;
            _w = passable.GetLength(0);
            _h = passable.GetLength(1);
            _defensibilityRadius = Mathf.Max(1, defensibilityRadius);
            _chokepointRadius = Mathf.Max(1, chokepointRadius);
            _coverRadius = Mathf.Max(1, coverRadius);
        }

        /// <summary>Computes the spawn-independent grids (defensibility, chokepoint, cover, openness).</summary>
        public void Analyze()
        {
            _defensibility = new float[_w, _h];
            _chokepoint = new float[_w, _h];
            _cover = new float[_w, _h];
            _openness = new float[_w, _h];

            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    if (!_passable[x, y]) continue;
                    _defensibility[x, y] = ComputeDefensibility(x, y);
                    _chokepoint[x, y] = ComputeChokepoint(x, y);
                    _cover[x, y] = ComputeCover(x, y);
                }
            }

            ComputeOpenness();
        }

        // ── Per-cell metrics ──────────────────────────────────────────────────

        private float ComputeDefensibility(int cx, int cy)
        {
            int impassable = 0, total = 0;
            int r = _defensibilityRadius;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (dx * dx + dy * dy > r * r) continue; // disk
                    total++;
                    if (IsImpassable(cx + dx, cy + dy)) impassable++;
                }
            }
            return total > 0 ? (float)impassable / total : 0f;
        }

        private float ComputeChokepoint(int cx, int cy)
        {
            // Opposing impassable masses across the cell => a narrow passage.
            Vector2Int[] dirs =
            {
                new Vector2Int(1, 0), new Vector2Int(0, 1),
                new Vector2Int(1, 1), new Vector2Int(1, -1),
            };
            int blockedPairs = 0;
            foreach (var d in dirs)
            {
                bool a = ImpassableWithin(cx, cy, d.x, d.y, _chokepointRadius);
                bool b = ImpassableWithin(cx, cy, -d.x, -d.y, _chokepointRadius);
                if (a && b) blockedPairs++;
            }
            // 4 = fully boxed in (a pocket, not a passage) — discount it.
            if (blockedPairs >= 4) return 0f;
            return blockedPairs / 3f;
        }

        private float ComputeCover(int cx, int cy)
        {
            int breakable = 0, total = 0;
            int r = _coverRadius;
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (dx * dx + dy * dy > r * r) continue;
                    total++;
                    if (InBounds(cx + dx, cy + dy) && _breakable[cx + dx, cy + dy]) breakable++;
                }
            }
            return total > 0 ? (float)breakable / total : 0f;
        }

        private void ComputeOpenness()
        {
            var regionId = new int[_w, _h];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                    regionId[x, y] = -1;

            var sizes = new List<int>();
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            int maxSize = 1;

            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    if (!_passable[x, y] || regionId[x, y] != -1) continue;

                    int id = sizes.Count;
                    int size = 0;
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(new Vector2Int(x, y));
                    regionId[x, y] = id;
                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        size++;
                        foreach (var d in dirs)
                        {
                            int nx = c.x + d.x, ny = c.y + d.y;
                            if (InBounds(nx, ny) && _passable[nx, ny] && regionId[nx, ny] == -1)
                            {
                                regionId[nx, ny] = id;
                                queue.Enqueue(new Vector2Int(nx, ny));
                            }
                        }
                    }
                    sizes.Add(size);
                    if (size > maxSize) maxSize = size;
                }
            }

            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                    if (regionId[x, y] >= 0)
                        _openness[x, y] = (float)sizes[regionId[x, y]] / maxSize;
        }

        /// <summary>BFS step-distance over passable cells from the chosen spawn. Call after spawn is picked.</summary>
        public void ComputeDistanceField(Vector3Int spawn)
        {
            _distance = new int[_w, _h];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                    _distance[x, y] = -1;

            if (!InBounds(spawn.x, spawn.y) || !_passable[spawn.x, spawn.y]) return;

            var queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(spawn.x, spawn.y));
            _distance[spawn.x, spawn.y] = 0;
            _maxDistance = 1;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int dist = _distance[c.x, c.y];
                foreach (var d in dirs)
                {
                    int nx = c.x + d.x, ny = c.y + d.y;
                    if (InBounds(nx, ny) && _passable[nx, ny] && _distance[nx, ny] < 0)
                    {
                        _distance[nx, ny] = dist + 1;
                        if (dist + 1 > _maxDistance) _maxDistance = dist + 1;
                        queue.Enqueue(new Vector2Int(nx, ny));
                    }
                }
            }
        }

        // ── Query API ─────────────────────────────────────────────────────────

        public float GetDefensibility(Vector3Int c) => InBounds(c.x, c.y) && _defensibility != null ? _defensibility[c.x, c.y] : 0f;
        public float GetChokepoint(Vector3Int c)    => InBounds(c.x, c.y) && _chokepoint != null ? _chokepoint[c.x, c.y] : 0f;
        public float GetCover(Vector3Int c)          => InBounds(c.x, c.y) && _cover != null ? _cover[c.x, c.y] : 0f;
        public float GetOpenness(Vector3Int c)       => InBounds(c.x, c.y) && _openness != null ? _openness[c.x, c.y] : 0f;
        public int GetDistanceFromSpawn(Vector3Int c) => InBounds(c.x, c.y) && _distance != null ? _distance[c.x, c.y] : -1;

        /// <summary>Distance from spawn normalised to [0,1] by the furthest reachable cell.</summary>
        public float GetNormalizedDistance(Vector3Int c)
        {
            int d = GetDistanceFromSpawn(c);
            return d < 0 ? 0f : (float)d / _maxDistance;
        }

        public bool IsReachable(Vector3Int c) => GetDistanceFromSpawn(c) >= 0;

        /// <summary>
        /// Returns up to <paramref name="n"/> cells with the highest <paramref name="scorer"/> value,
        /// among passable cells passing the optional <paramref name="filter"/>. Highest first.
        /// </summary>
        public List<Vector3Int> GetTopScoringCells(System.Func<Vector3Int, float> scorer, int n,
            System.Func<Vector3Int, bool> filter = null)
        {
            var scored = new List<(Vector3Int cell, float score)>();
            for (int y = 0; y < _h; y++)
            {
                for (int x = 0; x < _w; x++)
                {
                    if (!_passable[x, y]) continue;
                    var cell = new Vector3Int(x, y, 0);
                    if (filter != null && !filter(cell)) continue;
                    scored.Add((cell, scorer(cell)));
                }
            }
            scored.Sort((a, b) => b.score.CompareTo(a.score));

            var result = new List<Vector3Int>(Mathf.Min(n, scored.Count));
            for (int i = 0; i < scored.Count && i < n; i++) result.Add(scored[i].cell);
            return result;
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private bool ImpassableWithin(int cx, int cy, int dx, int dy, int radius)
        {
            for (int t = 1; t <= radius; t++)
                if (IsImpassable(cx + dx * t, cy + dy * t)) return true;
            return false;
        }

        /// <summary>Out-of-bounds counts as impassable (the border is solid).</summary>
        private bool IsImpassable(int x, int y) => !InBounds(x, y) || !_passable[x, y];

        private bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < _w && y < _h;
    }
}
