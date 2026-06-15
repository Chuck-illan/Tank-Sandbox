/// <summary>
/// Serializable description of how a terrain tile modifies a vehicle's movement.
/// This is the canonical terrain-effect payload: WorldManager.GetTerrainAt returns it
/// (Stage 3 movement consumes it) and ITerrainEffectable.ApplyTerrainEffect receives it.
/// Keep field set stable — it is a cross-stage seam.
/// </summary>
using System;

namespace TankSandbox.World
{
    [Serializable]
    public class TerrainEffectData
    {
        /// <summary>Top speed multiplier. 1 = normal, mud &lt; 1, ice/road &gt; 1.</summary>
        public float speedMultiplier = 1f;

        /// <summary>How quickly the vehicle reaches its target speed. 1 = normal.</summary>
        public float accelerationMultiplier = 1f;

        /// <summary>How quickly the vehicle can rotate. 1 = normal.</summary>
        public float turnRateMultiplier = 1f;

        /// <summary>Grip. Lower = more slide/drift (water, ice). 1 = full traction.</summary>
        public float tractionMultiplier = 1f;

        /// <summary>If true, ground vehicles cannot enter (e.g. deep water).</summary>
        public bool isImpassableToGround = false;

        /// <summary>Shared, read-only "no effect" instance representing open ground.</summary>
        public static TerrainEffectData Normal => new TerrainEffectData();
    }
}
