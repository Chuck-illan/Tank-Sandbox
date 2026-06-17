/// <summary>
/// Fired by WaveSpawner when a wave begins. isAlert marks the escalation wave triggered on retrieval.
/// </summary>
using System;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct WaveStartedEvent
    {
        public int WaveIndex;
        public bool IsAlert;
    }
}
