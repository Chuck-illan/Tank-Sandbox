/// <summary>
/// Owns the active mission objectives, evaluates completion, and publishes ObjectiveUpdatedEvent on any
/// change. Notifies its owner (MissionManager) when all REQUIRED objectives are complete. Exposes the
/// current-objective text + world position for the HUD waypoint. A plain class (not a MonoBehaviour) —
/// MissionManager drives its Tick and completion calls.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;
using TankSandbox.Core;
using TankSandbox.Core.Events;

namespace TankSandbox.GameFlow
{
    public class ObjectiveTracker
    {
        private readonly List<MissionObjective> _objectives = new List<MissionObjective>();

        /// <summary>Raised when every required objective is complete.</summary>
        public event Action AllRequiredCompleted;

        public IReadOnlyList<MissionObjective> Objectives => _objectives;

        public void SetObjectives(IEnumerable<MissionObjective> objectives)
        {
            Clear();
            foreach (var o in objectives)
            {
                _objectives.Add(o);
                o.Completed += OnObjectiveCompleted;
                o.Activate();
                EventBus.Publish(new ObjectiveUpdatedEvent { ObjectiveId = o.ObjectiveId, IsComplete = o.IsComplete });
            }
        }

        public void Clear()
        {
            foreach (var o in _objectives)
            {
                o.Completed -= OnObjectiveCompleted;
                o.Deactivate();
            }
            _objectives.Clear();
        }

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < _objectives.Count; i++)
                if (!_objectives[i].IsComplete) _objectives[i].Tick(deltaTime);
        }

        /// <summary>Marks the objective with this id complete (no-op if not found / already done).</summary>
        public void CompleteById(string objectiveId)
        {
            foreach (var o in _objectives)
                if (o.ObjectiveId == objectiveId) { o.MarkComplete(); return; }
        }

        public bool AllRequiredComplete()
        {
            if (_objectives.Count == 0) return false;
            foreach (var o in _objectives)
                if (o.IsRequired && !o.IsComplete) return false;
            return true;
        }

        public string CurrentObjectiveText
        {
            get { var o = FirstIncompleteRequired(); return o != null ? o.Description : "All objectives complete"; }
        }

        public bool TryGetCurrentObjectivePosition(out Vector2 worldPosition)
        {
            var o = FirstIncompleteRequired();
            if (o != null) { worldPosition = o.WorldPosition; return true; }
            worldPosition = default;
            return false;
        }

        private MissionObjective FirstIncompleteRequired()
        {
            foreach (var o in _objectives)
                if (o.IsRequired && !o.IsComplete) return o;
            return null;
        }

        private void OnObjectiveCompleted(MissionObjective o)
        {
            EventBus.Publish(new ObjectiveUpdatedEvent { ObjectiveId = o.ObjectiveId, IsComplete = true });
            if (AllRequiredComplete()) AllRequiredCompleted?.Invoke();
        }
    }
}
