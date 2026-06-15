/// <summary>
/// Data-driven tuning for a tank chassis: health, movement, and rotation rates. Authored as a
/// .asset so designers can create distinct tanks (player, enemy variants) without code changes.
/// Consumed by TankHullController and TurretController; reused by enemies in Stage 4.
/// </summary>
using UnityEngine;

namespace TankSandbox.Entities
{
    [CreateAssetMenu(fileName = "TankStats", menuName = "Tank Sandbox/Entities/Tank Stats", order = 0)]
    public class TankStats : ScriptableObject
    {
        [Header("Health")]
        public float maxHealth = 100f;

        [Header("Movement")]
        [Tooltip("Top forward speed in units/second (before terrain modifiers).")]
        public float maxMoveSpeed = 6f;

        [Tooltip("How fast the tank approaches its target speed, units/second^2.")]
        public float acceleration = 18f;

        [Tooltip("Fraction of max speed available in reverse (0-1).")]
        [Range(0f, 1f)] public float reverseSpeedMultiplier = 0.5f;

        [Header("Rotation")]
        [Tooltip("Hull rotation rate in degrees/second.")]
        public float hullTurnRate = 140f;

        [Tooltip("Turret rotation rate in degrees/second.")]
        public float turretTurnRate = 320f;

        [Header("Traction")]
        [Tooltip("How quickly velocity realigns to the hull's facing. Higher = grippier, " +
                 "lower = more drift. Scaled per-terrain by TerrainEffectData.tractionMultiplier.")]
        public float baseTraction = 8f;
    }
}
