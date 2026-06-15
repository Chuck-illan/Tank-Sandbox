/// <summary>
/// Fired when the player tank is destroyed. Position is provided so the camera,
/// VFX, and game-over UI can all react independently via EventBus.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct PlayerDiedEvent
    {
        public Vector3 Position;
    }
}
