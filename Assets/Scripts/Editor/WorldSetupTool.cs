/// <summary>
/// One-click Stage 2 setup. Because asset/scene GUIDs are assigned by Unity on import, the world's
/// example assets and the Gameplay scene are built programmatically here rather than hand-authored.
/// Creates: placeholder colored tiles, the six example block definitions, a populated BlockRegistry,
/// a default MapGenerationConfig with zones, and a Gameplay scene (Grid + Terrain/Obstacle Tilemaps +
/// WorldSystems) with every reference wired. Idempotent — safe to re-run.
/// Menu: Tools > Tank Sandbox > World > Setup Stage 2 (Assets + Scene).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class WorldSetupTool
    {
        private const string BlocksDir = "Assets/ScriptableObjects/Blocks";
        private const string LevelsDir = "Assets/ScriptableObjects/Levels";
        private const string TilesDir  = "Assets/Art/Tiles";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Tank Sandbox/World/Setup Stage 2 (Assets + Scene)")]
        public static void SetupStage2()
        {
            EnsureFolders();

            // 1) Placeholder tiles (so the generated map is visibly colored). TODO: replace with art.
            var tIndestructible = CreateColorTile("Tile_Indestructible", new Color(0.30f, 0.30f, 0.34f));
            var tBrick          = CreateColorTile("Tile_Brick",          new Color(0.65f, 0.28f, 0.20f));
            var tGrass          = CreateColorTile("Tile_Grass",          new Color(0.35f, 0.62f, 0.30f));
            var tMud            = CreateColorTile("Tile_Mud",            new Color(0.45f, 0.34f, 0.22f));
            var tSand           = CreateColorTile("Tile_Sand",           new Color(0.83f, 0.74f, 0.50f));
            var tWater          = CreateColorTile("Tile_Water",          new Color(0.20f, 0.45f, 0.78f));

            // 2) Terrain blocks first (breakable references one as its replacement).
            var grass = CreateTerrain("Grass", "grass", "Grass", tGrass, new TerrainEffectData());
            var mud   = CreateTerrain("Mud", "mud", "Mud", tMud,
                new TerrainEffectData { speedMultiplier = 0.6f, accelerationMultiplier = 0.7f });
            var sand  = CreateTerrain("Sand", "sand", "Sand", tSand,
                new TerrainEffectData { speedMultiplier = 0.8f, tractionMultiplier = 0.7f });
            var water = CreateTerrain("Water", "water", "Water", tWater,
                new TerrainEffectData { isImpassableToGround = true, speedMultiplier = 0f });

            // 3) Solid + breakable obstacles.
            var indestructible = CreateBlock<BlockDefinition>("Indestructible_Wall", "indestructible_wall",
                "Indestructible Wall", BlockCategory.Solid, tIndestructible, isPassable: false);

            var brick = LoadOrCreate<BreakableBlockDefinition>($"{BlocksDir}/Brick_Wall.asset");
            brick.blockId = "brick_wall";
            brick.displayName = "Brick Wall";
            brick.category = BlockCategory.Breakable;
            brick.isPassable = false;
            brick.tile = tBrick;
            brick.maxHealth = 100f;
            brick.replacementOnDestroy = grass; // crumbles to ground
            brick.destroyVFXPrefab = null;      // TODO: assign a VFX prefab
            EditorUtility.SetDirty(brick);

            // 4) Registry.
            var registry = LoadOrCreate<BlockRegistry>($"{BlocksDir}/BlockRegistry.asset");
            registry.blocks = new List<BlockDefinition>
            { indestructible, brick, grass, mud, sand, water };
            EditorUtility.SetDirty(registry);

            // 5) Map config with three zones.
            var config = LoadOrCreate<MapGenerationConfig>($"{LevelsDir}/DefaultMap.asset");
            config.width = 96;
            config.height = 96;
            config.seed = 12345;
            config.terrainNoiseScale = 0.08f;
            config.terrainBandThresholds = new List<float>(); // even split across each palette
            config.borderBlock = indestructible;
            config.zones = new List<ZoneDefinition>
            {
                new ZoneDefinition
                {
                    zoneName = "Field", zoneType = ZoneType.OpenField,
                    bounds = new RectInt(1, 1, 94, 50),
                    terrainPalette = new List<BlockDefinition> { grass, sand, mud },
                    obstaclePalette = new List<BlockDefinition> { brick, indestructible },
                    obstacleDensity = 0.08f
                },
                new ZoneDefinition
                {
                    zoneName = "Canyon", zoneType = ZoneType.Canyon,
                    bounds = new RectInt(1, 51, 45, 44),
                    terrainPalette = new List<BlockDefinition> { sand, mud, water },
                    obstaclePalette = new List<BlockDefinition> { indestructible, brick },
                    obstacleDensity = 0.18f
                },
                new ZoneDefinition
                {
                    zoneName = "Enemy Base", zoneType = ZoneType.EnemyBase,
                    bounds = new RectInt(50, 55, 45, 40),
                    terrainPalette = new List<BlockDefinition> { grass, sand },
                    obstaclePalette = new List<BlockDefinition> { brick, indestructible },
                    obstacleDensity = 0.12f
                }
            };
            EditorUtility.SetDirty(config);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 6) Build + wire the Gameplay scene.
            BuildGameplayScene(registry, config);

            Debug.Log("[WorldSetupTool] Stage 2 setup complete. Open Gameplay scene, select WorldSystems, " +
                      "and use the MapGenerator's 'Generate Map' context menu.");
        }

        // ── Scene construction ────────────────────────────────────────────────

        private static void BuildGameplayScene(BlockRegistry registry, MapGenerationConfig config)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera centred on the map.
            var camGO = new GameObject("Main Camera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = config.height * 0.55f;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camGO.transform.position = new Vector3(config.width * 0.5f, config.height * 0.5f, -10f);

            // Grid + two Tilemap layers.
            var gridGO = new GameObject("Grid");
            var grid = gridGO.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            var terrainGO = new GameObject("Terrain");
            terrainGO.transform.SetParent(gridGO.transform);
            var terrainMap = terrainGO.AddComponent<Tilemap>();
            var terrainRenderer = terrainGO.AddComponent<TilemapRenderer>();
            terrainRenderer.sortingOrder = 0;

            var obstacleGO = new GameObject("Obstacles");
            obstacleGO.transform.SetParent(gridGO.transform);
            var obstacleMap = obstacleGO.AddComponent<Tilemap>();
            var obstacleRenderer = obstacleGO.AddComponent<TilemapRenderer>();
            obstacleRenderer.sortingOrder = 1;

            // WorldSystems with all four managers + debug overlay.
            var systems = new GameObject("WorldSystems");
            var worldManager = systems.AddComponent<WorldManager>();
            systems.AddComponent<ChunkManager>();
            var mapGenerator = systems.AddComponent<MapGenerator>();
            systems.AddComponent<ObjectiveSpawner>();
            var debugOverlay = systems.AddComponent<WorldDebugOverlay>();

            // Wire serialized references so they persist in the scene file.
            Wire(worldManager, new Dictionary<string, Object>
            {
                { "_terrainTilemap", terrainMap },
                { "_obstacleTilemap", obstacleMap },
                { "_grid", grid },
                { "_blockRegistry", registry },
            });
            Wire(mapGenerator, new Dictionary<string, Object>
            {
                { "_config", config },
                { "_worldManager", worldManager },
            });
            Wire(debugOverlay, new Dictionary<string, Object>
            {
                { "_camera", cam },
            });

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[WorldSetupTool] Saved scene to {ScenePath}.");
        }

        private static void Wire(Object target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var prop = so.FindProperty(kv.Key);
                if (prop != null) prop.objectReferenceValue = kv.Value;
                else Debug.LogWarning($"[WorldSetupTool] Field '{kv.Key}' not found on {target.GetType().Name}.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── Asset helpers ─────────────────────────────────────────────────────

        private static BlockDefinition CreateTerrain(string fileName, string id, string display,
            TileBase tile, TerrainEffectData effect)
        {
            var block = LoadOrCreate<TerrainBlockDefinition>($"{BlocksDir}/{fileName}.asset");
            block.blockId = id;
            block.displayName = display;
            block.category = BlockCategory.Terrain;
            block.tile = tile;
            block.effect = effect;
            block.isPassable = !effect.isImpassableToGround;
            EditorUtility.SetDirty(block);
            return block;
        }

        private static T CreateBlock<T>(string fileName, string id, string display,
            BlockCategory category, TileBase tile, bool isPassable) where T : BlockDefinition
        {
            var block = LoadOrCreate<T>($"{BlocksDir}/{fileName}.asset");
            block.blockId = id;
            block.displayName = display;
            block.category = category;
            block.tile = tile;
            block.isPassable = isPassable;
            EditorUtility.SetDirty(block);
            return block;
        }

        private static TileBase CreateColorTile(string name, Color color)
        {
            string path = $"{TilesDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (existing != null) return existing;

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
            // Embed texture + sprite as sub-assets so the tile is self-contained.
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

        private static void EnsureFolders()
        {
            CreateFolderChain("Assets", "ScriptableObjects", "Blocks");
            CreateFolderChain("Assets", "ScriptableObjects", "Levels");
            CreateFolderChain("Assets", "Art", "Tiles");
            CreateFolderChain("Assets", "Scenes");
        }

        private static void CreateFolderChain(params string[] parts)
        {
            string path = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{path}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(path, parts[i]);
                path = next;
            }
        }
    }
}
#endif
