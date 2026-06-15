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

        [Tooltip("Ascending thresholds (0-1) mapping a noise value to an index in a zone's terrain " +
                 "palette. With N palette entries, provide N-1 thresholds. Empty = even split.")]
        public List<float> terrainBandThresholds = new List<float>();

        [Header("Border")]
        [Tooltip("Indestructible block forming the map perimeter.")]
        public BlockDefinition borderBlock;
    }
}
