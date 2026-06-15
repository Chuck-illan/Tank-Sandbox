/// <summary>
/// Fired when a mission ends (success or failure). Score is the final tally
/// at the moment of completion.
/// </summary>
using System;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct MissionCompleteEvent
    {
        public bool Success;
        public int Score;
    }
}
