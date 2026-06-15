/// <summary>
/// Authored catalogue of every BlockDefinition in the game. Builds a blockId -&gt; definition
/// dictionary on first access so WorldManager and MapGenerator can resolve blocks by their
/// string id (which is what gets serialised into save data and map files).
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.World
{
    [CreateAssetMenu(fileName = "BlockRegistry", menuName = "Tank Sandbox/World/Block Registry", order = 10)]
    public class BlockRegistry : ScriptableObject
    {
        [Tooltip("All block definitions known to the game. Order is not significant.")]
        public List<BlockDefinition> blocks = new List<BlockDefinition>();

        private Dictionary<string, BlockDefinition> _lookup;

        /// <summary>(Re)builds the id-&gt;block dictionary. Called lazily; call manually after edits.</summary>
        public void Initialize()
        {
            _lookup = new Dictionary<string, BlockDefinition>();
            foreach (var block in blocks)
            {
                if (block == null) continue;
                if (string.IsNullOrEmpty(block.blockId))
                {
                    Debug.LogWarning($"[BlockRegistry] Block '{block.name}' has an empty blockId and was skipped.");
                    continue;
                }
                if (!_lookup.TryAdd(block.blockId, block))
                    Debug.LogWarning($"[BlockRegistry] Duplicate blockId '{block.blockId}' — keeping the first.");
            }
        }

        /// <summary>Returns the block with the given id, or null if not registered.</summary>
        public BlockDefinition GetBlock(string blockId)
        {
            if (string.IsNullOrEmpty(blockId)) return null;
            if (_lookup == null) Initialize();
            return _lookup.TryGetValue(blockId, out var block) ? block : null;
        }

        /// <summary>Returns every registered block of the given category.</summary>
        public List<BlockDefinition> GetAllByCategory(BlockCategory category)
        {
            if (_lookup == null) Initialize();
            var result = new List<BlockDefinition>();
            foreach (var block in blocks)
                if (block != null && block.category == category)
                    result.Add(block);
            return result;
        }
    }
}
