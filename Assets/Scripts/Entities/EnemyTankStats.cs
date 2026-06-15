/// <summary>
/// Enemy tank tuning. Extends TankStats (so it reuses all the player's movement/health fields) and
/// adds AI ranges, accuracy, and the weapon to mount. Because it IS-A TankStats, the shared movement
/// code (EnemyHullDriver) consumes it without any special-casing.
/// </summary>
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Entities
{
    [CreateAssetMenu(fileName = "EnemyTankStats", menuName = "Tank Sandbox/Entities/Enemy Tank Stats", order = 1)]
    public class EnemyTankStats : TankStats
    {
        [Header("AI Ranges")]
        [Tooltip("Distance at which the enemy can first notice the player (with line of sight).")]
        public float detectionRange = 14f;
        [Tooltip("Preferred combat distance — the enemy moves to hold roughly this range.")]
        public float engageRange = 9f;
        [Tooltip("Beyond this distance (or with no LoS) the enemy loses the target.")]
        public float loseTargetRange = 20f;

        [Header("AI Accuracy")]
        [Tooltip("Random aim error in degrees applied while firing. Higher = worse shots.")]
        public float aimErrorDegrees = 7f;

        [Header("Armament")]
        public WeaponDefinition weapon;
    }
}
