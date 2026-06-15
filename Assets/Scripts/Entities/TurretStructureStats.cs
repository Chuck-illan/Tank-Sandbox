/// <summary>
/// Tuning for a stationary turret structure: health, proximity/engage ranges, turret turn rate,
/// accuracy, and weapon. Separate from EnemyTankStats because turrets don't move (no speed/traction).
/// </summary>
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Entities
{
    [CreateAssetMenu(fileName = "TurretStructureStats", menuName = "Tank Sandbox/Entities/Turret Structure Stats", order = 2)]
    public class TurretStructureStats : ScriptableObject
    {
        [Header("Health")]
        public float maxHealth = 80f;

        [Header("Ranges")]
        [Tooltip("Player must come within this distance to activate the turret.")]
        public float detectionRange = 12f;
        [Tooltip("Turret fires when the player is within this distance.")]
        public float engageRange = 11f;

        [Header("Turret")]
        public float turnRate = 120f;
        [Tooltip("Random aim error in degrees while firing.")]
        public float aimErrorDegrees = 4f;

        [Header("Armament")]
        public WeaponDefinition weapon;
    }
}
