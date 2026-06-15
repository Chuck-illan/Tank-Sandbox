/// <summary>
/// Decides where the mission objective and extraction point sit once a map is generated, and
/// (later) spawns the corresponding prefabs. It listens for MapGeneratedEvent rather than holding
/// a reference to MapGenerator, keeping the World subsystem decoupled. Stage 2 only records the
/// positions and logs them — actual prefab spawning is stubbed with a TODO.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.World
{
    public class ObjectiveSpawner : MonoBehaviour
    {
        public Vector2 ObjectivePosition { get; private set; }
        public Vector2 ExtractionPosition { get; private set; }
        public bool HasPlacement { get; private set; }

        private void OnEnable()  => EventBus.Subscribe<MapGeneratedEvent>(OnMapGenerated);
        private void OnDisable() => EventBus.Unsubscribe<MapGeneratedEvent>(OnMapGenerated);

        private void OnMapGenerated(MapGeneratedEvent e)
        {
            ObjectivePosition = e.ObjectivePoint;
            ExtractionPosition = e.ExtractionPoint;
            HasPlacement = true;

            // TODO (Stage 4+): instantiate the objective pickup prefab at ObjectivePosition and the
            //       extraction-zone trigger prefab at ExtractionPosition (route through ObjectPool).
            Debug.Log($"[ObjectiveSpawner] Objective marked at {ObjectivePosition}, extraction at {ExtractionPosition}.");
        }

        private void OnDrawGizmos()
        {
            if (!HasPlacement) return;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(ObjectivePosition, 0.75f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(ExtractionPosition, 0.75f);
        }
    }
}
