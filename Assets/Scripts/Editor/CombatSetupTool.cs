/// <summary>
/// One-click Stage 4 setup (GUID-safe, programmatic — same pattern as Stage 2/3 tools). Creates the
/// weapon + projectile assets, enemy/turret stat assets, placeholder sprites, the EnemyTank and
/// TurretStructure prefabs (fully wired), upgrades the existing PlayerTank prefab with a weapon, and
/// wires ProjectilePool + TargetingService + EnemyTestSpawner into the Gameplay scene. Idempotent.
/// Menu: Tools > Tank Sandbox > Combat > Setup Stage 4 (Weapons + Enemies + Scene).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TankSandbox.Combat;
using TankSandbox.Entities;
using TankSandbox.GameFlow;
using TankSandbox.Movement;

namespace TankSandbox.Editor
{
    public static class CombatSetupTool
    {
        private const string WeaponsDir = "Assets/ScriptableObjects/Weapons";
        private const string EnemiesDir = "Assets/ScriptableObjects/Enemies";
        private const string SpritesDir = "Assets/Art/Sprites";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string PlayerPrefabPath = "Assets/Prefabs/PlayerTank.prefab";
        private const string EnemyPrefabPath  = "Assets/Prefabs/EnemyTank.prefab";
        private const string TurretPrefabPath = "Assets/Prefabs/TurretStructure.prefab";
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Tank Sandbox/Combat/Setup Stage 4 (Weapons + Enemies + Scene)")]
        public static void SetupStage4()
        {
            EnsureFolders();

            // 1) Projectiles.
            var shell = LoadOrCreate<ProjectileDefinition>($"{WeaponsDir}/Shell_Standard.asset");
            shell.projectileId = "shell_standard"; shell.displayName = "Standard Shell";
            shell.damage = 34f; shell.speed = 16f; shell.lifetime = 2.5f;
            shell.type = ProjectileType.Direct; shell.damagesBlocks = true; shell.damagesTanks = true;
            shell.visualSprite = MakeSprite("Proj_Shell", 8, 14, new Vector2(0.5f, 0.5f), 32f,
                (x, y) => new Color(0.95f, 0.78f, 0.25f));
            EditorUtility.SetDirty(shell);

            var bullet = LoadOrCreate<ProjectileDefinition>($"{WeaponsDir}/Bullet_Light.asset");
            bullet.projectileId = "bullet_light"; bullet.displayName = "Light Bullet";
            bullet.damage = 8f; bullet.speed = 22f; bullet.lifetime = 1.5f;
            bullet.type = ProjectileType.Direct; bullet.damagesBlocks = true; bullet.damagesTanks = true;
            bullet.visualSprite = MakeSprite("Proj_Bullet", 6, 6, new Vector2(0.5f, 0.5f), 32f,
                (x, y) => new Color(1f, 0.95f, 0.6f));
            EditorUtility.SetDirty(bullet);

            // 2) Weapons.
            var cannon = LoadOrCreate<WeaponDefinition>($"{WeaponsDir}/Cannon_Standard.asset");
            cannon.weaponId = "cannon_standard"; cannon.displayName = "Standard Cannon";
            cannon.damage = 34f; cannon.fireRate = 1.2f; cannon.projectileSpeed = 16f; cannon.projectileLifetime = 2.5f;
            cannon.spread = 1f; cannon.projectilesPerShot = 1; cannon.recoilForce = 2f;
            cannon.projectile = shell; cannon.fireSfxName = "cannon_fire";
            EditorUtility.SetDirty(cannon);

            var mg = LoadOrCreate<WeaponDefinition>($"{WeaponsDir}/MachineGun_Light.asset");
            mg.weaponId = "mg_light"; mg.displayName = "Light Machine Gun";
            mg.damage = 8f; mg.fireRate = 8f; mg.projectileSpeed = 22f; mg.projectileLifetime = 1.5f;
            mg.spread = 4f; mg.projectilesPerShot = 1; mg.recoilForce = 0f;
            mg.projectile = bullet; mg.fireSfxName = "mg_fire";
            EditorUtility.SetDirty(mg);

            // 3) Enemy + turret stats.
            var enemyStats = LoadOrCreate<EnemyTankStats>($"{EnemiesDir}/EnemyTank_Basic.asset");
            enemyStats.maxHealth = 60f; enemyStats.maxMoveSpeed = 4f; enemyStats.acceleration = 14f;
            enemyStats.reverseSpeedMultiplier = 0.4f; enemyStats.hullTurnRate = 110f;
            enemyStats.turretTurnRate = 160f; enemyStats.baseTraction = 7f;
            enemyStats.detectionRange = 14f; enemyStats.engageRange = 9f; enemyStats.loseTargetRange = 20f;
            enemyStats.aimErrorDegrees = 7f; enemyStats.weapon = mg;
            EditorUtility.SetDirty(enemyStats);

            var turretStats = LoadOrCreate<TurretStructureStats>($"{EnemiesDir}/Turret_Basic.asset");
            turretStats.maxHealth = 80f; turretStats.detectionRange = 12f; turretStats.engageRange = 11f;
            turretStats.turnRate = 120f; turretStats.aimErrorDegrees = 4f; turretStats.weapon = cannon;
            EditorUtility.SetDirty(turretStats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4) Prefabs.
            GameObject enemyPrefab  = BuildEnemyTankPrefab(enemyStats);
            GameObject turretPrefab = BuildTurretStructurePrefab(turretStats);
            UpgradePlayerPrefab(cannon);

            // 5) Scene wiring.
            WireScene(enemyPrefab, turretPrefab, shell, bullet);

            Debug.Log("[CombatSetupTool] Stage 4 setup complete. Press Play in the Gameplay scene: " +
                      "fire with the mouse, destroy walls + enemies; enemies detect/chase/shoot; turrets " +
                      "activate on proximity. Projectiles are pooled (no per-shot allocation).");
        }

