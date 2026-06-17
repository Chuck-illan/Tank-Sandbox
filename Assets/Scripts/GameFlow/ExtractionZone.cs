/// <summary>
/// Trigger zone at MapData.extractionPoint. When the player enters WHILE carrying the objective item,
/// it reports the extraction to MissionManager, which completes the Reach (extraction) objective and
/// resolves the mission as a success. Inert until the item is retrieved.
/// </summary>
using UnityEngine;

namespace TankSandbox.GameFlow
{
    [RequireComponent(typeof(Collider2D))]
    public class ExtractionZone : MonoBehaviour
    {
        private bool _used;

        private void Reset()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_used) return;
            GameObject root = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            var carry = root.GetComponent<PlayerCarryState>();
            if (carry == null || !carry.IsCarrying) return; // need the player carrying the item

            _used = true;
            if (MissionManager.Instance != null) MissionManager.Instance.NotifyExtractionReached();
        }
    }
}
