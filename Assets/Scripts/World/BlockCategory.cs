/// <summary>
/// Classifies a block's gameplay role. Drives which Tilemap layer it lives on
/// (Terrain vs Obstacle) and how WorldManager treats collisions and damage.
/// </summary>
namespace TankSandbox.World
{
    public enum BlockCategory
    {
        /// <summary>Indestructible obstacle. Blocks movement and shots; cannot be damaged.</summary>
        Solid,

        /// <summary>Destructible obstacle. Blocks movement until its health is depleted.</summary>
        Breakable,

        /// <summary>Walkable ground that modifies movement (grass, mud, sand, water).</summary>
        Terrain
    }
}
