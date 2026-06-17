/// <summary>
/// STUB objective seam (future): complete after surviving N seconds. The extensible pattern: Tick()
/// counts elapsed time and calls MarkComplete() when it reaches the duration.
/// TODO (future objective type): implement the timer.
/// </summary>
using UnityEngine;

namespace TankSandbox.GameFlow.Objectives
{
    public class SurviveObjective : MissionObjective
    {
        private readonly float _duration;
        private float _elapsed;

        public SurviveObjective(string id, string description, bool isRequired, float durationSeconds)
            : base(id, description, isRequired, Vector2.zero)
        {
            _duration = durationSeconds;
        }

        public override void Tick(float deltaTime)
        {
            // TODO: _elapsed += deltaTime; if (_elapsed >= _duration) MarkComplete();
        }
    }
}
