/// <summary>
/// STUB objective seam (future): complete after destroying N targets. The extensible pattern: Activate()
/// subscribes to EnemyDestroyedEvent, counts down, and calls MarkComplete() at zero.
/// TODO (future objective type): implement the count + EventBus subscription.
/// </summary>
using UnityEngine;

namespace TankSandbox.GameFlow.Objectives
{
    public class EliminateTargetsObjective : MissionObjective
    {
        private readonly int _targetCount;

        public EliminateTargetsObjective(string id, string description, bool isRequired, int targetCount)
            : base(id, description, isRequired, Vector2.zero)
        {
            _targetCount = targetCount;
        }

        public override void Activate()
        {
            // TODO: EventBus.Subscribe<EnemyDestroyedEvent>(...); count toward _targetCount; MarkComplete() at 0.
        }

        public override void Deactivate()
        {
            // TODO: EventBus.Unsubscribe<EnemyDestroyedEvent>(...).
        }
    }
}
