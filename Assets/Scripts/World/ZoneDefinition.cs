/// <summary>
/// Describes one region of a generated map: its bounds (in cell coordinates), the terrain and
/// obstacle palettes to draw from, and how densely to scatter obstacles. Zones let a single map
/// mix open fields, tight canyons, and fortified enemy bases.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    public enum ZoneType
    {
        OpenField,
        Canyon,
        EnemyBase
    }

    [Serializable]
    public class ZoneDefinition
    {
        public string zoneName = "Zone";
        public ZoneType zoneType = ZoneType.OpenField;

        [Tooltip("Bounds in CELL coordinates (x, y = min corner; width, height = size).")]
        public RectInt bounds = new RectInt(0, 0, 32, 32);

        [Tooltip("Terrain blocks chosen via noise bands (ordered low->high noise value).")]
        public List<BlockDefinition> terrainPalette = new List<BlockDefinition>();

        [Tooltip("Obstacle blocks scattered across the zone (solid/breakable).")]
        public List<BlockDefinition> obstaclePalette = new List<BlockDefinition>();

        [Range(0f, 1f)]
        [Tooltip("Fraction of passable cells that receive a scattered obstacle.")]
        public float obstacleDensity = 0.1f;
    }
}
