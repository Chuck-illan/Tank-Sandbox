/// <summary>
/// One-click Stage 3 setup. Builds (GUID-safe, programmatically) everything that can't be reliably
/// hand-authored: the PlayerTank_Default TankStats asset, placeholder hull/turret sprites, the wired
/// PlayerTank prefab (root + Hull + Turret + FireMount), and the Gameplay-scene wiring (CameraRig on
/// the Main Camera, a GameplaySystems object with PlayerSpawner pointing at the prefab). Idempotent.
/// Menu: Tools > Tank Sandbox > Player > Setup Stage 3 (Stats + Prefab + Scene).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using TankSandbox.Entities;
using TankSandbox.GameFlow;
using TankSandbox.Movement;

namespace TankSandbox.Editor
{
    public static class PlayerSetupTool
    {
        private const string StatsPath  = "Assets/ScriptableObjects/PlayerTank_Default.asset";
        private const string SpritesDir = "Assets/Art/Sprites";
        private const string PrefabPath = "Assets/Prefabs/PlayerTank.prefab";
        private const string InputPath  = "Assets/Settings/TankControls.inputactions";
        private const string ScenePath  = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Tank Sandbox/Player/Setup Stage 3 (Stats + Prefab + Scene)")]
        public static void SetupStage3()
        {
            EnsureFolders();

            // 1) Stats asset.
            var stats = LoadOrCreate<TankStats>(StatsPath);
            stats.maxHealth = 100f;
            stats.maxMoveSpeed = 6f;
            stats.acceleration = 18f;
            stats.reverseSpeedMultiplier = 0.5f;
            stats.hullTurnRate = 140f;
            stats.turretTurnRate = 320f;
            stats.baseTraction = 8f;
            EditorUtility.SetDirty(stats);

            // 2) Placeholder sprites (orientation-readable). TODO: replace with real art.
            Sprite hullSprite = MakeHullSprite();
            Sprite turretSprite = MakeTurretSprite();

            // 3) Input asset.
            var inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputPath);
            if (inputAsset == null)
                Debug.LogWarning($"[PlayerSetupTool] TankControls input asset not found at {InputPath}.");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4) Prefab.
            GameObject prefab = BuildPlayerPrefab(stats, hullSprite, turretSprite, inputAsset);

            // 5) Scene wiring.
            WireGameplayScene(prefab);

