/// <summary>
/// Fired by TerrainEffector only when the terrain block beneath an entity changes (not every
/// frame). Lets audio (surface footstep/engine sfx) and VFX react to surface transitions cheaply.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct TerrainChangedEvent
    {
        public string TerrainBlockId;
        public Vector2 Position;
    }
}
