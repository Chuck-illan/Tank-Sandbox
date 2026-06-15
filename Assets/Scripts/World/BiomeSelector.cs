/// <summary>
/// Deterministically chooses a BiomeDefinition for a map seed. This REPLACES the old hardcoded
/// terrain palette path: instead of fixed per-zone palettes, the whole map's terrain composition now
/// comes from the selected biome. A forced biome (set in config for testing) overrides selection.
/// Pure/static — same seed always yields the same biome.
/// </summary>
using System.Collections.Generic;

namespace TankSandbox.World
{
    public static class BiomeSelector
    {
        // Distinct multiplier so the biome stream is reproducible but independent of the terrain RNG.
        private const int SeedSalt = 0x6B10E5;

        /// <summary>
        /// Returns the forced biome if set, otherwise a seed-deterministic pick from <paramref name="biomes"/>.
        /// Returns null if no biomes are available.
        /// </summary>
        public static BiomeDefinition Select(int seed, IReadOnlyList<BiomeDefinition> biomes, BiomeDefinition forced)
        {
            if (forced != null) return forced;
            if (biomes == null || biomes.Count == 0) return null;

            var rng = new System.Random(unchecked(seed ^ SeedSalt));
            return biomes[rng.Next(biomes.Count)];
        }
    }
}
