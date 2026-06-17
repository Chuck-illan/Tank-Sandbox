/// <summary>
/// Briefing overlay shown at the start of a mission (MissionPhase.Briefing, time frozen). Displays the
/// MissionDefinition briefing text; the Begin button calls MissionManager.BeginInfiltrate to start play.
/// </summary>
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class BriefingPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Text _briefingText;
        [SerializeField] private Button _beginButton;

        private void Awake()
        {
            if (_beginButton != null) _beginButton.onClick.AddListener(OnBegin);
            if (_panel != null) _panel.SetActive(false);
        }

        private void OnEnable()  => EventBus.Subscribe<MissionPhaseChangedEvent>(OnPhase);
        private void OnDisable() => EventBus.Unsubscribe<MissionPhaseChangedEvent>(OnPhase);

        private void OnPhase(MissionPhaseChangedEvent e)
        {
            bool briefing = e.Current == MissionPhase.Briefing;
            if (_panel != null) _panel.SetActive(briefing);
            if (briefing && _briefingText != null && MissionManager.Instance != null)
                _briefingText.text = MissionManager.Instance.BriefingText;
        }

        private void OnBegin()
        {
            if (MissionManager.Instance != null) MissionManager.Instance.BeginInfiltrate();
            if (_panel != null) _panel.SetActive(false);
        }
    }
}
