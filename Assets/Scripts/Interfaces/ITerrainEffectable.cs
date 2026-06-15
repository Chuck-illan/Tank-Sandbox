/// <summary>
/// Implemented by entities whose movement or behaviour is modified by terrain blocks
/// (grass, mud, sand, water). The world/movement system calls ApplyTerrainEffect when an
/// entity enters a terrain tile. The TerrainEffectData payload lives in TankSandbox.World
/// so it can be shared by WorldManager.GetTerrainAt and this interface (single source of truth).
/// </summary>
using TankSandbox.World;

namespace TankSandbox.Interfaces
{
    public interface ITerrainEffectable
    {
        void ApplyTerrainEffect(TerrainEffectData data);
    }
}
