/// <summary>
/// One-click Stage 7 setup (GUID-safe, programmatic — same pattern as the Stage 2-6 tools). Splits water
/// into two flat-rendered tiers wired into the Stage 6 capability seam: it upgrades the existing "water"
/// block in place into the DeepWater tier (dark-blue tile, impassable to ground — back-compatible, so
/// existing seeds keep their water extent), creates a new ShallowWater TerrainBlockDefinition (light-blue
/// tile, passable + slowed), registers it in the BlockRegistry, and sets every water-bearing
/// BiomeDefinition's shallowWaterBlock (keeping waterBlock as the deep block). Idempotent.
/// Menu: Tools > Tank Sandbox > World > Setup Stage 7 (Water Tiers).
/// </summary>
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class WaterSetupTool
    {
        private const string BlocksDir = "Assets/ScriptableObjects/Blocks";
        private const string TilesDir  = "Assets/Art/Tiles";
        private const string RegistryPath = BlocksDir + "/BlockRegistry.asset";
        private const string ShallowPath  = BlocksDir + "/ShallowWater.asset";

        [MenuItem("Tools/Tank Sandbox/World/Setup Stage 7 (Water Tiers)")]
        public static void SetupStage7()
        {
            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>(RegistryPath);
            if (registry == null) { Debug.LogError("[WaterSetup] BlockRegistry not found — run Stage 2 World setup first."); return; }
            registry.Initialize();

            var deep = registry.GetBlock("water") as TerrainBlockDefinition;
            if (deep == null) { Debug.LogError("[WaterSetup] 'water' terrain block not found — run Stage 2 World setup first."); return; }

            // Tiles: clear dark vs light blue so the tiers read at a glance (classification is by
            // SurfaceTier, never by colour — this is purely cosmetic).
            var deepTile    = CreateColorTile("Tile_WaterDeep",    new Color(0.10f, 0.20f, 0.42f));
            var shallowTile = CreateColorTile("Tile_WaterShallow", new Color(0.45f, 0.70f, 0.92f));

            // 1) Upgrade the existing water block into the DeepWater tier (in place — keeps every biome's
            //    waterBlock reference and every existing seed's water extent identical).
            if (deep.effect == null) deep.effect = new TerrainEffectData();
            deep.effect.isImpassableToGround = true;
            // Slow amphibious crawl (NOT 0): only amphibious vehicles ever experience this — ground
            // vehicles are blocked from entering — so a non-zero speed lets the APC actually cross, and
            // also lets the safety valve drive a mis-placed ground vehicle back out instead of stalling.
            deep.effect.speedMultiplier = 0.35f;
            deep.effect.tractionMultiplier = 0.5f;
            deep.displayName = "Deep Water";
            deep.tile = deepTile;
            deep.surfaceTier = SurfaceTier.DeepWater;
            deep.isPassable = false;
            EditorUtility.SetDirty(deep);

            // 2) New ShallowWater tier — passable, "wading" slowdown.
            var shallow = LoadOrCreate<TerrainBlockDefinition>(ShallowPath);
            shallow.blockId = "water_shallow";
            shallow.displayName = "Shallow Water";
            shallow.category = BlockCategory.Terrain;
            shallow.tile = shallowTile;
            shallow.effect = new TerrainEffectData
            {
                isImpassableToGround = false,
                speedMultiplier = 0.5f,
                tractionMultiplier = 0.6f,
            };
            shallow.surfaceTier = SurfaceTier.ShallowWater;
            shallow.isPassable = true;
            EditorUtility.SetDirty(shallow);

            // 3) Register the shallow block (deep is already registered as "water").
            if (!registry.blocks.Contains(shallow)) registry.blocks.Add(shallow);
            EditorUtility.SetDirty(registry);

            // 4) Point every water-bearing biome at the shallow ring block; keep waterBlock as deep.
            int wired = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:BiomeDefinition"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var biome = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(path);
                if (biome == null || biome.waterBlock == null) continue; // leave deliberately dry biomes alone
                biome.waterBlock = deep;
                biome.shallowWaterBlock = shallow;
                EditorUtility.SetDirty(biome);
                wired++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            registry.Initialize();

            Debug.Log($"[WaterSetup] Stage 7 complete. DeepWater (dark) + ShallowWater (light) registered; " +
                      $"{wired} biome(s) wired. Regenerate a map: deep water shows dark with a light shallow ring. " +
                      "Tank/Wheeled ATGM wade shallow + are blocked by deep; the APC crosses both.");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static TileBase CreateColorTile(string name, Color color)
        {
            string path = $"{TilesDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (existing != null) return existing; // idempotent — colour is fixed

            const int size = 16;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
            tex.SetPixels(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.color = Color.white;

            AssetDatabase.CreateAsset(tile, path);
            tex.name = $"{name}_Tex";
            sprite.name = $"{name}_Sprite";
            AssetDatabase.AddObjectToAsset(tex, tile);
            AssetDatabase.AddObjectToAsset(sprite, tile);
            return tile;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }
    }
}
#endif
