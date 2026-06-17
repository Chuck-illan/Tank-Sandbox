/// <summary>
/// The "who is asking?" payload for movement decisions: a vehicle's locomotion style, its water
/// capability flags, and its per-terrain modifier table. Locomotion and water capability are
/// independent axes — amphibiousness is a flag, not a locomotion type (the APC is Tracked AND
/// amphibious). Consumed by the per-vehicle passability seam (WorldManager.IsPassable(pos, caps)),
/// the hull controllers' water-edge slide, and TerrainEffector's modifier composition. Defaults match
/// today's un-modified ground tank, so a vehicle configured with a fresh instance behaves identically
/// to the v0.5 tank. Plumbed but largely inert until Stage 7 introduces water tiers.
/// </summary>
using System;

namespace TankSandbox.Entities
{
    [Serializable]
    public class VehicleCapabilities
    {
        public Locomotion locomotion = Locomotion.Tracked;

        /// <summary>Everyone crosses shallow water by default; gated in Stage 7 once the tier exists.</summary>
        public bool canTraverseShallowWater = true;

        /// <summary>Amphibious flag — only the APC sets this true. Gates deep/impassable water.</summary>
        public bool canTraverseDeepWater = false;

        /// <summary>Multiplies a tile's base TerrainEffectData per terrain id. Empty = identity.</summary>
        public TerrainModifierTable terrainModifiers = new TerrainModifierTable();
    }
}
