/// <summary>
/// Pure-rendering 2.5D visual profile for a block (Stage 8). Reserved cosmetic tints for future wall
/// shading; the depth itself now comes from a ground drop-shadow the DepthRenderer casts south of raised
/// blocks (gated by <see cref="BlockDefinition.blockHeight"/>), not from extruded geometry — so walls never
/// overlap vehicles and nothing clips. The simulation never reads any of this.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.World
{
    [Serializable]
    public class BlockVisualProfile
    {
        [Tooltip("Reserved cosmetic tints (not currently used by the renderer).")]
        public Color topTint = Color.white;
        public Color sideTint = new Color(0.5f, 0.5f, 0.55f);
    }
}
