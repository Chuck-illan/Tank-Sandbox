/// <summary>
/// Vehicle picker shown within the Briefing window (time frozen). On the first Briefing it builds one
/// button per VehicleCatalog entry at runtime (so adding a vehicle needs no UI code), each labelled with
/// name + a couple of stat lines. Clicking publishes VehicleSelectedEvent; PlayerSpawner re-applies it
/// to the live player. The default (entry 0) is highlighted to match the vehicle the spawner already
/// applied at spawn — selecting it explicitly is harmless. Built from the same in-scene uGUI +
/// LegacyRuntime.ttf primitives the Stage 5 UI uses. Talks to the rest of the game only via EventBus.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Entities;
using TankSandbox.GameFlow;

namespace TankSandbox.UI
{
    public class VehicleSelectPanel : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private VehicleCatalog _catalog;
        [Tooltip("Parent RectTransform the vehicle buttons are created under.")]
        [SerializeField] private RectTransform _listContainer;

        private const float ButtonWidth = 480f;
        private const float ButtonHeight = 104f;
        private const float ButtonSpacing = 116f;
        private static readonly Color Idle = new Color(0.16f, 0.20f, 0.28f, 0.95f);
        private static readonly Color Picked = new Color(0.22f, 0.42f, 0.30f, 1f);

        private Font _font;
        private bool _built;
        private readonly List<Image> _buttonBackgrounds = new List<Image>();
        private VehicleDefinition _selected;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_catalog == null) _catalog = Resources.Load<VehicleCatalog>("VehicleCatalog");
            if (_panel != null) _panel.SetActive(false);
        }

        private void OnEnable()  => EventBus.Subscribe<MissionPhaseChangedEvent>(OnPhase);
        private void OnDisable() => EventBus.Unsubscribe<MissionPhaseChangedEvent>(OnPhase);

        private void OnPhase(MissionPhaseChangedEvent e)
        {
            bool briefing = e.Current == MissionPhase.Briefing;
            if (briefing)
            {
                BuildOnce();
                // Each mission starts on the default — match the spawner, which re-defaults at spawn.
                _selected = _catalog != null ? _catalog.Default : null;
                RefreshHighlight();
            }
            if (_panel != null) _panel.SetActive(briefing);
        }

        private void BuildOnce()
        {
            if (_built) return;
            _built = true;
            if (_catalog == null || _catalog.vehicles == null || _listContainer == null) return;

            for (int i = 0; i < _catalog.vehicles.Count; i++)
            {
                var vehicle = _catalog.vehicles[i];
                if (vehicle == null) continue;
                CreateButton(vehicle, i);
            }
        }

        private void CreateButton(VehicleDefinition vehicle, int index)
        {
            var go = new GameObject($"Vehicle_{vehicle.vehicleId}", typeof(Image), typeof(Button));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(_listContainer, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            rt.anchoredPosition = new Vector2(0f, -(index * ButtonSpacing) - 8f);

            var bg = go.GetComponent<Image>();
            bg.color = Idle;
            _buttonBackgrounds.Add(bg);

            var nameLabel = Label(go.transform, "Name", string.IsNullOrEmpty(vehicle.displayName) ? vehicle.name : vehicle.displayName,
                28, new Vector2(0.5f, 0.72f), TextAnchor.MiddleCenter);
            nameLabel.fontStyle = FontStyle.Bold;
            Label(go.transform, "Stats", StatLine(vehicle), 20, new Vector2(0.5f, 0.30f), TextAnchor.MiddleCenter);

            var captured = vehicle;
            go.GetComponent<Button>().onClick.AddListener(() => Select(captured));
        }

        private void Select(VehicleDefinition vehicle)
        {
            _selected = vehicle;
            RefreshHighlight();
            EventBus.Publish(new VehicleSelectedEvent { Vehicle = vehicle });
        }

        private void RefreshHighlight()
        {
            if (_catalog == null) return;
            for (int i = 0; i < _buttonBackgrounds.Count && i < _catalog.vehicles.Count; i++)
                _buttonBackgrounds[i].color = _catalog.vehicles[i] == _selected ? Picked : Idle;
        }

        private static string StatLine(VehicleDefinition v)
        {
            string loco = v.capabilities != null ? v.capabilities.locomotion.ToString() : "Tracked";
            bool amphib = v.capabilities != null && v.capabilities.canTraverseDeepWater;
            string hp = v.stats != null ? v.stats.maxHealth.ToString("0") : "?";
            string spd = v.stats != null ? v.stats.maxMoveSpeed.ToString("0.#") : "?";
            string wpn = v.weapon != null ? (string.IsNullOrEmpty(v.weapon.displayName) ? v.weapon.name : v.weapon.displayName) : "—";
            return $"HP {hp}   SPD {spd}   {loco}{(amphib ? " · Amphibious" : "")}\n{wpn}";
        }

        private Text Label(Transform parent, string name, string text, int size, Vector2 anchor, TextAnchor align)
        {
            var go = new GameObject(name, typeof(Text));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(ButtonWidth - 20f, 56f);
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.alignment = align; t.color = Color.white;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }
    }
}
