/// <summary>
/// Tracks whether the player is carrying the mission objective item. Lives on the PlayerTank; read by
/// ExtractionZone (gate the extraction) and the HUD. Set by ObjectiveItem on pickup.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.GameFlow
{
    public class PlayerCarryState : MonoBehaviour
    {
        public bool IsCarrying { get; private set; }

        /// <summary>Raised when carry state changes (true = picked up).</summary>
        public event Action<bool> CarryChanged;

        public void SetCarrying(bool carrying)
        {
            if (IsCarrying == carrying) return;
            IsCarrying = carrying;
            CarryChanged?.Invoke(carrying);
        }
    }
}
