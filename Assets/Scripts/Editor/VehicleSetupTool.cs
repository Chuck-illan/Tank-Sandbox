/// <summary>
/// One-click Stage 6 setup (GUID-safe, programmatic — same pattern as the Stage 2-5 tools). Creates the
/// Wheeled ATGM + APC TankStats, the two placeholder WeaponDefinitions (reusing the existing Shell/Bullet
/// projectiles so the pool needs no changes), distinct orientation-readable placeholder sprites, the three
/// VehicleDefinition assets (Tank / Wheeled ATGM / APC) and the VehicleCatalog (saved in Resources for a
/// runtime fallback). Adds PlayerVehicleConfigurator to the player prefab, then patches the Gameplay scene:
/// wires the catalog into PlayerSpawner and builds the VehicleSelectPanel into the existing UI canvas.
/// Idempotent. Menu: Tools > Tank Sandbox > Vehicles > Setup Stage 6 (Vehicles + Selection).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Combat;
using TankSandbox.Entities;
using TankSandbox.GameFlow;
using TankSandbox.UI;

namespace TankSandbox.Editor
{
    public static class VehicleSetupTool
    {
        private const string SoDir       = "Assets/ScriptableObjects";
        private const string VehiclesDir = "Assets/ScriptableObjects/Vehicles";
        private const string WeaponsDir  = "Assets/ScriptableObjects/Weapons";
        private const string SpritesDir  = "Assets/Art/Sprites";
        private const string ResourcesDir = "Assets/Resources";

        private const string PlayerStatsPath = SoDir + "/PlayerTank_Default.asset";
        private const string CannonPath = WeaponsDir + "/Cannon_Standard.asset";
        private const string ShellPath  = WeaponsDir + "/Shell_Standard.asset";
        private const string BulletPath = WeaponsDir + "/Bullet_Light.asset";

        private const string WheeledStatsPath = VehiclesDir + "/Stats_WheeledATGM.asset";
        private const string ApcStatsPath      = VehiclesDir + "/Stats_APC.asset";
        private const string AtgmWeaponPath    = WeaponsDir + "/ATGM_Placeholder.asset";
        private const string AutoCannonPath    = WeaponsDir + "/AutoCannon_Placeholder.asset";

        private const string TankDefPath    = VehiclesDir + "/Vehicle_Tank.asset";
        private const string WheeledDefPath = VehiclesDir + "/Vehicle_WheeledATGM.asset";
        private const string ApcDefPath      = VehiclesDir + "/Vehicle_APC.asset";
        private const string CatalogPath     = ResourcesDir + "/VehicleCatalog.asset";

        private const string PlayerPrefabPath = "Assets/Prefabs/PlayerTank.prefab";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        private static Font _font;

