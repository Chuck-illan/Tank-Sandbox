/// <summary>
/// A walkable terrain block (grass, mud, sand, water) carrying a TerrainEffectData that
/// modifies vehicle movement. WorldManager.GetTerrainAt returns this block's effect so the
/// Stage 3 movement system can apply it without knowing about the World layer's internals.
/// </summary>
using UnityEngine;

namespace TankSandbox.World
{
    [CreateAssetMenu(fileName = "TerrainBlock", menuName = "Tank Sandbox/World/Terrain Block Definition", order = 2)]
    public class TerrainBlockDefinition : BlockDefinition
    {
        [Header("Terrain")]
        public TerrainEffectData effect = new TerrainEffectData();

        private void OnValidate()
        {
            // Terrain blocks are walkable ground (unless the effect itself blocks ground units).
            category = BlockCategory.Terrain;
            isPassable = effect == null || !effect.isImpassableToGround;
        }
    }
}
