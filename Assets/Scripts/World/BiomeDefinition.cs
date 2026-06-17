/// <summary>
/// Data-driven biome: the dynamic terrain palette that REPLACES the old hardcoded per-zone palettes.
/// Describes the weighted ground composition, how much water/obstacle to grow, which blocks to use
/// (pulled from the shared BlockRegistry), and optional cellular-automata tuning overrides so a biome
/// can be chunkier or sparser than the global default. Selected per-seed by BiomeSelector and consumed
/// by MapGenerator's terrain-first pass.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    /// <summary>One passable ground terrain and its relative share of the biome's land.</summary>
    [Serializable]
    public class BiomeTerrainBand
    {
        public BlockDefinition terrain;
        [Min(0f)] public float weight = 1f;
    }

    [CreateAssetMenu(fileName = "Biome", menuName = "Tank Sandbox/World/Biome Definition", order = 30)]
    public class BiomeDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string biomeId;
        public string displayName;

        [Header("Ground composition (passable terrain, weighted)")]
        [Tooltip("Passable ground terrains and their relative shares; chosen via a Perlin band.")]
        public List<BiomeTerrainBand> groundBands = new List<BiomeTerrainBand>();

        [Header("Water")]
        [Range(0f, 1f)]
        [Tooltip("Initial water fill chance for the water cellular-automata pass. 0 = no water.")]
        public float waterAmount = 0.2f;
        [Tooltip("Deep water block (impassable to ground). Painted in the interior of each water body.")]
        public BlockDefinition waterBlock;
        [Tooltip("Shallow water block (passable, slowed) for the margin around each body. Null = all-deep " +
                 "(back-compatible v0.6 behaviour).")]
        public BlockDefinition shallowWaterBlock;
        [Tooltip("Per-biome override for MapGenerationConfig.shallowMarginCells (distance-to-shore depth " +
                 "threshold). 0 = use the config value.")]
        public int shallowMarginOverride = 0;

        [Header("Obstacles")]
        [Tooltip("Solid/breakable blocks scattered (chosen uniformly). Repeat an entry to weight it.")]
        public List<BlockDefinition> obstaclePalette = new List<BlockDefinition>();
        [Range(0f, 1f)]
        [Tooltip("0..1 obstacle prevalence; mapped to a CA initial-fill chance by the config range.")]
        public float obstacleDensity = 0.3f;

        [Header("CA overrides (0 / -1 = use config default)")]
        [Tooltip("Override smoothing iterations for this biome's masses. 0 = use config.")]
        public int caIterationsOverride = 0;
        [Tooltip("Override obstacle initial-fill chance directly. <= 0 = derive from obstacleDensity.")]
        [Range(0f, 1f)] public float caObstacleFillOverride = 0f;

        /// <summary>Picks a ground block for a [0,1] noise value using the normalised band weights.</summary>
        public BlockDefinition PickGround(float noise01)
        {
            if (groundBands == null || groundBands.Count == 0) return null;

            float total = 0f;
            foreach (var b in groundBands)
                if (b != null && b.terrain != null) total += Mathf.Max(0f, b.weight);
            if (total <= 0f) return groundBands[0]?.terrain;

            float target = Mathf.Clamp01(noise01) * total;
            float acc = 0f;
            foreach (var b in groundBands)
            {
                if (b == null || b.terrain == null) continue;
                acc += Mathf.Max(0f, b.weight);
                if (target <= acc) return b.terrain;
            }
            // Fallback to the last valid band.
            for (int i = groundBands.Count - 1; i >= 0; i--)
                if (groundBands[i]?.terrain != null) return groundBands[i].terrain;
            return null;
        }
    }
}
