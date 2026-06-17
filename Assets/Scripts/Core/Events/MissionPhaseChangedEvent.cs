/// <summary>
/// Fired by MissionManager whenever the mission phase transitions (Briefing → Infiltrate → Extract →
/// Succeeded/Failed). The HUD's ALERT indicator and any escalation systems react to this.
/// </summary>
using System;
using TankSandbox.GameFlow;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct MissionPhaseChangedEvent
    {
        public MissionPhase Previous;
        public MissionPhase Current;
    }
}
