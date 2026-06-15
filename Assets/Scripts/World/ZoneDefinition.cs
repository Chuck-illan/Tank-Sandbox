/// <summary>
/// REFACTOR (terrain-aware worldgen pass): ZoneDefinition is now an OUTPUT descriptor, not a
/// generation input. Previously the generator was handed fixed zone rectangles (with terrain/obstacle
/// palettes + density) and built the map inside them — which forced the enemy base to a fixed corner
/// and left empty bands at rectangle borders. Now terrain is generated first (biome-driven), analysed,
/// and placed strategically; AFTER that, MapGenerator labels descriptive soft regions for downstream
/// systems and debug overlays: EnemyBase around the chosen base, Canyon at strong chokepoints, and
/// OpenField for the remaining open terrain. The palette/density fields are gone — biomes own that now.
/// </summary>
using System;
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
        public string zoneName = "Region";
        public ZoneType zoneType = ZoneType.OpenField;

        [Tooltip("Descriptive bounds in CELL coordinates (output of generation, not an input).")]
        public RectInt bounds = new RectInt(0, 0, 0, 0);

        public ZoneDefinition() { }

        public ZoneDefinition(string name, ZoneType type, RectInt bounds)
        {
            zoneName = name;
            zoneType = type;
            this.bounds = bounds;
        }
    }
}
