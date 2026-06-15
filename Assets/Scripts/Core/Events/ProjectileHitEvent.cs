/// <summary>
/// Fired by a Projectile when it strikes a target (entity or block). Carries enough context for
/// VFX, audio, and feedback systems to react without referencing the projectile or combat code.
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct ProjectileHitEvent
    {
        public Vector2 Position;
        public GameObject HitObject;
        public float Damage;
        public Faction FiredBy;
    }
}
