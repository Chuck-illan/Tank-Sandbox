/// <summary>
/// The mission package, spawned at MapData.objectivePoint. Implements IInteractable (the interface's
/// first real consumer). Auto-pickup on touch: when the player overlaps it, Interact attaches it to the
/// player (sets PlayerCarryState), publishes ItemRetrievedEvent (which drives the Infiltrate→Extract
/// transition + alert wave), and rides along as a visual carried marker.
/// </summary>
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;
using TankSandbox.Interfaces;

namespace TankSandbox.GameFlow
{
    [RequireComponent(typeof(Collider2D))]
    public class ObjectiveItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private Vector3 _carryOffset = new Vector3(0f, 0.6f, 0f);
        private bool _retrieved;

        private void Reset()
        {
            var col = GetComponent<Collider2D>();
            if (col != null) col.isTrigger = true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_retrieved) return;
            GameObject root = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
            if (root.GetComponent<PlayerCarryState>() != null)
                Interact(root);
        }

        public void Interact(GameObject interactor)
        {
            if (_retrieved || interactor == null) return;
            var carry = interactor.GetComponent<PlayerCarryState>();
            if (carry == null) return; // only the player can carry

            _retrieved = true;
            carry.SetCarrying(true);

            // Ride along visually; stop blocking/triggering.
            transform.SetParent(interactor.transform);
            transform.localPosition = _carryOffset;
            var col = GetComponent<Collider2D>();
            if (col != null) col.enabled = false;

            EventBus.Publish(new ItemRetrievedEvent { Position = transform.position });
        }
    }
}
