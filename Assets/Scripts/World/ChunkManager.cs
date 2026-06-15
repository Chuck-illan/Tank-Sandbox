/// <summary>
/// Divides the world into fixed-size square chunks and tracks which are active around a focus
/// point (the player). Stage 2 may activate everything at once, but the data structure and
/// Activate/Deactivate API are built so chunk streaming can be enabled later without touching
/// callers. Fires ChunkLoadedEvent / ChunkUnloadedEvent through the EventBus.
/// </summary>
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Utilities;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.World
{
    public class ChunkManager : Singleton<ChunkManager>
    {
        /// <summary>Lightweight per-chunk record. Holds metadata only — tiles live in the Tilemaps.</summary>
        public class Chunk
        {
            public Vector2Int Coord;
            public bool IsActive;
            // Future: cached entity lists, baked nav data, spawn tables, etc.
        }

        [Tooltip("Chunk edge length in cells (e.g. 16 = 16x16 cell chunks).")]
        [SerializeField] private int _chunkSize = 16;

        private readonly Dictionary<Vector2Int, Chunk> _chunks = new Dictionary<Vector2Int, Chunk>();
        private readonly HashSet<Vector2Int> _activeChunks = new HashSet<Vector2Int>();

        public int ChunkSize => _chunkSize;
        public IReadOnlyCollection<Vector2Int> ActiveChunks => _activeChunks;

        /// <summary>Converts a cell coordinate to the chunk coordinate that contains it.</summary>
        public Vector2Int CellToChunk(Vector3Int cell)
        {
            return new Vector2Int(
                Mathf.FloorToInt(cell.x / (float)_chunkSize),
                Mathf.FloorToInt(cell.y / (float)_chunkSize));
        }

        /// <summary>Returns the chunk record for a coordinate, creating it on first request.</summary>
        public Chunk GetOrCreateChunk(Vector2Int coord)
        {
            if (!_chunks.TryGetValue(coord, out var chunk))
            {
                chunk = new Chunk { Coord = coord, IsActive = false };
                _chunks[coord] = chunk;
            }
            return chunk;
        }

        /// <summary>
        /// Activates the square block of chunks within <paramref name="radius"/> chunks of the
        /// focus point and deactivates any chunk that has left the radius.
        /// </summary>
        public void SetActiveChunksAround(Vector2 worldPos, int radius)
        {
            var grid = WorldManager.Instance != null ? WorldManager.Instance.Grid : null;
            Vector3Int centerCell = grid != null ? grid.WorldToCell(worldPos) : Vector3Int.zero;
            Vector2Int center = CellToChunk(centerCell);

            var wanted = new HashSet<Vector2Int>();
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                    wanted.Add(new Vector2Int(center.x + x, center.y + y));

            // Deactivate chunks that are no longer wanted.
            var toDeactivate = new List<Vector2Int>();
            foreach (var coord in _activeChunks)
                if (!wanted.Contains(coord)) toDeactivate.Add(coord);
            foreach (var coord in toDeactivate)
                Deactivate(coord);

            // Activate newly wanted chunks.
            foreach (var coord in wanted)
                if (!_activeChunks.Contains(coord)) Activate(coord);
        }

        /// <summary>Activates a single chunk and publishes ChunkLoadedEvent.</summary>
        public void Activate(Vector2Int coord)
        {
            var chunk = GetOrCreateChunk(coord);
            if (chunk.IsActive) return;
            chunk.IsActive = true;
            _activeChunks.Add(coord);
            EventBus.Publish(new ChunkLoadedEvent { ChunkCoord = coord });
        }

        /// <summary>Deactivates a single chunk and publishes ChunkUnloadedEvent.</summary>
        public void Deactivate(Vector2Int coord)
        {
            if (!_chunks.TryGetValue(coord, out var chunk) || !chunk.IsActive) return;
            chunk.IsActive = false;
            _activeChunks.Remove(coord);
            EventBus.Publish(new ChunkUnloadedEvent { ChunkCoord = coord });
        }

        /// <summary>Drops all chunk records (e.g. when regenerating the world).</summary>
        public void ResetChunks()
        {
            _activeChunks.Clear();
            _chunks.Clear();
        }

        // ── Debug gizmos ──────────────────────────────────────────────────────

        [Header("Gizmos")]
        [SerializeField] private bool _drawChunkGizmos = true;
        [SerializeField] private Vector2Int _gizmoChunkRange = new Vector2Int(8, 8);

        private void OnDrawGizmosSelected()
        {
            if (!_drawChunkGizmos) return;
            // Use a non-creating lookup so gizmos never spawn a singleton in edit mode.
            var wm = Object.FindFirstObjectByType<WorldManager>();
            var grid = wm != null ? wm.Grid : null;
            Vector3 cellSize = grid != null ? grid.cellSize : Vector3.one;
            Vector3 origin = grid != null ? grid.transform.position : Vector3.zero;
            float w = _chunkSize * cellSize.x;
            float h = _chunkSize * cellSize.y;

            for (int y = 0; y < _gizmoChunkRange.y; y++)
            {
                for (int x = 0; x < _gizmoChunkRange.x; x++)
                {
                    var coord = new Vector2Int(x, y);
                    Gizmos.color = _activeChunks.Contains(coord)
                        ? new Color(0.2f, 1f, 0.4f, 0.5f)
                        : new Color(1f, 1f, 1f, 0.12f);
                    Vector3 c = origin + new Vector3((x + 0.5f) * w, (y + 0.5f) * h, 0f);
                    Gizmos.DrawWireCube(c, new Vector3(w, h, 0f));
                }
            }
        }
    }
}