            Debug.Log("[PlayerSetupTool] Stage 3 setup complete. Open Gameplay scene and press Play: " +
                      "the map regenerates, the tank spawns at the spawn point, and WASD drives it.");
        }

        // ── Prefab construction ───────────────────────────────────────────────

        private static GameObject BuildPlayerPrefab(TankStats stats, Sprite hullSprite,
            Sprite turretSprite, InputActionAsset inputAsset)
        {
            var root = new GameObject("PlayerTank");

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.freezeRotation = true;
            rb.linearDamping = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.3f, 1.3f);

            var input   = root.AddComponent<TankInputReader>();
            var terrain = root.AddComponent<TerrainEffector>();
            var health  = root.AddComponent<HealthSystem>();
            var hull    = root.AddComponent<TankHullController>();
            var turret  = root.AddComponent<TurretController>();
            var player  = root.AddComponent<PlayerTank>();

            // Hull child (sprite, sorting below turret).
            var hullGO = new GameObject("Hull");
            hullGO.transform.SetParent(root.transform);
            hullGO.transform.localPosition = Vector3.zero;
            var hullSR = hullGO.AddComponent<SpriteRenderer>();
            hullSR.sprite = hullSprite;
            hullSR.sortingOrder = 10;

            // Turret child (independent rotation), sprite above hull.
            var turretGO = new GameObject("Turret");
            turretGO.transform.SetParent(root.transform);
            turretGO.transform.localPosition = Vector3.zero;
            var turretSR = turretGO.AddComponent<SpriteRenderer>();
            turretSR.sprite = turretSprite;
            turretSR.sortingOrder = 20;

            // FireMount at the barrel tip — the Stage 4 weapon seam.
            var fireMount = new GameObject("FireMount");
            fireMount.transform.SetParent(turretGO.transform);
            fireMount.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            // Wire serialized references so they persist in the prefab.
            Wire(input,   new Dictionary<string, Object> { { "_actions", inputAsset } });
            Wire(terrain, new Dictionary<string, Object> { { "_rb", rb } });
            Wire(hull,    new Dictionary<string, Object>
            {
                { "_stats", stats }, { "_input", input }, { "_terrain", terrain }, { "_rb", rb },
            });
            Wire(turret,  new Dictionary<string, Object>
            {
                { "_turret", turretGO.transform }, { "_fireMount", fireMount.transform },
                { "_input", input }, { "_stats", stats },
            });
            Wire(player,  new Dictionary<string, Object>
            {
                { "_stats", stats }, { "_input", input }, { "_hull", hull },
                { "_turret", turret }, { "_terrain", terrain }, { "_health", health },
            });

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[PlayerSetupTool] Saved prefab to {PrefabPath}.");
            return prefab;
        }

        // ── Scene wiring ──────────────────────────────────────────────────────

        private static void WireGameplayScene(GameObject prefab)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogWarning($"[PlayerSetupTool] {ScenePath} not found — run the Stage 2 World setup first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath);

            // CameraRig on the Main Camera.
            var cam = Camera.main;
            if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                var rig = cam.GetComponent<CameraRig>();
                if (rig == null) rig = cam.gameObject.AddComponent<CameraRig>();
                Wire(rig, new Dictionary<string, Object> { { "_camera", cam } });
            }
            else
            {
                Debug.LogWarning("[PlayerSetupTool] No camera found in Gameplay scene.");
            }

            // GameplaySystems > PlayerSpawner.
            var systems = GameObject.Find("GameplaySystems") ?? new GameObject("GameplaySystems");
            var spawner = systems.GetComponent<PlayerSpawner>();
            if (spawner == null) spawner = systems.AddComponent<PlayerSpawner>();
            Wire(spawner, new Dictionary<string, Object> { { "_playerPrefab", prefab } });

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[PlayerSetupTool] Wired CameraRig + PlayerSpawner into Gameplay scene.");
        }

        // ── Sprite generation ─────────────────────────────────────────────────

        private static Sprite MakeHullSprite()
        {
            const int s = 48;
            return MakeSprite("PlayerHull", s, s, new Vector2(0.5f, 0.5f), 32f, (x, y) =>
            {
                // Border.
                if (x < 2 || y < 2 || x >= s - 2 || y >= s - 2) return new Color(0.08f, 0.10f, 0.06f);
                // Front marker band (top = +Y = forward).
                if (y >= s - 12) return new Color(0.62f, 0.78f, 0.34f);
                // Body.
                return new Color(0.28f, 0.36f, 0.20f);
            });
        }

        private static Sprite MakeTurretSprite()
        {
            const int w = 16, h = 40;
            // Pivot near the base so the turret rotates about the hull centre.
            return MakeSprite("PlayerTurret", w, h, new Vector2(0.5f, 0.28f), 32f, (x, y) =>
            {
                // Turret body (lower block).
                if (y < 18)
                {
                    if (x < 2 || x >= w - 2) return Color.clear;
                    return new Color(0.34f, 0.34f, 0.40f);
                }
                // Barrel (narrow centre strip).
                if (x >= 6 && x < 10) return new Color(0.55f, 0.55f, 0.62f);
                return Color.clear;
            });
        }

        private static Sprite MakeSprite(string name, int w, int h, Vector2 pivot, float ppu,
            System.Func<int, int, Color> painter)
        {
            string path = $"{SpritesDir}/{name}.png";

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, painter(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);

            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ── Shared helpers ────────────────────────────────────────────────────

        private static void Wire(Object target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var prop = so.FindProperty(kv.Key);
                if (prop != null) prop.objectReferenceValue = kv.Value;
                else Debug.LogWarning($"[PlayerSetupTool] Field '{kv.Key}' not found on {target.GetType().Name}.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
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
            CreateFolderChain("Assets", "ScriptableObjects");
            CreateFolderChain("Assets", "Art", "Sprites");
            CreateFolderChain("Assets", "Prefabs");
            CreateFolderChain("Assets", "Settings");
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
