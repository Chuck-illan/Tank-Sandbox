/// <summary>
/// Fired by MapGenerator once a map has been fully generated and written into WorldManager.
/// Carries the seed (for reproducibility/logging) and the key navigation points so spawners,
/// camera, and UI can position themselves without referencing the generator directly.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct MapGeneratedEvent
    {
        public int Seed;
        public Vector2 SpawnPoint;
        public Vector2 ObjectivePoint;
        public Vector2 ExtractionPoint;
    }
}
