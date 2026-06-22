/// <summary>
/// Pure-rendering 2.5D depth layer (Stage 8 — "grounded blocks" revision). Vehicles always draw above
/// walls (no Y-occlusion, no clipping); depth instead comes from a soft drop-shadow cast onto the ground
/// along each wall mass's SOUTH edge (toward the viewer). On each map generation the DepthRenderer pools a
/// SpriteRenderer per south-edge raised cell, places the shared shadow sprite just south of it, and sorts
/// it above the ground but below vehicles. The camera transparency sort is left at Default (plain order
/// layering keeps vehicles over walls). Touches NO physics, colliders, movement, or generation; revert
/// simply hides the shadows (and, via DepthEnabled, the entity shadows).
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.World
{
    public class DepthRenderer : MonoBehaviour
    {
        [SerializeField] private WorldManager _worldManager;
        [SerializeField] private Camera _camera;
        [Tooltip("Shared soft drop-shadow sprite (pivot top-centre) cast south of walls.")]
        [SerializeField] private Sprite _wallShadowSprite;
        [Tooltip("Master switch / revert path. Off = exact pre-Stage-8 flat look.")]
        [SerializeField] private bool _elevationEnabled = true;
        [Tooltip("Sort order for wall shadows: above ground/obstacle tiles, below vehicles (order 10).")]
        [SerializeField] private int _shadowSortOrder = 2;

        /// <summary>Whether 2.5D rendering is active. Entity shadows read this so the revert hides them too.</summary>
        public static bool DepthEnabled { get; private set; } = true;

        private Transform _container;
        private readonly List<SpriteRenderer> _pool = new List<SpriteRenderer>();

        private WorldManager World => _worldManager != null ? _worldManager : WorldManager.Instance;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
            EnsureContainer();
            ApplyMode();
        }

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e) => Rebuild();

        /// <summary>Runtime toggle (revert path): flips depth rendering on/off and rebuilds.</summary>
        public void SetElevationEnabled(bool enabled)
        {
            _elevationEnabled = enabled;
            ApplyMode();
            Rebuild();
        }

        private void EnsureContainer()
        {
            if (_container != null) return;
            var go = new GameObject("WallShadows");
            go.transform.SetParent(transform, false);
            _container = go.transform;
        }

        /// <summary>
        /// Plain Default transparency sort — vehicles (sortingOrder 10) always layer above walls (1), so
        /// there is no Y-occlusion and nothing clips. Also resets any Custom-Axis left by an earlier build.
        /// </summary>
        private void ApplyMode()
        {
            DepthEnabled = _elevationEnabled;
            if (_camera != null)
            {
                _camera.transparencySortMode = TransparencySortMode.Default;
                _camera.transparencySortAxis = new Vector3(0f, 0f, 1f);
            }

            // Walls render via the obstacle tilemap; make sure its renderer is on (an earlier build could
            // have left it disabled, which shows walls as black background). Collision is unaffected.
            var world = World;
            if (world != null && world.ObstacleTilemap != null &&
                world.ObstacleTilemap.TryGetComponent<TilemapRenderer>(out var obstacleRenderer))
                obstacleRenderer.enabled = true;
        }

        /// <summary>Rebuilds the pooled south-edge wall shadows from the committed obstacle cells.</summary>
        public void Rebuild()
        {
            EnsureContainer();
            var world = World;
            int used = 0;

            if (_elevationEnabled && _wallShadowSprite != null &&
                world != null && world.ObstacleTilemap != null && world.Grid != null)
            {
                var obstacles = world.ObstacleTilemap;
                var grid = world.Grid;
                float halfCellY = grid.cellSize.y * 0.5f;
                obstacles.CompressBounds();

                foreach (var pos in obstacles.cellBounds.allPositionsWithin)
                {
                    if (!obstacles.HasTile(pos)) continue;
                    var block = world.GetBlockAt(pos);
                    if (block == null || block.blockHeight <= 0f) continue; // only raised walls cast shadows

                    // South-edge only: skip cells that have another raised wall directly south.
                    var south = world.GetBlockAt(pos + Vector3Int.down);
                    if (south != null && south.blockHeight > 0f) continue;

                    var sr = GetPooled(used++);
                    sr.sprite = _wallShadowSprite;
                    sr.sortingOrder = _shadowSortOrder;
                    Vector3 p = grid.GetCellCenterWorld(pos);
                    p.y -= halfCellY; // pivot is top-centre, so the shadow hangs south onto the ground
                    sr.transform.position = p;
                    sr.enabled = true;
                }
            }

            for (int i = used; i < _pool.Count; i++)
                if (_pool[i] != null) _pool[i].enabled = false;
        }

        private SpriteRenderer GetPooled(int index)
        {
            while (_pool.Count <= index)
            {
                var go = new GameObject("WallShadow");
                go.transform.SetParent(_container, false);
                _pool.Add(go.AddComponent<SpriteRenderer>());
            }
            return _pool[index];
        }
    }
}
