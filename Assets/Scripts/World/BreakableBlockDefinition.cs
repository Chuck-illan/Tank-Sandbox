/// <summary>
/// A destructible block (e.g. brick wall). Adds health and an optional replacement that
/// is placed when the block is destroyed (rubble/ground). Per-cell current health is NOT
/// stored here — it lives in WorldManager's parallel dictionary so a single shared asset
/// can back thousands of cells without a GameObject each.
/// </summary>
using UnityEngine;

namespace TankSandbox.World
{
    [CreateAssetMenu(fileName = "BreakableBlock", menuName = "Tank Sandbox/World/Breakable Block Definition", order = 1)]
    public class BreakableBlockDefinition : BlockDefinition
    {
        [Header("Breakable")]
        [Tooltip("Hit points before the block is destroyed.")]
        public float maxHealth = 100f;

        [Tooltip("Block placed in this cell after destruction (e.g. rubble/ground). Null = leave empty.")]
        public BlockDefinition replacementOnDestroy;

        [Tooltip("Optional VFX spawned on destruction. TODO: wire up a real prefab/pool.")]
        public GameObject destroyVFXPrefab;

        private void OnValidate()
        {
            // Breakable blocks are obstacles by definition.
            category = BlockCategory.Breakable;
            isPassable = false;
        }
    }
}
