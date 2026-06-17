/// <summary>
/// Pause overlay. The Pause input action toggles GameManager Playing↔Paused (handled by PlayerTank);
/// this panel shows/hides on GameStateChangedEvent and offers Resume / Restart / Main Menu. Buttons call
/// the GameManager + LevelController seams — no gameplay logic here.
/// </summary>
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class PauseMenu : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Button _restartButton;
        [SerializeField] private Button _mainMenuButton;

        private void Awake()
        {
            if (_resumeButton != null) _resumeButton.onClick.AddListener(OnResume);
            if (_restartButton != null) _restartButton.onClick.AddListener(OnRestart);
            if (_mainMenuButton != null) _mainMenuButton.onClick.AddListener(OnMainMenu);
            if (_panel != null) _panel.SetActive(false);
        }

        private void OnEnable()  => EventBus.Subscribe<GameStateChangedEvent>(OnGameState);
        private void OnDisable() => EventBus.Unsubscribe<GameStateChangedEvent>(OnGameState);

        private void OnGameState(GameStateChangedEvent e)
        {
            if (_panel != null) _panel.SetActive(e.Current == GameState.Paused);
        }

        private void OnResume()
        {
            if (GameManager.Instance != null) GameManager.Instance.ResumeGame();
        }

        private void OnRestart()
        {
            if (GameManager.Instance != null) GameManager.Instance.ResumeGame(); // unfreeze before reload
            if (LevelController.Instance != null) LevelController.Instance.RestartLevel();
        }

        private void OnMainMenu()
        {
            Time.timeScale = 1f;
            if (GameManager.Instance != null) GameManager.Instance.ReturnToMainMenu();
        }
    }
}
