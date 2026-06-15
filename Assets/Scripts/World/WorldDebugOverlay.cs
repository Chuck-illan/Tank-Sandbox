/// <summary>
/// Play-mode debug helper: on left-click it queries WorldManager for the block and terrain under
/// the mouse cursor and logs them. Uses the New Input System (Mouse.current). Purely diagnostic —
/// safe to leave disabled or strip from builds.
/// </summary>
using UnityEngine;
using UnityEngine.InputSystem;

namespace TankSandbox.World
{
    public class WorldDebugOverlay : MonoBehaviour
    {
        [SerializeField] private Camera _camera;
        [SerializeField] private bool _enabled = true;

        private void Awake()
        {
            if (_camera == null) _camera = Camera.main;
        }

        private void Update()
        {
            if (!_enabled) return;
            if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;
            if (_camera == null || WorldManager.Instance == null) return;

            Vector2 screen = Mouse.current.position.ReadValue();
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -_camera.transform.position.z));
            Vector2 world2D = world;

            Vector3Int cell = WorldManager.Instance.WorldToCell(world2D);
            var block = WorldManager.Instance.GetBlockAt(cell);
            var terrain = WorldManager.Instance.GetTerrainAt(world2D);

            string blockDesc = block != null ? $"{block.displayName} ({block.category})" : "none";
            Debug.Log($"[WorldDebug] Cell {cell}: block={blockDesc}, " +
                      $"passable={WorldManager.Instance.IsPassable(world2D)}, " +
                      $"speedMult={terrain.speedMultiplier:0.00}, traction={terrain.tractionMultiplier:0.00}");
        }
    }
}
