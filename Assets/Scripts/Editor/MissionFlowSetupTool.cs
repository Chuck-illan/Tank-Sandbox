/// <summary>
/// One-click Stage 5 setup (GUID-safe, programmatic). Creates the campaign assets (mission, wave
/// schedules, 3 rising-difficulty levels, sequence), the ObjectiveItem + ExtractionZone prefabs, adds
/// PlayerCarryState to the player prefab, and patches the Gameplay scene: disables MapGenerator
/// auto-generate, removes the old EnemyTestSpawner, adds GameFlowSystems (LevelController/MissionManager/
/// ScoreManager/WaveSpawner) wired to assets, and builds a functional uGUI canvas (MainMenu/HUD/Briefing/
/// Pause/Result) with an Input-System EventSystem. Idempotent. Menu: Tools > Tank Sandbox > GameFlow >
/// Setup Stage 5 (Mission Loop + UI).
/// </summary>
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TankSandbox.GameFlow;
using TankSandbox.UI;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class MissionFlowSetupTool
    {
        private const string LevelsDir = "Assets/ScriptableObjects/Levels";
        private const string MissionsDir = "Assets/ScriptableObjects/Missions";
        private const string WavesDir = "Assets/ScriptableObjects/Waves";
        private const string SpritesDir = "Assets/Art/Sprites";
        private const string PrefabsDir = "Assets/Prefabs";
        private const string ResourcesDir = "Assets/Resources"; // runtime fallback for key gameflow assets
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        private static Font _font;

        [MenuItem("Tools/Tank Sandbox/GameFlow/Setup Stage 5 (Mission Loop + UI)")]
        public static void SetupStage5()
        {
            EnsureFolders();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // 1) Mission + waves + levels + sequence.
            var mission = LoadOrCreate<MissionDefinition>($"{MissionsDir}/Mission_RetrieveExtract.asset");
            mission.missionId = "retrieve_extract";
            mission.displayName = "Retrieve & Extract";
            EditorUtility.SetDirty(mission);

            // Campaign lives in Resources so LevelController can fall back to it if the scene wiring is missing.
            var sequence = LoadOrCreate<LevelSequence>($"{ResourcesDir}/Campaign.asset");
            sequence.levels = new List<LevelDefinition>
            {
                MakeLevel("Level_1", "Outpost", 11111, 0.2f, mission, MakeWaveSchedule("Waves_1", 3)),
                MakeLevel("Level_2", "Canyon Run", 22222, 0.5f, mission, MakeWaveSchedule("Waves_2", 4)),
                MakeLevel("Level_3", "The Citadel", 33333, 0.8f, mission, MakeWaveSchedule("Waves_3", 6)),
            };
            EditorUtility.SetDirty(sequence);

            // 2) Prefabs (saved into Resources for the runtime fallback).
            BuildItemPrefab();
            BuildZonePrefab();
            AddPlayerCarryState();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 3) Scene patch — PatchScene reloads every asset by path AFTER the Refresh above, because
            //    Refresh invalidates in-memory asset references (which is why the first run wired nulls).
            PatchScene();

            Debug.Log("[MissionFlow] Stage 5 setup complete. Open Gameplay and press Play: Main Menu → Start → " +
                      "briefing → fight to the item → alert → extract → result. Retry/Next and high score persist.");
        }

        // ── Asset builders ────────────────────────────────────────────────────

        private static LevelDefinition MakeLevel(string file, string display, int seed, float difficulty,
            MissionDefinition mission, WaveSchedule waves)
        {
            var level = LoadOrCreate<LevelDefinition>($"{LevelsDir}/{file}.asset");
            level.levelId = file.ToLowerInvariant();
            level.displayName = display;
            level.useRandomSeed = false;
            level.seed = seed;
            level.difficulty = difficulty;
            level.mission = mission;
            level.waveSchedule = waves;
            level.parScore = 1000 + Mathf.RoundToInt(difficulty * 1500f);
            level.parTimeSeconds = 180f;
            EditorUtility.SetDirty(level);
            return level;
        }

        private static WaveSchedule MakeWaveSchedule(string file, int alertCount)
        {
            var ws = LoadOrCreate<WaveSchedule>($"{WavesDir}/{file}.asset");
            ws.reinforcements = new List<WaveDefinition>
            {
                new WaveDefinition { waveName = "Reinforce", kind = WaveKind.Reinforcement, enemyTankCount = 2, spawnDelay = 45f },
            };
            ws.alertWave = new WaveDefinition { waveName = "Alert", kind = WaveKind.Alert, enemyTankCount = alertCount, spawnDelay = 0f };
            ws.difficultyCountScale = 1.0f;
            EditorUtility.SetDirty(ws);
            return ws;
        }

        private static GameObject BuildItemPrefab()
        {
            var root = new GameObject("ObjectiveItem");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = MakeSprite("UI_ObjectiveItem", 24, 24, (x, y) =>
            {
                float cx = x - 12f, cy = y - 12f;
                return (Mathf.Abs(cx) + Mathf.Abs(cy)) <= 11f ? new Color(1f, 0.85f, 0.2f) : Color.clear; // diamond
            });
            sr.sortingOrder = 25;
            var col = root.AddComponent<CircleCollider2D>();
            col.isTrigger = true; col.radius = 0.7f;
            root.AddComponent<ObjectiveItem>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ResourcesDir}/ObjectiveItem.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildZonePrefab()
        {
            var root = new GameObject("ExtractionZone");
            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = MakeSprite("UI_ExtractionZone", 32, 32, (x, y) =>
            {
                bool border = x < 2 || y < 2 || x >= 30 || y >= 30;
                return border ? new Color(0.2f, 0.9f, 1f, 0.9f) : new Color(0.2f, 0.9f, 1f, 0.18f);
            });
            sr.sortingOrder = 5;
            sr.transform.localScale = new Vector3(3f, 3f, 1f);
            var col = root.AddComponent<BoxCollider2D>();
            col.isTrigger = true; col.size = new Vector2(3f, 3f);
            root.AddComponent<ExtractionZone>();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ResourcesDir}/ExtractionZone.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void AddPlayerCarryState()
        {
            const string path = "Assets/Prefabs/PlayerTank.prefab";
            if (!File.Exists(path)) { Debug.LogWarning("[MissionFlow] PlayerTank prefab missing — run Stage 3 setup."); return; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (root.GetComponent<PlayerCarryState>() == null) root.AddComponent<PlayerCarryState>();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ── Scene patch ───────────────────────────────────────────────────────

        private static void PatchScene()
        {
            if (!File.Exists(ScenePath)) { Debug.LogWarning($"[MissionFlow] {ScenePath} not found."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);

            // Fresh, valid asset handles (post-Refresh) so the scene serializes real references, not nulls.
            var sequence = AssetDatabase.LoadAssetAtPath<LevelSequence>($"{ResourcesDir}/Campaign.asset");
            var itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ResourcesDir}/ObjectiveItem.prefab");
            var zonePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ResourcesDir}/ExtractionZone.prefab");
            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/EnemyTank.prefab");
            var turretPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsDir}/TurretStructure.prefab");

            // Disable auto-generate (LevelController drives generation now).
            var generator = Object.FindFirstObjectByType<MapGenerator>();
            if (generator != null) SetBool(generator, "_generateOnStart", false);

            // Remove the temporary EnemyTestSpawner (now a missing script after deletion).
            var combat = GameObject.Find("CombatSystems");
            if (combat != null) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(combat);

            // GameFlow orchestrators.
            var sys = GameObject.Find("GameFlowSystems") ?? new GameObject("GameFlowSystems");
            var level = GetOrAdd<LevelController>(sys);
            GetOrAdd<MissionManager>(sys);
            GetOrAdd<ScoreManager>(sys);
            var wave = GetOrAdd<WaveSpawner>(sys);
            var mission = sys.GetComponent<MissionManager>();

            Wire(level, new() { { "_sequence", sequence } });
            Wire(mission, new() { { "_objectiveItemPrefab", itemPrefab }, { "_extractionZonePrefab", zonePrefab } });
            Wire(wave, new() { { "_enemyTankPrefab", enemyPrefab }, { "_turretPrefab", turretPrefab } });

            BuildUI();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[MissionFlow] Patched Gameplay scene (GameFlowSystems + UI; removed EnemyTestSpawner).");
        }

        // ── UI construction ───────────────────────────────────────────────────

        private static void BuildUI()
        {
            if (GameObject.Find("UICanvas") != null) return; // idempotent

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                var module = es.AddComponent<InputSystemUIInputModule>();
                // AssignDefaultActions() exists in Input System 1.8+; call it defensively via reflection
                // so this editor tool never fails to compile on an older package version.
                typeof(InputSystemUIInputModule).GetMethod("AssignDefaultActions")?.Invoke(module, null);
            }

            var canvasGO = new GameObject("UICanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            BuildMainMenu(canvasGO);
            BuildHUD(canvasGO);
            BuildBriefing(canvasGO);
            BuildPause(canvasGO);
            BuildResult(canvasGO);
        }

        private static void BuildMainMenu(GameObject canvas)
        {
            var panel = Panel(canvas.transform, "MainMenuPanel", new Color(0.05f, 0.06f, 0.09f, 1f), true);
            Label(panel.transform, "Title", "TANK SANDBOX", 80, new Vector2(0.5f, 0.72f));
            var start = Btn(panel.transform, "StartButton", "START", new Vector2(0.5f, 0.5f));
            var quit = Btn(panel.transform, "QuitButton", "QUIT", new Vector2(0.5f, 0.38f));

            var ctrl = canvas.AddComponent<MainMenuController>();
            Wire(ctrl, new() { { "_panel", panel }, { "_startButton", start }, { "_quitButton", quit } });
        }

        private static void BuildHUD(GameObject canvas)
        {
            var panel = Panel(canvas.transform, "HUDPanel", new Color(0, 0, 0, 0f), false);
            var health = Bar(panel.transform, "HealthBar", new Vector2(0.13f, 0.95f), new Vector2(300, 28));
            var objective = Label(panel.transform, "ObjectiveText", "Objective", 30, new Vector2(0.5f, 0.95f));
            var score = Label(panel.transform, "ScoreText", "SCORE  0", 30, new Vector2(0.87f, 0.95f));
            var alert = Label(panel.transform, "AlertText", "! ALERT !", 40, new Vector2(0.5f, 0.86f));
            alert.color = new Color(1f, 0.25f, 0.2f);
            alert.gameObject.SetActive(false);
            var waypoint = MarkerImage(panel.transform, "Waypoint");

            var ctrl = canvas.AddComponent<HUDController>();
            Wire(ctrl, new()
            {
                { "_panel", panel }, { "_healthBar", health }, { "_objectiveText", objective.GetComponent<Text>() },
                { "_scoreText", score.GetComponent<Text>() }, { "_alertIndicator", alert.gameObject },
                { "_waypointMarker", waypoint }, { "_camera", Camera.main },
            });
        }

        private static void BuildBriefing(GameObject canvas)
        {
            var panel = Panel(canvas.transform, "BriefingPanel", new Color(0.03f, 0.05f, 0.08f, 0.92f), false);
            var text = Label(panel.transform, "BriefingText", "Briefing", 34, new Vector2(0.5f, 0.6f));
            text.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 400);
            var begin = Btn(panel.transform, "BeginButton", "BEGIN", new Vector2(0.5f, 0.32f));

            var ctrl = canvas.AddComponent<BriefingPanel>();
            Wire(ctrl, new() { { "_panel", panel }, { "_briefingText", text.GetComponent<Text>() }, { "_beginButton", begin } });
        }

        private static void BuildPause(GameObject canvas)
        {
            var panel = Panel(canvas.transform, "PausePanel", new Color(0.02f, 0.03f, 0.05f, 0.85f), false);
            Label(panel.transform, "PausedTitle", "PAUSED", 70, new Vector2(0.5f, 0.66f));
            var resume = Btn(panel.transform, "ResumeButton", "RESUME", new Vector2(0.5f, 0.5f));
            var restart = Btn(panel.transform, "RestartButton", "RESTART", new Vector2(0.5f, 0.4f));
            var menu = Btn(panel.transform, "MenuButton", "MAIN MENU", new Vector2(0.5f, 0.3f));

            var ctrl = canvas.AddComponent<PauseMenu>();
            Wire(ctrl, new() { { "_panel", panel }, { "_resumeButton", resume }, { "_restartButton", restart }, { "_mainMenuButton", menu } });
        }

        private static void BuildResult(GameObject canvas)
        {
            var panel = Panel(canvas.transform, "ResultPanel", new Color(0.03f, 0.04f, 0.06f, 0.92f), false);
            var title = Label(panel.transform, "ResultTitle", "MISSION", 70, new Vector2(0.5f, 0.66f));
            var score = Label(panel.transform, "ResultScore", "Score: 0", 36, new Vector2(0.5f, 0.55f));
            var high = Label(panel.transform, "ResultHigh", "Best: 0", 30, new Vector2(0.5f, 0.49f));
            var retry = Btn(panel.transform, "RetryButton", "RETRY", new Vector2(0.36f, 0.34f));
            var next = Btn(panel.transform, "NextButton", "NEXT", new Vector2(0.5f, 0.34f));
            var menu = Btn(panel.transform, "MenuButton2", "MAIN MENU", new Vector2(0.66f, 0.34f));

            var ctrl = canvas.AddComponent<MissionResultPanel>();
            Wire(ctrl, new()
            {
                { "_panel", panel }, { "_titleText", title.GetComponent<Text>() }, { "_scoreText", score.GetComponent<Text>() },
                { "_highScoreText", high.GetComponent<Text>() }, { "_retryButton", retry }, { "_nextButton", next }, { "_mainMenuButton", menu },
            });
        }

        // ── UI primitives ─────────────────────────────────────────────────────

        private static GameObject Panel(Transform parent, string name, Color color, bool active)
        {
            var go = new GameObject(name, typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt);
            go.GetComponent<Image>().color = color;
            go.SetActive(active);
            return go;
        }

        private static Text Label(Transform parent, string name, string text, int size, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(900, 80);
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.alignment = TextAnchor.MiddleCenter; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }

        private static Button Btn(Transform parent, string name, string label, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(260, 64);
            go.GetComponent<Image>().color = new Color(0.18f, 0.22f, 0.30f, 1f);
            var lbl = Label(go.transform, "Label", label, 28, new Vector2(0.5f, 0.5f));
            Stretch(lbl.GetComponent<RectTransform>());
            return go.GetComponent<Button>();
        }

        private static Slider Bar(Transform parent, string name, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            var bg = new GameObject("Background", typeof(Image));
            bg.transform.SetParent(go.transform, false);
            Stretch(bg.GetComponent<RectTransform>());
            bg.GetComponent<Image>().color = new Color(0.1f, 0.1f, 0.1f, 0.85f);

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            Stretch(fillArea.GetComponent<RectTransform>());

            var fill = new GameObject("Fill", typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            Stretch(fill.GetComponent<RectTransform>());
            fill.GetComponent<Image>().color = new Color(0.85f, 0.25f, 0.2f, 1f);

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.transition = Selectable.Transition.None;
            slider.interactable = false;
            slider.minValue = 0; slider.maxValue = 100; slider.value = 100;
            return slider;
        }

        private static RectTransform MarkerImage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(Image));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(28, 28);
            go.GetComponent<Image>().color = new Color(1f, 0.85f, 0.2f, 0.9f);
            return rt;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        // ── Sprites + shared helpers ──────────────────────────────────────────

        private static Sprite MakeSprite(string name, int w, int h, System.Func<int, int, Color> painter)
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
            importer.spritePixelsPerUnit = w; // ≈ 1 world unit
            importer.filterMode = FilterMode.Point;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
            => go.GetComponent<T>() ?? go.AddComponent<T>();

        private static void Wire(Object target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var prop = so.FindProperty(kv.Key);
                if (prop != null) prop.objectReferenceValue = kv.Value;
                else Debug.LogWarning($"[MissionFlow] Field '{kv.Key}' not found on {target.GetType().Name}.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) p.boolValue = value;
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
            Chain("Assets", "ScriptableObjects", "Levels");
            Chain("Assets", "ScriptableObjects", "Missions");
            Chain("Assets", "ScriptableObjects", "Waves");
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