        [MenuItem("Tools/Tank Sandbox/Vehicles/Setup Stage 6 (Vehicles + Selection)")]
        public static void SetupStage6()
        {
            EnsureFolders();

            // ── Existing assets the vehicles reuse ──
            var tankStats = AssetDatabase.LoadAssetAtPath<TankStats>(PlayerStatsPath);
            var cannon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(CannonPath);
            var shell  = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(ShellPath);
            var bullet = AssetDatabase.LoadAssetAtPath<ProjectileDefinition>(BulletPath);
            if (tankStats == null) Debug.LogWarning("[VehicleSetup] PlayerTank_Default stats missing — run Stage 3 setup first.");
            if (cannon == null || shell == null || bullet == null)
                Debug.LogWarning("[VehicleSetup] Cannon/Shell/Bullet assets missing — run Stage 4 setup first.");

            // ── New stats ──
            var wheeledStats = LoadOrCreate<TankStats>(WheeledStatsPath);
            wheeledStats.maxHealth = 70f; wheeledStats.maxMoveSpeed = 8.5f; wheeledStats.acceleration = 24f;
            wheeledStats.reverseSpeedMultiplier = 0.5f; wheeledStats.hullTurnRate = 175f;
            wheeledStats.turretTurnRate = 300f; wheeledStats.baseTraction = 9.5f;
            EditorUtility.SetDirty(wheeledStats);

            var apcStats = LoadOrCreate<TankStats>(ApcStatsPath);
            apcStats.maxHealth = 150f; apcStats.maxMoveSpeed = 4.5f; apcStats.acceleration = 12f;
            apcStats.reverseSpeedMultiplier = 0.45f; apcStats.hullTurnRate = 95f;
            apcStats.turretTurnRate = 220f; apcStats.baseTraction = 6.5f;
            EditorUtility.SetDirty(apcStats);

            // ── Placeholder weapons (reuse existing projectiles) ──
            var atgm = LoadOrCreate<WeaponDefinition>(AtgmWeaponPath);
            atgm.weaponId = "atgm_placeholder"; atgm.displayName = "ATGM (placeholder)";
            atgm.damage = 60f; atgm.fireRate = 0.7f; atgm.projectileSpeed = 13f; atgm.projectileLifetime = 3.5f;
            atgm.spread = 0f; atgm.projectilesPerShot = 1; atgm.recoilForce = 0f;
            atgm.projectile = shell; atgm.fireSfxName = "cannon_fire";
            EditorUtility.SetDirty(atgm);

            var autocannon = LoadOrCreate<WeaponDefinition>(AutoCannonPath);
            autocannon.weaponId = "autocannon_placeholder"; autocannon.displayName = "Auto-Cannon (placeholder)";
            autocannon.damage = 11f; autocannon.fireRate = 6f; autocannon.projectileSpeed = 20f; autocannon.projectileLifetime = 1.6f;
            autocannon.spread = 3f; autocannon.projectilesPerShot = 1; autocannon.recoilForce = 0f;
            autocannon.projectile = bullet; autocannon.fireSfxName = "mg_fire";
            EditorUtility.SetDirty(autocannon);

            // ── Placeholder sprites (distinct, orientation-readable) ──
            MakeHullSprite("VehicleTank_Hull",    new Color(0.28f, 0.36f, 0.20f), new Color(0.62f, 0.78f, 0.34f), false);
            MakeTurretSprite("VehicleTank_Turret", new Color(0.34f, 0.34f, 0.40f), new Color(0.55f, 0.55f, 0.62f), 6, 10);
            MakeHullSprite("VehicleWheeled_Hull",  new Color(0.18f, 0.30f, 0.46f), new Color(0.40f, 0.62f, 0.85f), true);
            MakeTurretSprite("VehicleWheeled_Turret", new Color(0.20f, 0.32f, 0.46f), new Color(0.55f, 0.72f, 0.92f), 7, 9); // thin ATGM rail
            MakeHullSprite("VehicleAPC_Hull",      new Color(0.45f, 0.42f, 0.26f), new Color(0.70f, 0.66f, 0.40f), false);
            MakeTurretSprite("VehicleAPC_Turret",  new Color(0.40f, 0.38f, 0.26f), new Color(0.62f, 0.58f, 0.38f), 5, 11); // stubby auto-cannon

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // ── Build the vehicle definitions + catalog from freshly reloaded handles ──
            var tank = BuildVehicleDef(TankDefPath, "tank", "Tank",
                Reload<TankStats>(PlayerStatsPath), Reload<WeaponDefinition>(CannonPath),
                Locomotion.Tracked, false, LoadSprite("VehicleTank_Hull"), LoadSprite("VehicleTank_Turret"));
            var wheeled = BuildVehicleDef(WheeledDefPath, "wheeled_atgm", "Wheeled ATGM",
                Reload<TankStats>(WheeledStatsPath), Reload<WeaponDefinition>(AtgmWeaponPath),
                Locomotion.Wheeled, false, LoadSprite("VehicleWheeled_Hull"), LoadSprite("VehicleWheeled_Turret"));
            var apc = BuildVehicleDef(ApcDefPath, "apc", "APC (Amphibious)",
                Reload<TankStats>(ApcStatsPath), Reload<WeaponDefinition>(AutoCannonPath),
                Locomotion.Tracked, true, LoadSprite("VehicleAPC_Hull"), LoadSprite("VehicleAPC_Turret"));

            var catalog = LoadOrCreate<VehicleCatalog>(CatalogPath);
            catalog.vehicles = new List<VehicleDefinition> { tank, wheeled, apc };
            EditorUtility.SetDirty(catalog);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // ── Prefab + scene ──
            UpdatePlayerPrefab();
            PatchScene();

            Debug.Log("[VehicleSetup] Stage 6 setup complete. Press Play → Start → the Briefing now shows a " +
                      "vehicle picker (Tank / Wheeled ATGM / APC). Pick one, press Begin: it spawns with that " +
                      "vehicle's stats, weapon, and sprites. No water yet (Stage 7), so capability flags are inert.");
        }

