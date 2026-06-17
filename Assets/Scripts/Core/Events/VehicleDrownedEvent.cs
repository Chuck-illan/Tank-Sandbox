/// <summary>
/// Published by DrowningHazard when the grace window elapses with the vehicle still over deep water,
/// immediately before the lethal hit is routed through HealthSystem (so the normal death seam fires:
/// player → mission fail, enemy → EnemyDestroyedEvent + pool return). HUD/audio/score can react to a
/// "drowned" cause. Recovery (reversing out in time) does NOT publish this.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct VehicleDrownedEvent
    {
        public GameObject Vehicle;
        public Vector2 Position;
        public bool IsPlayer;
    }
}
