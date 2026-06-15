/// <summary>
/// Tags a GameObject with a Faction. Added to the player tank (Player), enemy tanks and turret
/// structures (Enemy). Projectiles and AI use the static lookup to resolve a hit object's allegiance
/// without hard references between systems.
/// </summary>
using UnityEngine;

namespace TankSandbox.Combat
{
    public class FactionMember : MonoBehaviour
    {
        [SerializeField] private Faction _faction = Faction.Neutral;

        public Faction Faction => _faction;

        public void SetFaction(Faction faction) => _faction = faction;

        /// <summary>Resolves the faction of a GameObject, defaulting to Neutral if untagged.</summary>
        public static Faction Of(GameObject go)
        {
            if (go != null && go.TryGetComponent<FactionMember>(out var member))
                return member.Faction;
            return Faction.Neutral;
        }
    }
}
