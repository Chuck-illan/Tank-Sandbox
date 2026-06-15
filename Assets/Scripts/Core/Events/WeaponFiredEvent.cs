/// <summary>
/// Fired by WeaponController each time a weapon discharges. Audio (gunshot sfx) and any future
/// ammo/HUD systems subscribe; the firer is identified only by faction + position.
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct WeaponFiredEvent
    {
        public string WeaponId;
        public Vector2 Position;
        public Faction Faction;
    }
}
