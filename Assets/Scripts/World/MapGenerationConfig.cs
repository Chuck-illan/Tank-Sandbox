/// <summary>
/// Authored recipe for a procedurally generated map. Everything the generator needs lives here
/// so maps are fully data-driven and reproducible: same config + same seed = identical map.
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

        [Header("Zones")]
        public List<ZoneDefinition> zones = new List<ZoneDefinition>();

        [Header("Terrain Noise")]
        [Tooltip("Perlin sample scale. Smaller = larger, smoother terrain patches.")]
        public float terrainNoiseScale = 0.08f;

        [Tooltip("Ascending thresholds (0-1) mapping a noise value to an index in a zone's PASSABLE " +
                 "terrain palette. With N passable entries, provide N-1 thresholds. Empty = even split.")]
        public List<float> terrainBandThresholds = new List<float>();

        [Tooltip("Majority-smoothing passes applied to ground terrain to remove single-cell speckle.")]
        public int terrainSmoothingIterations = 2;

        [Header("Cellular Automata (obstacles + water)")]
        [Tooltip("Smoothing iterations. More = smoother, more coherent masses (classic caves ~4-5).")]
        public int caIterations = 5;
        [Tooltip("An OPEN cell becomes solid when it has at least this many solid 8-neighbours.")]
        public int caBirthLimit = 5;
        [Tooltip("A SOLID cell stays solid when it has at least this many solid 8-neighbours " +
                 "(so it opens up at <= caSurvivalLimit-1).")]
        public int caSurvivalLimit = 4;

        [Tooltip("Initial obstacle fill chance at a zone's minimum obstacleDensity.")]
        [Range(0f, 1f)] public float caObstacleFillMin = 0.42f;
        [Tooltip("Initial obstacle fill chance at a zone's maximum obstacleDensity (1.0).")]
        [Range(0f, 1f)] public float caObstacleFillMax = 0.52f;
        [Tooltip("Obstacle regions smaller than this (in cells) are removed — kills lonely blocks.")]
        public int minObstacleClusterSize = 3;

        [Tooltip("Initial water fill chance in zones whose palette contains an impassable terrain.")]
        [Range(0f, 1f)] public float caWaterFill = 0.30f;
        [Tooltip("Water regions smaller than this are removed — no single-tile puddles.")]
        public int minWaterClusterSize = 5;

        [Header("Border")]
        [Tooltip("Indestructible block forming the map perimeter.")]
        public BlockDefinition borderBlock;
    }
}
