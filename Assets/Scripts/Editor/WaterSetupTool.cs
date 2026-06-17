/// <summary>
/// One-click Stage 7.1 setup (GUID-safe, programmatic — supersedes the Stage 7 water tool). Builds the
/// "drown-instead-of-wall" water revision: upgrades the existing "water" block into the DeepWater tier
/// (dark tile, slow amphibious crawl), ensures the ShallowWater tier (light tile, wading slowdown) and
/// registers it; creates a water-dominant **Lakelands** biome (deep-cored bodies + shallow margins +
/// land islands) and registers it in the map config; tunes every biome's water (deep/shallow blocks +
/// waterAmount so land biomes are passable puddles); sets the distance-to-shore depth threshold
/// (MapGenerationConfig.shallowMarginCells); and adds the DrowningHazard to the player + enemy prefabs.
/// Idempotent. Menu: Tools > Tank Sandbox > World > Setup Stage 7.1 (Water Fix).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using TankSandbox.Entities;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class WaterSetupTool
    {
        private const string BlocksDir = "Assets/ScriptableObjects/Blocks";
        private const string BiomesDir = "Assets/ScriptableObjects/Biomes";
        private const string LevelsDir = "Assets/ScriptableObjects/Levels";
        private const string TilesDir  = "Assets/Art/Tiles";

        private const string RegistryPath  = BlocksDir + "/BlockRegistry.asset";
        private const string ShallowPath   = BlocksDir + "/ShallowWater.asset";
        private const string LakelandsPath = BiomesDir + "/Lakelands.asset";
        private const string ConfigPath    = LevelsDir + "/DefaultMap.asset";

        private const string PlayerPrefabPath = "Assets/Prefabs/PlayerTank.prefab";
        private const string EnemyPrefabPath  = "Assets/Prefabs/EnemyTank.prefab";

        [MenuItem("Tools/Tank Sandbox/World/Setup Stage 7.1 (Water Fix)")]
        public static void SetupStage71()
        {
            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>(RegistryPath);
            if (registry == null) { Debug.LogError("[WaterSetup] BlockRegistry not found — run Stage 2 World setup first."); return; }
            registry.Initialize();

            var deep = registry.GetBlock("water") as TerrainBlockDefinition;
            if (deep == null) { Debug.LogError("[WaterSetup] 'water' terrain block not found — run Stage 2 World setup first."); return; }

            var deepTile    = CreateColorTile("Tile_WaterDeep",    new Color(0.10f, 0.20f, 0.42f));
            var shallowTile = CreateColorTile("Tile_WaterShallow", new Color(0.45f, 0.70f, 0.92f));

            // 1) Deep tier (upgrade existing water in place — keeps every biome reference + seed extent).
            if (deep.effect == null) deep.effect = new TerrainEffectData();
            deep.effect.isImpassableToGround = true; // still "not passable" for AI/generation (route around)
            deep.effect.speedMultiplier = 0.35f;     // slow amphibious crawl (only the APC ever feels it)
            deep.effect.tractionMultiplier = 0.5f;
            deep.displayName = "Deep Water";
            deep.tile = deepTile;
            deep.surfaceTier = SurfaceTier.DeepWater;
            deep.isPassable = false;
            EditorUtility.SetDirty(deep);

            // 2) Shallow tier (passable, wading slowdown).
            var shallow = LoadOrCreate<TerrainBlockDefinition>(ShallowPath);
            shallow.blockId = "water_shallow";
            shallow.displayName = "Shallow Water";
            shallow.category = BlockCategory.Terrain;
            shallow.tile = shallowTile;
            shallow.effect = new TerrainEffectData { isImpassableToGround = false, speedMultiplier = 0.5f, tractionMultiplier = 0.6f };
            shallow.surfaceTier = SurfaceTier.ShallowWater;
            shallow.isPassable = true;
            EditorUtility.SetDirty(shallow);

            if (!registry.blocks.Contains(shallow)) registry.blocks.Add(shallow);
            EditorUtility.SetDirty(registry);

            // 3) Water-dominant Lakelands biome (deep-cored bodies + shallow margins + land islands).
            var grass = registry.GetBlock("grass");
            var mud   = registry.GetBlock("mud");
            var brick = registry.GetBlock("brick_wall");
            var wall  = registry.GetBlock("indestructible_wall");

            var lakelands = LoadOrCreate<BiomeDefinition>(LakelandsPath);
            lakelands.biomeId = "lakelands";
            lakelands.displayName = "Lakelands";
            lakelands.groundBands = new List<BiomeTerrainBand>
            {
                new BiomeTerrainBand { terrain = grass, weight = 1.0f },
                new BiomeTerrainBand { terrain = mud,   weight = 0.5f },
            };
            lakelands.waterAmount = 0.5f;          // water-dominant
            lakelands.waterBlock = deep;
            lakelands.shallowWaterBlock = shallow;
            lakelands.obstaclePalette = new List<BlockDefinition> { brick, wall };
            lakelands.obstacleDensity = 0.12f;     // sparse obstacles — water is the feature
            lakelands.caIterationsOverride = 6;    // larger, smoother connected masses
            lakelands.caObstacleFillOverride = 0f;
            lakelands.shallowMarginOverride = 0;   // use the config default margin
            EditorUtility.SetDirty(lakelands);

            // 4) Tune every biome: deep/shallow blocks + waterAmount (land biomes stay puddle-y).
            WireBiome(BiomesDir + "/Wetlands.asset", deep, shallow, 0.15f);
            WireBiome(BiomesDir + "/Desert.asset",   deep, shallow, 0.05f);
            WireBiome(BiomesDir + "/Badlands.asset", deep, shallow, 0.10f);

            // 5) Config: depth threshold + register Lakelands as a candidate biome.
            var config = AssetDatabase.LoadAssetAtPath<MapGenerationConfig>(ConfigPath);
            if (config != null)
            {
                config.shallowMarginCells = 2;
                if (config.biomes == null) config.biomes = new List<BiomeDefinition>();
                if (!config.biomes.Contains(lakelands)) config.biomes.Add(lakelands);
                EditorUtility.SetDirty(config);
            }
            else Debug.LogWarning("[WaterSetup] DefaultMap config not found — shallowMarginCells/Lakelands not registered.");

            // 6) Drown hazard on the vehicle prefabs.
            AddDrowningHazard(PlayerPrefabPath);
            AddDrowningHazard(EnemyPrefabPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            registry.Initialize();

            Debug.Log("[WaterSetup] Stage 7.1 complete. Depth is now distance-to-shore (config.shallowMarginCells=2); " +
                      "Lakelands registered (force it via config.forcedBiome to test big water). Land biomes make passable " +
                      "shallow puddles; deep water drowns non-amphibious vehicles after a grace window (APC is safe).");
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static void WireBiome(string path, BlockDefinition deep, BlockDefinition shallow, float waterAmount)
        {
            var biome = AssetDatabase.LoadAssetAtPath<BiomeDefinition>(path);
            if (biome == null) { Debug.LogWarning($"[WaterSetup] Biome not found at {path}."); return; }
            biome.waterBlock = deep;
            biome.shallowWaterBlock = shallow;
            biome.waterAmount = waterAmount;
            EditorUtility.SetDirty(biome);
        }

        private static void AddDrowningHazard(string prefabPath)
        {
            if (!File.Exists(prefabPath)) { Debug.LogWarning($"[WaterSetup] Prefab not found at {prefabPath} — run the relevant stage setup first."); return; }
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (root.GetComponent<DrowningHazard>() == null) root.AddComponent<DrowningHazard>();
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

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
