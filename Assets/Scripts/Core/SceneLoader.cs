/// <summary>
/// Handles synchronous and async scene transitions. Currently backed by Unity's
/// SceneManager. The Addressables interface is stubbed for a future swap —
/// replace the internal implementation without changing call sites.
/// Lives on the persistent "GameSystems" GameObject in the Bootstrap scene.
/// </summary>
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TankSandbox.Utilities;

namespace TankSandbox.Core
{
    public class SceneLoader : Singleton<SceneLoader>
    {
        [SerializeField] private string _loadingSceneName = "Loading";

        /// <summary>Synchronous scene load. Prefer LoadSceneAsync for gameplay scenes.</summary>
        public void LoadScene(string sceneName)
        {
            SceneManager.LoadScene(sceneName);
        }

        /// <summary>Coroutine-based async load with optional loading screen.</summary>
        public void LoadSceneAsync(string sceneName)
        {
            StartCoroutine(LoadAsync(sceneName));
        }

        /// <summary>Reloads the currently active scene.</summary>
        public void ReloadCurrentScene()
        {
            LoadSceneAsync(SceneManager.GetActiveScene().name);
        }

        private IEnumerator LoadAsync(string sceneName)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            op.allowSceneActivation = false;

            while (!op.isDone)
            {
                // Progress is 0–0.9 during load, 0.9 when ready to activate.
                if (op.progress >= 0.9f)
                    op.allowSceneActivation = true;

                yield return null;
            }
        }

        // ── Addressables stub ─────────────────────────────────────────────────
        // TODO: Replace LoadAsync body with Addressables.LoadSceneAsync when
        //       the Addressables package is added. The public API above stays identical.
    }
}
