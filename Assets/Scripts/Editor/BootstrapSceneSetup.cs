/// <summary>
/// Editor utility that auto-attaches core manager components to the "GameSystems"
/// GameObject in the Bootstrap scene. Run via Tools > Tank Sandbox > Setup Bootstrap Scene.
/// Only runs in the Editor — stripped from builds automatically.
/// </summary>
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TankSandbox.Core;

namespace TankSandbox.Editor
{
    public static class BootstrapSceneSetup
    {
        [MenuItem("Tools/Tank Sandbox/Setup Bootstrap Scene")]
        public static void SetupBootstrapScene()
        {
            const string scenePath = "Assets/Scenes/Bootstrap.unity";

            // Open the Bootstrap scene if it isn't already active.
            Scene active = SceneManager.GetActiveScene();
            if (active.path != scenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(scenePath);
                active = SceneManager.GetActiveScene();
            }

            // Find or create the GameSystems root object.
            GameObject root = GameObject.Find("GameSystems");
            if (root == null)
            {
                root = new GameObject("GameSystems");
                Debug.Log("[Bootstrap] Created 'GameSystems' GameObject.");
            }

            // Attach singletons — AddComponent only if not already present.
            EnsureComponent<GameManager>(root);
            EnsureComponent<AudioManager>(root);
            EnsureComponent<SettingsManager>(root);
            EnsureComponent<SceneLoader>(root);

            EditorSceneManager.MarkSceneDirty(active);
            EditorSceneManager.SaveScene(active);

            Debug.Log("[Bootstrap] Bootstrap scene setup complete.");
        }

        private static void EnsureComponent<T>(GameObject go) where T : Component
        {
            if (go.GetComponent<T>() == null)
            {
                go.AddComponent<T>();
                Debug.Log($"[Bootstrap] Added {typeof(T).Name}.");
            }
        }
    }
}
#endif
