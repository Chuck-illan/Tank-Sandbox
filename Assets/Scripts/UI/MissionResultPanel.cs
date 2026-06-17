/// <summary>
/// Mission result overlay. Shows on MissionCompleteEvent with success/fail, final score, and high score.
/// Retry reloads the level; Next advances (success + has-next only); Main Menu returns to the menu. All
/// actions call LevelController / GameManager seams; the panel holds no gameplay logic.
/// </summary>
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class MissionResultPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Text _titleText;
        [SerializeField] private Text _scoreText;
        [SerializeField] private Text _highScoreText;
        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _nextButton;
        [SerializeField] private Button _mainMenuButton;

        private void Awake()
        {
            if (_retryButton != null) _retryButton.onClick.AddListener(OnRetry);
            if (_nextButton != null) _nextButton.onClick.AddListener(OnNext);
            if (_mainMenuButton != null) _mainMenuButton.onClick.AddListener(OnMainMenu);
            if (_panel != null) _panel.SetActive(false);
        }

        private void OnEnable()  => EventBus.Subscribe<MissionCompleteEvent>(OnMissionComplete);
        private void OnDisable() => EventBus.Unsubscribe<MissionCompleteEvent>(OnMissionComplete);

        private void OnMissionComplete(MissionCompleteEvent e)
        {
            if (_panel != null) _panel.SetActive(true);
            if (_titleText != null) _titleText.text = e.Success ? "MISSION SUCCESS" : "MISSION FAILED";
            if (_scoreText != null) _scoreText.text = $"Score: {e.Score}";
            if (_highScoreText != null && ScoreManager.Instance != null)
                _highScoreText.text = $"Best: {ScoreManager.Instance.HighScore}";

            bool canAdvance = e.Success && LevelController.Instance != null && LevelController.Instance.CanAdvance;
            if (_nextButton != null) _nextButton.gameObject.SetActive(canAdvance);
        }

        private void OnRetry()
        {
            if (_panel != null) _panel.SetActive(false);
            if (LevelController.Instance != null) LevelController.Instance.RestartLevel();
        }

        private void OnNext()
        {
            if (_panel != null) _panel.SetActive(false);
            if (LevelController.Instance != null) LevelController.Instance.AdvanceLevel();
        }

        private void OnMainMenu()
        {
            if (_panel != null) _panel.SetActive(false);
            if (GameManager.Instance != null) GameManager.Instance.ReturnToMainMenu();
        }
    }
}
