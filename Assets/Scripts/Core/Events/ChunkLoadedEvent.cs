/// <summary>
/// Fired by ChunkManager when a chunk becomes active around the focus point. Future systems
/// (enemy spawning, AI activation, culling) subscribe to react to streaming without polling.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct ChunkLoadedEvent
    {
        public Vector2Int ChunkCoord;
    }
}
