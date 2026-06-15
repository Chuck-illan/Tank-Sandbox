/// <summary>
/// Implemented by entities whose movement or behaviour is modified by terrain blocks
/// (grass, mud, sand, water). The world system calls ApplyTerrainEffect when an entity
/// enters a terrain tile.
/// </summary>

namespace TankSandbox.Interfaces
{
    /// <summary>
    /// Data passed to ApplyTerrainEffect. Expand fields as terrain types are defined.
    /// </summary>
    public struct TerrainEffectData
    {
        public string TerrainType;
        public float  SpeedMultiplier;
        public bool   BlocksMovement;
    }

    public interface ITerrainEffectable
    {
        void ApplyTerrainEffect(TerrainEffectData data);
    }
}
