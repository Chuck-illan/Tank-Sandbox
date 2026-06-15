/// <summary>
/// Fired when an objective's completion state changes. The UI and mission
/// logic both subscribe independently — neither calls the other directly.
/// </summary>
using System;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct ObjectiveUpdatedEvent
    {
        public string ObjectiveId;
        public bool IsComplete;
    }
}
