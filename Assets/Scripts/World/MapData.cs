/// <summary>
/// Result of a map generation pass. Pure data — no scene references — so it can be passed to spawners,
/// the camera, UI, or serialized later. The original spawn/objective/extraction fields are KEPT (stable
/// seam); the terrain-aware worldgen pass adds the chosen biome, the difficulty used, the enemy base
/// centre + approach vector, and the strategic turret/enemy/region outputs. Positions are world space;
/// cells are grid coordinates.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    public class MapData
    {
        public int Seed;

        // ── Stable seam — do not remove ──
        public Vector2 SpawnPoint;
        public Vector2 ObjectivePoint;
        public Vector2 ExtractionPoint;
        public Vector3Int SpawnCell;
        public Vector3Int ObjectiveCell;
        public Vector3Int ExtractionCell;

        // ── Terrain-aware additions ──
        public BiomeDefinition Biome;
        public float Difficulty;

        public Vector2 EnemyBaseCenter;
        public Vector3Int EnemyBaseCell;
        public Vector2 ApproachVector;          // unit vector, spawn -> base

        public readonly List<Vector2> TurretPositions = new List<Vector2>();
        public readonly List<Vector2> EnemySpawnPositions = new List<Vector2>();

        /// <summary>Descriptive output regions (EnemyBase / Canyon / OpenField) for downstream + debug.</summary>
        public readonly List<ZoneDefinition> Regions = new List<ZoneDefinition>();
    }
}