        // ── Enemy tank prefab ─────────────────────────────────────────────────

        private static GameObject BuildEnemyTankPrefab(EnemyTankStats stats)
        {
            var root = new GameObject("EnemyTank");

            var rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f; rb.freezeRotation = true; rb.linearDamping = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            var col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.3f, 1.3f);

            var faction = root.AddComponent<FactionMember>();
            var terrain = root.AddComponent<TerrainEffector>();
            var health  = root.AddComponent<HealthSystem>();
            var turret  = root.AddComponent<TurretController>();
            var driver  = root.AddComponent<EnemyHullDriver>();
            var weapon  = root.AddComponent<WeaponController>();
            var ai      = root.AddComponent<EnemyAIController>();
            var enemy   = root.AddComponent<EnemyTank>();

            var hullGO = new GameObject("Hull");
            hullGO.transform.SetParent(root.transform);
            var hullSR = hullGO.AddComponent<SpriteRenderer>();
            hullSR.sprite = MakeEnemyHullSprite(); hullSR.sortingOrder = 10;

            var turretGO = new GameObject("Turret");
            turretGO.transform.SetParent(root.transform);
            var turretSR = turretGO.AddComponent<SpriteRenderer>();
            turretSR.sprite = MakeEnemyTurretSprite(); turretSR.sortingOrder = 20;

            var fireMount = new GameObject("FireMount");
            fireMount.transform.SetParent(turretGO.transform);
            fireMount.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            WireEnum(faction, "_faction", (int)Faction.Enemy);
            Wire(terrain, new() { { "_rb", rb } });
            Wire(turret, new() { { "_turret", turretGO.transform }, { "_fireMount", fireMount.transform }, { "_stats", stats } });
            Wire(driver, new() { { "_stats", stats }, { "_terrain", terrain }, { "_rb", rb } });
            Wire(weapon, new() { { "_weapon", stats.weapon }, { "_fireMount", fireMount.transform }, { "_firerBody", rb } });
            Wire(ai, new() { { "_stats", stats }, { "_driver", driver }, { "_turret", turret }, { "_weapon", weapon }, { "_faction", faction } });
            Wire(enemy, new() { { "_stats", stats }, { "_health", health }, { "_ai", ai }, { "_driver", driver }, { "_turret", turret }, { "_weapon", weapon } });

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[CombatSetupTool] Saved {EnemyPrefabPath}.");
            return prefab;
        }

        // ── Turret structure prefab ───────────────────────────────────────────

        private static GameObject BuildTurretStructurePrefab(TurretStructureStats stats)
        {
            var root = new GameObject("TurretStructure");

            var col = root.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.2f, 1.2f);

            var faction = root.AddComponent<FactionMember>();
            var health  = root.AddComponent<HealthSystem>();
            var turret  = root.AddComponent<TurretController>();
            var weapon  = root.AddComponent<WeaponController>();
            var structure = root.AddComponent<TurretStructure>();

            var baseGO = new GameObject("Base");
            baseGO.transform.SetParent(root.transform);
            var baseSR = baseGO.AddComponent<SpriteRenderer>();
            baseSR.sprite = MakeTurretBaseSprite(); baseSR.sortingOrder = 10;

            var turretGO = new GameObject("Turret");
            turretGO.transform.SetParent(root.transform);
            var turretSR = turretGO.AddComponent<SpriteRenderer>();
            turretSR.sprite = MakeEnemyTurretSprite(); turretSR.sortingOrder = 20;

            var fireMount = new GameObject("FireMount");
            fireMount.transform.SetParent(turretGO.transform);
            fireMount.transform.localPosition = new Vector3(0f, 0.9f, 0f);

