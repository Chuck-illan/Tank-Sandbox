/// <summary>
/// Fired by PlayerSpawner once the player tank has been instantiated into the world. The camera,
/// HUD, and (later) enemy AI subscribe to acquire the player without holding a hard reference to
/// the spawner.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct PlayerSpawnedEvent
    {
        public GameObject PlayerTank;
        public Vector2 Position;
    }
}
