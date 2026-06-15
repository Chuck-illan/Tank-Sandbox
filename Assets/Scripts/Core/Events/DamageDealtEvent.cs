/// <summary>
/// Optional feedback event published when damage is applied to an entity. Reserved for future
/// scoring, hit markers, and damage-number UI — not required by core combat, but a clean seam.
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Combat;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct DamageDealtEvent
    {
        public GameObject Target;
        public float Amount;
        public Faction Source;
    }
}
