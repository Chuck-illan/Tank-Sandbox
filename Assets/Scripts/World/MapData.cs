/// <summary>
/// Result of a map generation pass. Pure data — no scene references — so it can be passed to
/// spawners, the camera, UI, or serialized for "load this exact map" features later.
/// Positions are in world space; zone bounds are echoed in cell coordinates.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    public class MapData
    {
        public int Seed;
        public Vector2 SpawnPoint;
        public Vector2 ObjectivePoint;
        public Vector2 ExtractionPoint;

        /// <summary>Cell coordinates of each generated point (handy for grid-space logic).</summary>
        public Vector3Int SpawnCell;
        public Vector3Int ObjectiveCell;
        public Vector3Int ExtractionCell;

        public readonly List<(string name, RectInt bounds, ZoneType type)> Zones
            = new List<(string, RectInt, ZoneType)>();
    }
}
