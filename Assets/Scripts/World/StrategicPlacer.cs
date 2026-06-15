/// <summary>
/// Turns tactical analysis + a resolved difficulty into concrete placement: player spawn, enemy base
/// centre, objective, extraction, the approach vector, and the turret / enemy-spawn / extra-cover cells
/// that fortify the base against the player's likely route. This REPLACES the old fixed-zone +
/// ObjectiveSpawner placement. It outputs positions only — it never spawns prefabs. Deterministic given
/// the analyzer (pure terrain) and the seeded RNG.
///
/// Difficulty scaling: higher difficulty raises the defensibility/chokepoint/cover weights for base
/// selection, increases turret/enemy counts, and increases FlankDenialBias so turrets shift from a
/// naive ring around the base toward chokepoints that cover the approach (flank denial).
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    public class StrategicPlacer
    {
        /// <summary>Pure-data placement result, copied into MapData by MapGenerator.</summary>
        public class PlacementResult
        {
            public Vector3Int SpawnCell;
            public Vector3Int BaseCell;
            public Vector3Int ObjectiveCell;
            public Vector3Int ExtractionCell;
            public Vector2 ApproachDir;                 // unit, spawn -> base (cell space == world space)
            public readonly List<Vector3Int> TurretCells = new List<Vector3Int>();
            public readonly List<Vector3Int> EnemyCells = new List<Vector3Int>();
            public readonly List<Vector3Int> CoverCells = new List<Vector3Int>();
        }

        private readonly TacticalAnalyzer _a;
        private readonly ResolvedDifficulty _d;
        private readonly System.Func<Vector3Int, bool> _isNavigable;
        private readonly System.Random _rng;
        private readonly int _w, _h;

        // Tunables (could move to config later; sensible defaults for a ~96² map).
        private const int EdgeBand = 12;          // "near a map edge" threshold for the spawn
        private const float MinBaseDistanceFrac = 0.45f; // base must be at least this far (normalised) from spawn
        private const int TopN = 12;              // weighted-random pool size for variety
        private const int FortifyRadius = 9;      // turret/enemy candidates within this of the base
        private const int TurretMinSeparation = 3;
        private const int EnemyMinSeparation = 2;

        public StrategicPlacer(TacticalAnalyzer analyzer, ResolvedDifficulty difficulty,
            System.Func<Vector3Int, bool> isNavigable, int width, int height, System.Random rng)
        {
            _a = analyzer;
            _d = difficulty;
            _isNavigable = isNavigable;
            _w = width;
            _h = height;
            _rng = rng;
        }

        public PlacementResult Place()
        {
            var r = new PlacementResult();

            // 1) Player spawn: open, low-defensibility, near a map edge — a fair start.
            r.SpawnCell = PickSpawn();
            _a.ComputeDistanceField(r.SpawnCell);

            // 2) Enemy base: weighted tactical score, far from spawn.
            r.BaseCell = PickBase(r.SpawnCell);
            r.ObjectiveCell = r.BaseCell; // deepest, most defended point

            // 3) Extraction near spawn (fall-back-to-start).
            r.ExtractionCell = PickExtraction(r.SpawnCell);

            // 4) Approach vector.
            Vector2 approach = new Vector2(r.BaseCell.x - r.SpawnCell.x, r.BaseCell.y - r.SpawnCell.y);
            r.ApproachDir = approach.sqrMagnitude > 0.0001f ? approach.normalized : Vector2.up;

            // 5) Fortification.
            PlaceTurrets(r);
            PlaceEnemies(r);
            PlaceExtraCover(r);
            return r;
        }

        // ── Spawn ─────────────────────────────────────────────────────────────

        private Vector3Int PickSpawn()
        {
            float Scorer(Vector3Int c) => _a.GetOpenness(c) + (1f - _a.GetDefensibility(c));
            bool Filter(Vector3Int c) => _isNavigable(c) && IsNearEdge(c);

            var top = _a.GetTopScoringCells(Scorer, TopN, Filter);
            if (top.Count == 0)
                top = _a.GetTopScoringCells(Scorer, TopN, c => _isNavigable(c)); // relax if no edge cell fits
            return top.Count > 0 ? top[_rng.Next(top.Count)] : new Vector3Int(_w / 2, 2, 0);
        }

        // ── Base ──────────────────────────────────────────────────────────────

        private Vector3Int PickBase(Vector3Int spawn)
        {
            float Scorer(Vector3Int c) =>
                _d.DefensibilityWeight * _a.GetDefensibility(c) +
                _d.ChokepointWeight * _a.GetChokepoint(c) +
                _d.DistanceFromSpawnWeight * _a.GetNormalizedDistance(c) +
                _d.CoverWeight * _a.GetCover(c);

            bool FarEnough(Vector3Int c) =>
                _isNavigable(c) && _a.IsReachable(c) && _a.GetNormalizedDistance(c) >= MinBaseDistanceFrac;

            var top = _a.GetTopScoringCells(Scorer, TopN, FarEnough);
            if (top.Count == 0) // tiny/cramped map: relax the distance requirement
                top = _a.GetTopScoringCells(Scorer, TopN, c => _isNavigable(c) && _a.IsReachable(c));
            return top.Count > 0 ? top[_rng.Next(top.Count)] : spawn;
        }

        private Vector3Int PickExtraction(Vector3Int spawn)
        {
            // Nearest navigable cell a few steps from spawn (so it isn't exactly on top of it).
            for (int radius = 2; radius < 10; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Mathf.Abs(dx) != radius && Mathf.Abs(dy) != radius) continue;
                        var c = new Vector3Int(spawn.x + dx, spawn.y + dy, 0);
                        if (_isNavigable(c) && _a.IsReachable(c)) return c;
                    }
                }
            }
            return spawn;
        }

        // ── Fortification ─────────────────────────────────────────────────────

        private void PlaceTurrets(PlacementResult r)
        {
            Vector2 fromBaseToSpawn = -r.ApproachDir; // turrets covering the approach face the spawn

            float Scorer(Vector3Int c)
            {
                Vector2 toCell = new Vector2(c.x - r.BaseCell.x, c.y - r.BaseCell.y);
                float approachCoverage = toCell.sqrMagnitude > 0.01f
                    ? Mathf.Max(0f, Vector2.Dot(toCell.normalized, fromBaseToSpawn))
                    : 0f;
                float tactical = _a.GetDefensibility(c) + _a.GetChokepoint(c) + approachCoverage;
                // Low difficulty => mostly defensibility (ring); high => chokepoints + approach denial.
                return Mathf.Lerp(_a.GetDefensibility(c), tactical, _d.FlankDenialBias);
            }

            bool Filter(Vector3Int c) => _isNavigable(c) && WithinBase(c, r.BaseCell);

            var candidates = _a.GetTopScoringCells(Scorer, TopN * 4, Filter);
            PickSpaced(candidates, _d.TurretCount, TurretMinSeparation, r.TurretCells);
        }

        private void PlaceEnemies(PlacementResult r)
        {
            float Scorer(Vector3Int c)
            {
                float distNorm = Vector2.Distance(new Vector2(c.x, c.y),
                    new Vector2(r.BaseCell.x, r.BaseCell.y)) / Mathf.Max(1, FortifyRadius);
                return (1f - Mathf.Clamp01(distNorm)) + 0.3f * _a.GetOpenness(c); // near base, some room
            }

            bool Filter(Vector3Int c) =>
                _isNavigable(c) && _a.IsReachable(c) && WithinBase(c, r.BaseCell);

            var candidates = _a.GetTopScoringCells(Scorer, TopN * 4, Filter);
            PickSpaced(candidates, _d.EnemyCount, EnemyMinSeparation, r.EnemyCells, r.TurretCells);
        }

        private void PlaceExtraCover(PlacementResult r)
        {
            if (_d.ExtraCover <= 0) return;
            Vector2 fromBaseToSpawn = -r.ApproachDir;

            // Cover ring on the approach (spawn-facing) side of the base.
            float Scorer(Vector3Int c)
            {
                Vector2 toCell = new Vector2(c.x - r.BaseCell.x, c.y - r.BaseCell.y);
                float dist = toCell.magnitude;
                if (dist < 2f || dist > 5f) return float.NegativeInfinity; // a ring, not on the base itself
                float facing = toCell.sqrMagnitude > 0.01f ? Vector2.Dot(toCell.normalized, fromBaseToSpawn) : 0f;
                return Mathf.Max(0f, facing);
            }

            bool Filter(Vector3Int c) => _isNavigable(c); // must currently be passable to become cover
            var candidates = _a.GetTopScoringCells(Scorer, _d.ExtraCover * 3, Filter);
            PickSpaced(candidates, _d.ExtraCover, 1, r.CoverCells);
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private bool IsNearEdge(Vector3Int c)
        {
            int margin = Mathf.Min(Mathf.Min(c.x - 1, c.y - 1), Mathf.Min(_w - 2 - c.x, _h - 2 - c.y));
            return margin <= EdgeBand;
        }

        private bool WithinBase(Vector3Int c, Vector3Int baseCell)
        {
            int dx = c.x - baseCell.x, dy = c.y - baseCell.y;
            return dx * dx + dy * dy <= FortifyRadius * FortifyRadius;
        }

        /// <summary>Greedily takes the highest-scoring candidates that respect a minimum spacing.</summary>
        private void PickSpaced(List<Vector3Int> candidates, int count, int minSep,
            List<Vector3Int> output, List<Vector3Int> alsoAvoid = null)
        {
            int minSepSq = minSep * minSep;
            foreach (var c in candidates)
            {
                if (output.Count >= count) break;
                if (TooClose(c, output, minSepSq)) continue;
                if (alsoAvoid != null && TooClose(c, alsoAvoid, minSepSq)) continue;
                output.Add(c);
            }
        }

        private static bool TooClose(Vector3Int c, List<Vector3Int> placed, int minSepSq)
        {
            foreach (var p in placed)
            {
                int dx = c.x - p.x, dy = c.y - p.y;
                if (dx * dx + dy * dy < minSepSq) return true;
            }
            return false;
        }
    }
}
