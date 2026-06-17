/// <summary>
/// Fired by LevelController when a level begins (after generation + spawn). Carries the level id,
/// campaign index, and difficulty so HUD/briefing/audio can react.
/// </summary>
using System;

namespace TankSandbox.Core.Events
{
    [Serializable]
    public struct LevelStartedEvent
    {
        public string LevelId;
        public int Index;
        public float Difficulty;
    }
}
