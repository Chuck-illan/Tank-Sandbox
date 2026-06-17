/// <summary>
/// Authored recipe for a procedurally generated map. Terrain-aware worldgen pass: the hardcoded zone
/// rectangles and per-zone palettes are GONE — terrain composition now comes from a seed-selected
/// BiomeDefinition, and placement comes from tactical analysis + a DifficultyProfile. Everything stays
/// data-driven and reproducible: same config + same seed = identical map.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    [CreateAssetMenu(fileName = "MapGenerationConfig", menuName = "Tank Sandbox/World/Map Generation Config", order = 20)]
    public class MapGenerationConfig : ScriptableObject
    {
        [Header("Dimensions (cells)")]
        public int width = 96;
        public int height = 96;

        [Header("Determinism")]
        [Tooltip("Fixed seed for reproducible maps. Use the same value to regenerate identically.")]
        public int seed = 12345;

        [Header("Biome (replaces hardcoded palette)")]
        [Tooltip("Candidate biomes; one is chosen deterministically per seed.")]
        public List<BiomeDefinition> biomes = new List<BiomeDefinition>();
        [Tooltip("If set, always use this biome (testing). Overrides seed selection.")]
        public BiomeDefinition forcedBiome;

        [Header("Difficulty (stub source — Stage 5's LevelController will drive this)")]
        [Range(0f, 1f)]
        [Tooltip("Scales strategic placement/fortification. TODO (Stage 5): set per level via " +
                 "MapGenerator.Generate(seed, difficulty).")]
        public float difficulty = 0.5f;
        public DifficultyProfile difficultyProfile;

        [Header("Terrain Noise")]
        [Tooltip("Perlin sample scale. Smaller = larger, smoother terrain patches.")]
        public float terrainNoiseScale = 0.08f;
        [Tooltip("Majority-smoothing passes applied to ground terrain to remove single-cell speckle.")]
        public int terrainSmoothingIterations = 2;

        [Header("Cellular Automata (obstacles + water)")]
        public int caIterations = 5;
        [Tooltip("An OPEN cell becomes solid when it has at least this many solid 8-neighbours.")]
        public int caBirthLimit = 5;
        [Tooltip("A SOLID cell stays solid at >= this many solid 8-neighbours.")]
        public int caSurvivalLimit = 4;

        [Tooltip("Obstacle initial-fill chance at biome obstacleDensity 0.")]
        [Range(0f, 1f)] public float caObstacleFillMin = 0.42f;
        [Tooltip("Obstacle initial-fill chance at biome obstacleDensity 1.")]
        [Range(0f, 1f)] public float caObstacleFillMax = 0.52f;
        [Tooltip("Obstacle regions smaller than this (cells) are removed — kills lonely blocks.")]
        public int minObstacleClusterSize = 3;
        [Tooltip("Water regions smaller than this are removed — no single-tile puddles.")]
        public int minWaterClusterSize = 5;
        [Tooltip("Water cells within this many cells of the nearest shore are SHALLOW; deeper cells are " +
                 "DEEP. Small puddles (no cell far enough from shore) end up all-shallow/passable; large " +
                 "bodies get deep cores with natural shallow margins. A biome may override (>0).")]
        public int shallowMarginCells = 2;

        [Header("Tactical Analysis Radii (cells)")]
        public int defensibilityRadius = 4;
        public int chokepointRadius = 3;
        public int coverRadius = 3;

        [Header("Border")]
        [Tooltip("Indestructible block forming the map perimeter.")]
        public BlockDefinition borderBlock;
    }
}
