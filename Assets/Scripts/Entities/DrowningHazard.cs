/// <summary>
/// Capability-gated drown hazard: replaces deep-water "invisible walls" with a survivable sinking
/// hazard. Each FixedUpdate it reads the SurfaceTier under the vehicle's centre; if it is DeepWater and
/// this vehicle's VehicleCapabilities can't traverse deep water, it begins drowning — cutting control +
/// weapons and playing a sink cue (scale-down + tint). If the vehicle returns to non-deep ground before
/// the grace window (drownSeconds) elapses it recovers (rewards reversing out); otherwise it is killed
/// through the standard HealthSystem death seam (player → mission fail, enemy → EnemyDestroyedEvent +
/// pool return). Amphibious vehicles never drown; shallow water never drowns anyone. The check is
/// capability-driven (tier-not-traversable ⇒ hazard) so Stage 11 boats reuse it inverted (land = hazard).
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Combat;
using TankSandbox.Interfaces;
using TankSandbox.Movement;
using TankSandbox.World;

namespace TankSandbox.Entities
{
    public class DrowningHazard : MonoBehaviour
    {
        [Header("Drowning")]
        [Tooltip("Grace window over deep water before destruction. Reverse out before this to survive.")]
        [SerializeField] private float _drownSeconds = 0.9f;
        [Tooltip("Damage routed through HealthSystem on drown (lethal — uses the normal death path).")]
        [SerializeField] private float _lethalDamage = 100000f;

        [Header("Sink cue")]
        [Tooltip("Sprite scale fraction at full submersion.")]
        [SerializeField] private float _sinkScale = 0.35f;
        [Tooltip("Sprites tint toward this colour as the vehicle sinks.")]
        [SerializeField] private Color _sinkTint = new Color(0.30f, 0.42f, 0.62f);

        private VehicleCapabilities _capabilities;

        private IDamageable _damageable;
        private TankHullController _playerHull;
        private EnemyHullDriver _enemyHull;
        private PlayerWeaponBinding _weaponBinding;
        private EnemyAIController _ai;
        private bool _isPlayer;

        private SpriteRenderer[] _renderers;
        private Color[] _baseColors;
        private Vector3 _baseScale;

        private bool _drowning;
        private bool _dead;
        private float _timer;

        /// <summary>Set by PlayerVehicleConfigurator at spawn. Null ⇒ treated as non-amphibious (can drown).</summary>
        public void Configure(VehicleCapabilities capabilities) => _capabilities = capabilities;

        private void Awake()
        {
            _damageable    = GetComponent<IDamageable>();
            _playerHull    = GetComponent<TankHullController>();
            _enemyHull     = GetComponent<EnemyHullDriver>();
            _weaponBinding = GetComponent<PlayerWeaponBinding>();
            _ai            = GetComponent<EnemyAIController>();
            _isPlayer      = _playerHull != null;

            _renderers = GetComponentsInChildren<SpriteRenderer>(true);
            _baseColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++) _baseColors[i] = _renderers[i].color;
            _baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            // Fresh state for spawn / pool reuse.
            _drowning = false;
            _dead = false;
            _timer = 0f;
            RestoreVisual();
            SetControl(true);
        }

        private void FixedUpdate()
        {
            if (_dead) return;
            var world = WorldManager.Instance;
            if (world == null) return;

            if (IsOverLethalDeepWater(world))
            {
                if (!_drowning) BeginDrown();
                else
                {
                    _timer += Time.fixedDeltaTime;
                    ApplySinkVisual(Mathf.Clamp01(_timer / Mathf.Max(0.01f, _drownSeconds)));
                    if (_timer >= _drownSeconds) CompleteDrown();
                }
            }
            else if (_drowning)
            {
                CancelDrown();
            }
        }

        private bool IsOverLethalDeepWater(WorldManager world)
        {
            if (_capabilities != null && _capabilities.canTraverseDeepWater) return false; // amphibious: safe
            var block = world.GetBlockAt(world.WorldToCell(transform.position));
            return block is TerrainBlockDefinition t && t.surfaceTier == SurfaceTier.DeepWater;
        }

        private void BeginDrown()
        {
            _drowning = true;
            _timer = 0f;
            SetControl(false);
            EventBus.Publish(new VehicleDrowningEvent
            {
                Vehicle = gameObject, Position = transform.position, IsPlayer = _isPlayer
            });
        }

        private void CancelDrown()
        {
            _drowning = false;
            _timer = 0f;
            SetControl(true);
            RestoreVisual();
        }

        private void CompleteDrown()
        {
            if (_dead) return;
            _dead = true;
            _drowning = false;
            EventBus.Publish(new VehicleDrownedEvent
            {
                Vehicle = gameObject, Position = transform.position, IsPlayer = _isPlayer
            });
            // Route through the standard death seam so the usual outcomes fire unchanged.
            _damageable?.TakeDamage(_lethalDamage);
        }

        private void SetControl(bool enabled)
        {
            if (_playerHull != null)    _playerHull.ControlEnabled = enabled;
            if (_enemyHull != null)     _enemyHull.enabled = enabled;
            if (_weaponBinding != null) _weaponBinding.enabled = enabled;
            if (_ai != null)            _ai.enabled = enabled;
        }

        private void ApplySinkVisual(float t)
        {
            transform.localScale = _baseScale * Mathf.Lerp(1f, _sinkScale, t);
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].color = Color.Lerp(_baseColors[i], _sinkTint, t);
        }

        private void RestoreVisual()
        {
            transform.localScale = _baseScale;
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].color = _baseColors[i];
        }
    }
}
