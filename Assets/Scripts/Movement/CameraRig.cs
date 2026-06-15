/// <summary>
/// Cinemachine-free top-down follow camera. Acquires its target from PlayerSpawnedEvent and the
/// world extents from MapGeneratedEvent (both via EventBus — no hard references). Each LateUpdate it
/// SmoothDamps toward the target plus an optional look-ahead in the turret's aim direction, then soft
/// clamps so the view never shows beyond the map border. Orthographic.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Movement;
using TankSandbox.World;

namespace TankSandbox.Movement
{
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private Vector3 _followOffset = new Vector3(0f, 0f, -10f);
        [SerializeField] private float _smoothTime = 0.18f;
        [SerializeField] private float _lookAheadDistance = 2.5f;
        [Tooltip("Orthographic half-height used during gameplay follow.")]
        [SerializeField] private float _orthographicSize = 9f;

        private Transform _target;
        private TurretController _targetTurret;

        private Vector3 _velocity;
        private bool _hasBounds;
        private Vector2 _worldMin;
        private Vector2 _worldMax;

        private void Awake()
        {
            if (_camera == null) _camera = GetComponent<Camera>();
            _camera.orthographic = true;
            _camera.orthographicSize = _orthographicSize;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerSpawnedEvent>(OnPlayerSpawned);
            EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);
        }

        private void OnPlayerSpawned(PlayerSpawnedEvent e)
        {
            if (e.PlayerTank == null) return;
            _target = e.PlayerTank.transform;
            _targetTurret = e.PlayerTank.GetComponent<TurretController>();
            // Snap immediately so the camera doesn't sweep across the map on spawn.
            transform.position = ClampToBounds(_target.position + _followOffset);
        }

        private void OnMapGenerated(MapGeneratedEvent e) => CaptureBounds();

        private void LateUpdate()
        {
            if (_target == null) return;

            Vector3 lookAhead = Vector3.zero;
            if (_targetTurret != null)
                lookAhead = (Vector3)(_targetTurret.AimDirection * _lookAheadDistance);

            Vector3 desired = _target.position + _followOffset + lookAhead;
            desired.z = _followOffset.z;
            desired = ClampToBounds(desired);

            Vector3 pos = Vector3.SmoothDamp(transform.position, desired, ref _velocity, _smoothTime);
            pos.z = _followOffset.z;
            transform.position = pos;
        }

        private Vector3 ClampToBounds(Vector3 desired)
        {
            if (!_hasBounds) return desired;

            float halfH = _camera.orthographicSize;
            float halfW = halfH * _camera.aspect;

            float minX = _worldMin.x + halfW, maxX = _worldMax.x - halfW;
            float minY = _worldMin.y + halfH, maxY = _worldMax.y - halfH;

            // If the map is smaller than the view on an axis, centre on that axis instead.
            desired.x = minX <= maxX ? Mathf.Clamp(desired.x, minX, maxX) : (_worldMin.x + _worldMax.x) * 0.5f;
            desired.y = minY <= maxY ? Mathf.Clamp(desired.y, minY, maxY) : (_worldMin.y + _worldMax.y) * 0.5f;
            return desired;
        }

        private void CaptureBounds()
        {
            var world = WorldManager.Instance;
            if (world == null || world.Grid == null || world.ObstacleTilemap == null) return;

            var tm = world.ObstacleTilemap;
            tm.CompressBounds();
            BoundsInt cb = tm.cellBounds;
            Vector3 min = world.Grid.CellToWorld(cb.min);
            Vector3 max = world.Grid.CellToWorld(cb.max);
            _worldMin = new Vector2(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y));
            _worldMax = new Vector2(Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
            _hasBounds = true;
        }
    }
}
