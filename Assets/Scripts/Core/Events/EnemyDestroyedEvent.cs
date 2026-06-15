/// <summary>
/// Fired whenever an enemy unit (tank or turret) is destroyed.
/// Used by scoring, mission objectives, and VFX systems.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct EnemyDestroyedEvent
    {
        public Vector3 Position;
        public string EnemyType;
    }
}
