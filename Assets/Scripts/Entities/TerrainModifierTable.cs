/// <summary>
/// Per-vehicle, per-terrain movement multipliers that *compose* (multiply) on top of a tile's base
/// <see cref="TankSandbox.World.TerrainEffectData"/> — it never replaces or mutates the shared base
/// instance, it returns a fresh composed copy. Keyed by terrain <c>blockId</c> so authoring a new
/// terrain needs no code. Default = empty list = identity (1× everywhere), so a vehicle with an empty
/// table moves exactly as the un-modified tank does. Inert this stage (no terrain carries an entry yet);
/// Stage 7 water tiers are the first consumers. Deliberately does NOT add fields to TerrainEffectData,
/// which is a frozen seam.
/// </summary>
using System;
using System.Collections.Generic;
using TankSandbox.World;

namespace TankSandbox.Entities
{
    [Serializable]
    public class TerrainModifierTable
    {
        [Serializable]
        public struct Entry
        {
            /// <summary>Terrain block this entry applies to (matches BlockDefinition.blockId).</summary>
            public string blockId;
            public float speedMultiplier;
            public float accelerationMultiplier;
            public float turnRateMultiplier;
            public float tractionMultiplier;
        }

        public List<Entry> entries = new List<Entry>();

        /// <summary>
        /// Returns <paramref name="baseEffect"/> composed with this table's entry for
        /// <paramref name="blockId"/>. If no entry matches (the common Stage 6 case), the base instance
        /// is returned unchanged — identity. When an entry matches, a NEW TerrainEffectData is returned
        /// (the base is never mutated, because GetTerrainAt hands out a shared reference).
        /// <c>isImpassableToGround</c> is copied through untouched; whether a vehicle may actually enter
        /// impassable terrain is decided by <see cref="VehicleCapabilities"/>, not by these multipliers.
        /// </summary>
        public TerrainEffectData Compose(string blockId, TerrainEffectData baseEffect)
        {
            if (baseEffect == null || string.IsNullOrEmpty(blockId) || entries == null)
                return baseEffect;

            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.blockId != blockId) continue;
                return new TerrainEffectData
                {
                    speedMultiplier        = baseEffect.speedMultiplier        * e.speedMultiplier,
                    accelerationMultiplier = baseEffect.accelerationMultiplier * e.accelerationMultiplier,
                    turnRateMultiplier     = baseEffect.turnRateMultiplier     * e.turnRateMultiplier,
                    tractionMultiplier     = baseEffect.tractionMultiplier     * e.tractionMultiplier,
                    isImpassableToGround   = baseEffect.isImpassableToGround,
                };
            }
            return baseEffect; // no entry — identity
        }
    }
}
