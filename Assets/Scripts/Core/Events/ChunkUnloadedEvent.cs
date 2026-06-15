/// <summary>
/// Fired by ChunkManager when a chunk is deactivated because it left the active radius.
/// Lets dependent systems despawn/disable their contents for that chunk.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct ChunkUnloadedEvent
    {
        public Vector2Int ChunkCoord;
    }
}
