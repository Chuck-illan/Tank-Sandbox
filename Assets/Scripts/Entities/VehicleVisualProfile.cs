/// <summary>
/// The visual identity of a vehicle: the hull and turret sprites applied at spawn, plus a
/// locomotion-visual hint (tracks vs wheels) reserved for the Stage 9 LocomotionAnimator. Stage 6 only
/// stores and applies the two sprites; the hint is recorded now so authoring is forward-compatible.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Entities
{
    [Serializable]
    public class VehicleVisualProfile
    {
        public Sprite hullSprite;
        public Sprite turretSprite;

        [Tooltip("Visual locomotion hint consumed by the Stage 9 animator (tracks vs wheels). " +
                 "Independent of the capability locomotion, though they usually match.")]
        public Locomotion locomotionVisual = Locomotion.Tracked;
    }
}
