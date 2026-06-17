/// <summary>
/// Fired by ObjectiveItem when the player picks up the mission item. Triggers the Infiltrate→Extract
/// transition and the alert escalation wave.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct ItemRetrievedEvent
    {
        public Vector2 Position;
    }
}