        // ── Definition builder ────────────────────────────────────────────────

        private static VehicleDefinition BuildVehicleDef(string path, string id, string display,
            TankStats stats, WeaponDefinition weapon, Locomotion loco, bool amphibious, Sprite hull, Sprite turret)
        {
            var def = LoadOrCreate<VehicleDefinition>(path);
            def.vehicleId = id;
            def.displayName = display;
            def.stats = stats;
            def.weapon = weapon;
            def.capabilities = new VehicleCapabilities
            {
                locomotion = loco,
                canTraverseShallowWater = true,
                canTraverseDeepWater = amphibious,
                terrainModifiers = new TerrainModifierTable(), // empty = identity until Stage 7
            };
            def.visuals = new VehicleVisualProfile
            {
                hullSprite = hull,
                turretSprite = turret,
                locomotionVisual = loco,
            };
            EditorUtility.SetDirty(def);
            return def;
        }

        // ── Player prefab ─────────────────────────────────────────────────────

        private static void UpdatePlayerPrefab()
        {
            if (!File.Exists(PlayerPrefabPath))
            {
                Debug.LogWarning($"[VehicleSetup] {PlayerPrefabPath} not found — run Stage 3 setup first.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var cfg = root.GetComponent<PlayerVehicleConfigurator>() ?? root.AddComponent<PlayerVehicleConfigurator>();

                var hullChild = root.transform.Find("Hull");
                var turretChild = root.transform.Find("Turret");
                var hullSR = hullChild != null ? hullChild.GetComponent<SpriteRenderer>() : null;
                var turretSR = turretChild != null ? turretChild.GetComponent<SpriteRenderer>() : null;
                Wire(cfg, new() { { "_hullRenderer", hullSR }, { "_turretRenderer", turretSR } });

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[VehicleSetup] Added PlayerVehicleConfigurator to PlayerTank prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ── Scene patch ───────────────────────────────────────────────────────

        private static void PatchScene()
        {
            if (!File.Exists(ScenePath)) { Debug.LogWarning($"[VehicleSetup] {ScenePath} not found."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Fresh handle post-Refresh so the scene serialises a real reference, not null.
            var catalog = AssetDatabase.LoadAssetAtPath<VehicleCatalog>(CatalogPath);

            var systems = GameObject.Find("GameplaySystems");
            var spawner = systems != null ? systems.GetComponent<PlayerSpawner>() : null;
            if (spawner != null) Wire(spawner, new() { { "_catalog", catalog } });
            else Debug.LogWarning("[VehicleSetup] PlayerSpawner not found (GameplaySystems) — run Stage 3 setup first.");

            BuildVehicleSelectUI(catalog);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[VehicleSetup] Patched Gameplay scene (PlayerSpawner catalog + VehicleSelectPanel).");
        }

        private static void BuildVehicleSelectUI(VehicleCatalog catalog)
        {
            var canvas = GameObject.Find("UICanvas");
            if (canvas == null) { Debug.LogWarning("[VehicleSetup] UICanvas not found — run Stage 5 setup first."); return; }

            var stripT = canvas.transform.Find("VehicleSelectStrip");
            GameObject strip;
            RectTransform listContainer;

            if (stripT != null)
            {
                strip = stripT.gameObject;
                var listT = stripT.Find("List");
                listContainer = listT as RectTransform;
            }
            else
            {
                strip = new GameObject("VehicleSelectStrip", typeof(Image));
                var srt = strip.GetComponent<RectTransform>();
                srt.SetParent(canvas.transform, false);
                srt.anchorMin = srt.anchorMax = new Vector2(0.22f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(560f, 780f);
                srt.anchoredPosition = Vector2.zero;
                strip.GetComponent<Image>().color = new Color(0.04f, 0.06f, 0.09f, 0.92f);

                Label(strip.transform, "Title", "SELECT VEHICLE", 34, new Vector2(0.5f, 0.93f));

                var listGO = new GameObject("List", typeof(RectTransform));
                listContainer = listGO.GetComponent<RectTransform>();
                listContainer.SetParent(strip.transform, false);
                listContainer.anchorMin = listContainer.anchorMax = new Vector2(0.5f, 1f);
                listContainer.pivot = new Vector2(0.5f, 1f);
                listContainer.sizeDelta = new Vector2(520f, 660f);
                listContainer.anchoredPosition = new Vector2(0f, -120f);
            }

            var panel = canvas.GetComponent<VehicleSelectPanel>() ?? canvas.AddComponent<VehicleSelectPanel>();
            Wire(panel, new() { { "_panel", strip }, { "_catalog", catalog }, { "_listContainer", listContainer } });
            strip.SetActive(false); // hidden until the Briefing phase shows it (matches Stage 5 panels)
        }

        private static Text Label(Transform parent, string name, string text, int size, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(520f, 70f);
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }

        // ── Sprites ───────────────────────────────────────────────────────────

        private static Sprite MakeHullSprite(string name, Color body, Color front, bool wheeled)
        {
            const int s = 48;
            Color border = new Color(body.r * 0.3f, body.g * 0.3f, body.b * 0.3f);
            Color tire = new Color(0.07f, 0.07f, 0.08f);
            return MakeSprite(name, s, s, new Vector2(0.5f, 0.5f), 32f, (x, y) =>
            {
                if (wheeled && (x < 5 || x >= s - 5) &&
                    ((y >= 7 && y <= 17) || (y >= 30 && y <= 40)))
                    return tire;                                   // four wheels reading on the sides
                if (x < 2 || y < 2 || x >= s - 2 || y >= s - 2) return border;
                if (y >= s - 12) return front;                     // front band (+Y forward)
                return body;
            });
        }

        private static Sprite MakeTurretSprite(string name, Color body, Color barrel, int barrelLeft, int barrelRight)
        {
            const int w = 16, h = 40;
            return MakeSprite(name, w, h, new Vector2(0.5f, 0.28f), 32f, (x, y) =>
            {
                if (y < 18) { if (x < 2 || x >= w - 2) return Color.clear; return body; }
                if (x >= barrelLeft && x < barrelRight) return barrel;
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

        private static Sprite LoadSprite(string name)
            => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/{name}.png");

        // ── Shared helpers ────────────────────────────────────────────────────

        private static void Wire(Object target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var prop = so.FindProperty(kv.Key);
                if (prop != null) prop.objectReferenceValue = kv.Value;
                else Debug.LogWarning($"[VehicleSetup] Field '{kv.Key}' not found on {target.GetType().Name}.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T Reload<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);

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
            Chain("Assets", "ScriptableObjects", "Vehicles");
            Chain("Assets", "ScriptableObjects", "Weapons");
            Chain("Assets", "Art", "Sprites");
            Chain("Assets", "Prefabs");
            Chain("Assets", "Resources");
        }

        private static void Chain(params string[] parts)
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
