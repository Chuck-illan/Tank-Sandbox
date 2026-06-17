/// <summary>
/// Main menu canvas panel (alpha: in-scene, not a separate scene). Shown while GameState is MainMenu.
/// Start begins the saved/first level via LevelController; Quit exits. Decoupled — reacts to
/// GameStateChangedEvent and calls orchestrator seams on button press.
/// </summary>
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class MainMenuController : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _startButton;
        [SerializeField] private Button _quitButton;

        private void Awake()
        {
            if (_startButton != null) _startButton.onClick.AddListener(OnStart);
            if (_quitButton != null) _quitButton.onClick.AddListener(OnQuit);
            // GameManager defaults to MainMenu, so show at boot.
            if (_panel != null) _panel.SetActive(true);
        }

        private void OnEnable()  => EventBus.Subscribe<GameStateChangedEvent>(OnGameState);
        private void OnDisable() => EventBus.Unsubscribe<GameStateChangedEvent>(OnGameState);

        private void OnGameState(GameStateChangedEvent e)
        {
            if (_panel != null) _panel.SetActive(e.Current == GameState.MainMenu);
        }

        private void OnStart()
        {
            if (LevelController.Instance != null) LevelController.Instance.StartSavedLevel();
        }

        private void OnQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
