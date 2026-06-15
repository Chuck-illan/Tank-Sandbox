/// <summary>
/// Implemented by world objects the player can interact with (pickups, extraction zones,
/// switches). The interactor is passed so the implementor can validate team/type.
/// </summary>
using UnityEngine;

namespace TankSandbox.Interfaces
{
    public interface IInteractable
    {
        void Interact(GameObject interactor);
    }
}
