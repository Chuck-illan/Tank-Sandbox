/// <summary>
/// Allegiance used for friend/foe checks across combat. Projectiles and AI read it to decide
/// whether a target is hostile and whether friendly fire applies.
/// </summary>
namespace TankSandbox.Combat
{
    public enum Faction
    {
        Player,
        Enemy,
        Neutral
    }
}
