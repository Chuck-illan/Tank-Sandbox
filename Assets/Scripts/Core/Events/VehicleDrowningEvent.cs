/// <summary>
/// Published by DrowningHazard the moment a non-amphibious vehicle starts sinking in deep water (before
/// the grace window elapses). HUD/audio hook here for a "DROWNING" warning; the vehicle may still recover
/// by reversing onto passable ground. Plain EventBus payload.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct VehicleDrowningEvent
    {
        public GameObject Vehicle;
        public Vector2 Position;
        public bool IsPlayer;
    }
}
