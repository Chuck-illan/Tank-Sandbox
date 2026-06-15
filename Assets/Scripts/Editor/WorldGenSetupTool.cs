/// <summary>
/// Terrain-aware worldgen setup (GUID-safe, programmatic). Creates the 3 biome assets (Wetlands,
/// Desert, Badlands) + a DifficultyProfile referencing the existing blocks, migrates the existing
/// DefaultMap config to the new schema (biomes + difficulty, no zones), and patches the Gameplay scene
/// to wire EnemyTestSpawner -> MapGenerator — WITHOUT rebuilding the scene, so Stage 3/4 wiring survives.
/// Idempotent. Menu: Tools > Tank Sandbox > World > Setup Worldgen (Biomes + Config).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TankSandbox.World;
using TankSandbox.GameFlow;

namespace TankSandbox.Editor
{
    public static class WorldGenSetupTool
    {
        private const string BlocksDir = "Assets/ScriptableObjects/Blocks";
        private const string BiomesDir = "Assets/ScriptableObjects/Biomes";
        private const string LevelsDir = "Assets/ScriptableObjects/Levels";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Tank Sandbox/World/Setup Worldgen (Biomes + Config)")]
        public static void SetupWorldGen()
        {
            EnsureFolders();

            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>($"{BlocksDir}/BlockRegistry.asset");
            if (registry == null) { Debug.LogError("[WorldGen] BlockRegistry not found — run Stage 2 World setup first."); return; }
            registry.Initialize();

            var grass = registry.GetBlock("grass");
            var mud   = registry.GetBlock("mud");
            var sand  = registry.GetBlock("sand");
            var water = registry.GetBlock("water");
            var brick = registry.GetBlock("brick_wall");
            var wall  = registry.GetBlock("indestructible_wall");

            var biomes = CreateBiomes(grass, mud, sand, water, brick, wall);
            var profile = CreateDifficultyProfile();

            var config = AssetDatabase.LoadAssetAtPath<MapGenerationConfig>($"{LevelsDir}/DefaultMap.asset");
            if (config == null) { Debug.LogError("[WorldGen] DefaultMap config not found — run Stage 2 World setup first."); return; }
            ConfigureForWorldGen(config, biomes, profile, wall);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PatchScene();

            Debug.Log("[WorldGen] Setup complete. Open Gameplay, select WorldSystems, and use MapGenerator's " +
                      "'Generate Map' / 'Reroll Seed & Generate' context menu. Toggle the gizmo heatmap layer to inspect.");
        }

        // ── Public helpers (also called by the Stage 2 WorldSetupTool) ────────

        public static List<BiomeDefinition> CreateBiomes(BlockDefinition grass, BlockDefinition mud,
            BlockDefinition sand, BlockDefinition water, BlockDefinition brick, BlockDefinition wall)
        {
            EnsureFolders();

            var wetlands = MakeBiome("Wetlands", "wetlands", "Wetlands",
                new List<BiomeTerrainBand>
                {
                    new BiomeTerrainBand { terrain = grass, weight = 1.0f },
                    new BiomeTerrainBand { terrain = mud,   weight = 0.9f },
                },
                waterAmount: 0.35f, waterBlock: water,
                obstacles: new List<BlockDefinition> { brick, wall }, obstacleDensity: 0.30f,
                caIterationsOverride: 0, caFillOverride: 0f);

            var desert = MakeBiome("Desert", "desert", "Desert",
                new List<BiomeTerrainBand>
                {
                    new BiomeTerrainBand { terrain = sand,  weight = 1.0f },
                    new BiomeTerrainBand { terrain = grass, weight = 0.12f },
                },
                waterAmount: 0.04f, waterBlock: water,
                obstacles: new List<BlockDefinition> { wall, brick }, obstacleDensity: 0.16f,
                caIterationsOverride: 0, caFillOverride: 0f);

            var badlands = MakeBiome("Badlands", "badlands", "Badlands",
                new List<BiomeTerrainBand>
                {
                    new BiomeTerrainBand { terrain = sand, weight = 1.0f },
                    new BiomeTerrainBand { terrain = mud,  weight = 0.35f },
                },
                waterAmount: 0.12f, waterBlock: water,
                obstacles: new List<BlockDefinition> { brick, brick, wall }, obstacleDensity: 0.6f,
                caIterationsOverride: 0, caFillOverride: 0.55f); // chunky, dense breakable rock

            return new List<BiomeDefinition> { wetlands, desert, badlands };
        }

        public static DifficultyProfile CreateDifficultyProfile()
        {
            EnsureFolders();
            // Defaults on the SO already encode the difficulty curve; just ensure the asset exists.
            return LoadOrCreate<DifficultyProfile>($"{LevelsDir}/DefaultDifficulty.asset");
        }

        public static void ConfigureForWorldGen(MapGenerationConfig config, List<BiomeDefinition> biomes,
            DifficultyProfile profile, BlockDefinition border)
        {
            config.width = 96;
            config.height = 96;
            if (config.seed == 0) config.seed = 12345;
            config.biomes = biomes;
            config.forcedBiome = null;
            config.difficulty = 0.5f;
            config.difficultyProfile = profile;
            config.borderBlock = border;
            EditorUtility.SetDirty(config);
        }

        // ── Scene patch (no rebuild) ──────────────────────────────────────────

        private static void PatchScene()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogWarning($"[WorldGen] {ScenePath} not found — skipping scene patch.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath);
            var spawner = Object.FindFirstObjectByType<EnemyTestSpawner>();
            var generator = Object.FindFirstObjectByType<MapGenerator>();

            if (spawner != null && generator != null)
            {
                var so = new SerializedObject(spawner);
                var prop = so.FindProperty("_mapGenerator");
                if (prop != null) prop.objectReferenceValue = generator;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[WorldGen] Wired EnemyTestSpawner -> MapGenerator in the Gameplay scene.");
            }
            else
            {
                Debug.LogWarning("[WorldGen] EnemyTestSpawner or MapGenerator not found in scene — " +
                                 "wire EnemyTestSpawner._mapGenerator manually.");
            }
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private static BiomeDefinition MakeBiome(string fileName, string id, string display,
            List<BiomeTerrainBand> ground, float waterAmount, BlockDefinition waterBlock,
            List<BlockDefinition> obstacles, float obstacleDensity, int caIterationsOverride, float caFillOverride)
        {
            var biome = LoadOrCreate<BiomeDefinition>($"{BiomesDir}/{fileName}.asset");
            biome.biomeId = id;
            biome.displayName = display;
            biome.groundBands = ground;
            biome.waterAmount = waterAmount;
            biome.waterBlock = waterBlock;
            biome.obstaclePalette = obstacles;
            biome.obstacleDensity = obstacleDensity;
            biome.caIterationsOverride = caIterationsOverride;
            biome.caObstacleFillOverride = caFillOverride;
            EditorUtility.SetDirty(biome);
            return biome;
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

        private static void EnsureFolders()
        {
            CreateFolderChain("Assets", "ScriptableObjects", "Biomes");
            CreateFolderChain("Assets", "ScriptableObjects", "Levels");
        }

        private static void CreateFolderChain(params string[] parts)
        {
            string path = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{path}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(path, parts[i]);
                path = next;
            }
        }
    }
}
#endif