            WireEnum(faction, "_faction", (int)Faction.Enemy);
            Wire(turret, new() { { "_turret", turretGO.transform }, { "_fireMount", fireMount.transform } });
            WireFloat(turret, "_turnRateFallback", stats.turnRate);
            Wire(weapon, new() { { "_weapon", stats.weapon }, { "_fireMount", fireMount.transform } });
            Wire(structure, new() { { "_stats", stats }, { "_health", health }, { "_turret", turret }, { "_weapon", weapon }, { "_faction", faction } });

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, TurretPrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log($"[CombatSetupTool] Saved {TurretPrefabPath}.");
            return prefab;
        }

        // ── Player prefab upgrade ─────────────────────────────────────────────

        private static void UpgradePlayerPrefab(WeaponDefinition weapon)
        {
            if (!File.Exists(PlayerPrefabPath))
            {
                Debug.LogWarning($"[CombatSetupTool] {PlayerPrefabPath} not found — run Stage 3 setup first.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var turret = root.GetComponent<TurretController>();
                var input  = root.GetComponent<TankInputReader>();
                var rb     = root.GetComponent<Rigidbody2D>();
                Transform fireMount = turret != null ? turret.FireMount : null;

                var faction = root.GetComponent<FactionMember>() ?? root.AddComponent<FactionMember>();
                var weaponCtrl = root.GetComponent<WeaponController>() ?? root.AddComponent<WeaponController>();
                var binding = root.GetComponent<PlayerWeaponBinding>() ?? root.AddComponent<PlayerWeaponBinding>();

                WireEnum(faction, "_faction", (int)Faction.Player);
                Wire(weaponCtrl, new() { { "_weapon", weapon }, { "_fireMount", fireMount }, { "_firerBody", rb } });
                Wire(binding, new() { { "_input", input }, { "_turret", turret }, { "_weapon", weaponCtrl }, { "_faction", faction } });

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[CombatSetupTool] Upgraded PlayerTank prefab with WeaponController + binding + Player faction.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ── Scene wiring ──────────────────────────────────────────────────────

        private static void WireScene(GameObject enemyPrefab, GameObject turretPrefab,
            ProjectileDefinition shell, ProjectileDefinition bullet)
        {
            if (!File.Exists(ScenePath))
            {
                Debug.LogWarning($"[CombatSetupTool] {ScenePath} not found — run Stage 2/3 setup first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath);

            var systems = GameObject.Find("CombatSystems") ?? new GameObject("CombatSystems");
            var pool = systems.GetComponent<ProjectilePool>() ?? systems.AddComponent<ProjectilePool>();
            if (systems.GetComponent<TargetingService>() == null) systems.AddComponent<TargetingService>();
            var spawner = systems.GetComponent<EnemyTestSpawner>() ?? systems.AddComponent<EnemyTestSpawner>();

            // Prewarm list on the pool.
            var poolSo = new SerializedObject(pool);
            var prewarm = poolSo.FindProperty("_prewarm");
            prewarm.arraySize = 2;
            SetPrewarmEntry(prewarm.GetArrayElementAtIndex(0), shell, 32);
            SetPrewarmEntry(prewarm.GetArrayElementAtIndex(1), bullet, 64);
            poolSo.ApplyModifiedPropertiesWithoutUndo();

            Wire(spawner, new() { { "_enemyTankPrefab", enemyPrefab }, { "_turretPrefab", turretPrefab } });

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CombatSetupTool] Wired ProjectilePool + TargetingService + EnemyTestSpawner into the scene.");
        }

        private static void SetPrewarmEntry(SerializedProperty element, ProjectileDefinition def, int count)
        {
            element.FindPropertyRelative("projectile").objectReferenceValue = def;
            element.FindPropertyRelative("count").intValue = count;
        }

        // ── Sprites ───────────────────────────────────────────────────────────

        private static Sprite MakeEnemyHullSprite()
        {
            const int s = 48;
            return MakeSprite("EnemyHull", s, s, new Vector2(0.5f, 0.5f), 32f, (x, y) =>
            {
                if (x < 2 || y < 2 || x >= s - 2 || y >= s - 2) return new Color(0.12f, 0.05f, 0.05f);
                if (y >= s - 12) return new Color(0.95f, 0.55f, 0.35f);   // front marker
                return new Color(0.55f, 0.18f, 0.16f);                    // red body
            });
        }

        private static Sprite MakeEnemyTurretSprite()
        {
            const int w = 16, h = 40;
            return MakeSprite("EnemyTurret", w, h, new Vector2(0.5f, 0.28f), 32f, (x, y) =>
            {
                if (y < 18) { if (x < 2 || x >= w - 2) return Color.clear; return new Color(0.30f, 0.12f, 0.12f); }
                if (x >= 6 && x < 10) return new Color(0.45f, 0.20f, 0.20f);
                return Color.clear;
            });
        }

        private static Sprite MakeTurretBaseSprite()
        {
            const int s = 40;
            return MakeSprite("TurretBase", s, s, new Vector2(0.5f, 0.5f), 32f, (x, y) =>
            {
                float cx = x - s * 0.5f, cy = y - s * 0.5f;
                if (cx * cx + cy * cy > (s * 0.5f) * (s * 0.5f)) return Color.clear; // circle
                return new Color(0.22f, 0.20f, 0.24f);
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
                else Debug.LogWarning($"[CombatSetupTool] Field '{kv.Key}' not found on {target.GetType().Name}.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireEnum(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) p.enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) p.floatValue = value;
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
            CreateFolderChain("Assets", "ScriptableObjects", "Weapons");
            CreateFolderChain("Assets", "ScriptableObjects", "Enemies");
            CreateFolderChain("Assets", "Art", "Sprites");
            CreateFolderChain("Assets", "Prefabs");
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
