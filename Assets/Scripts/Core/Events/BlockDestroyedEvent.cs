/// <summary>
/// Fired by WorldManager when a breakable block's health reaches zero and it is removed.
/// Combat (scoring), audio, and VFX systems subscribe independently via EventBus.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct BlockDestroyedEvent
    {
        public Vector3Int Cell;
        public string BlockId;
        public Vector3 WorldPosition;
    }
}
