/// <summary>
/// Thin wrapper around the TankControls Input Action Asset. Exposes intent (move vector, aim world
/// position, fire state, pause event) so movement/turret code never touches the Input System
/// directly. Handles mouse-vs-gamepad aim transparently: a mouse provides an absolute screen point
/// (converted to world via the camera); a gamepad right stick provides a direction projected from
/// the tank. The Fire action is wired now but only surfaced as state — Stage 4 consumes it.
/// </summary>
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TankSandbox.Movement
{
    public class TankInputReader : MonoBehaviour
    {
        [Header("Input")]
        [SerializeField] private InputActionAsset _actions;
        [SerializeField] private Camera _camera;

        [Header("Gamepad Aim")]
        [Tooltip("How far ahead of the tank the gamepad stick projects the aim point, in units.")]
        [SerializeField] private float _gamepadAimDistance = 6f;

        private InputAction _move;
        private InputAction _aim;
        private InputAction _fire;
        private InputAction _pause;

        private Vector2 _cachedAimWorld;

        /// <summary>Raised when the Pause action is performed (Esc / Start).</summary>
        public event Action PauseRequested;

        /// <summary>Movement intent: x = steer (A/D), y = throttle (W/S). Range roughly [-1,1].</summary>
        public Vector2 MoveInput => _move != null ? _move.ReadValue<Vector2>() : Vector2.zero;

        /// <summary>True on the frame Fire was pressed.</summary>
        public bool FirePressed => _fire != null && _fire.WasPressedThisFrame();

        /// <summary>True while Fire is held.</summary>
        public bool FireHeld => _fire != null && _fire.IsPressed();

        /// <summary>World-space point the turret should aim at, resolved per input device.</summary>
        public Vector2 AimWorldPosition
        {
            get
            {
                if (_aim == null) return _cachedAimWorld;

                var device = _aim.activeControl != null ? _aim.activeControl.device : null;
                if (device is Gamepad)
                {
                    Vector2 stick = _aim.ReadValue<Vector2>();
                    if (stick.sqrMagnitude > 0.04f) // outside a small deadzone
                        _cachedAimWorld = (Vector2)transform.position + stick.normalized * _gamepadAimDistance;
                    return _cachedAimWorld;
                }

                // Mouse / pointer: the Aim value is a screen-pixel position.
                Vector2 screen = _aim.ReadValue<Vector2>();
                _cachedAimWorld = ScreenToWorld(screen);
                return _cachedAimWorld;
            }
        }

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            CacheActions();
        }

        private void OnEnable()
        {
            CacheActions();
            _actions?.FindActionMap("Gameplay", true)?.Enable();
            if (_pause != null) _pause.performed += OnPausePerformed;
        }

        private void OnDisable()
        {
            if (_pause != null) _pause.performed -= OnPausePerformed;
            _actions?.FindActionMap("Gameplay", true)?.Disable();
        }

        private void CacheActions()
        {
            if (_actions == null || _move != null) return;
            var map = _actions.FindActionMap("Gameplay", true);
            _move  = map.FindAction("Move", true);
            _aim   = map.FindAction("Aim", true);
            _fire  = map.FindAction("Fire", true);
            _pause = map.FindAction("Pause", true);
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx) => PauseRequested?.Invoke();

        private Vector2 ScreenToWorld(Vector2 screen)
        {
            if (_camera == null) _camera = Camera.main;
            if (_camera == null) return _cachedAimWorld;
            // Distance from camera to the gameplay plane (z = 0).
            float depth = Mathf.Abs(_camera.transform.position.z);
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            return new Vector2(world.x, world.y);
        }
    }
}
