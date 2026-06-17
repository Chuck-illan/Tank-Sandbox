/// <summary>
/// Abstract base for a mission objective. Implements IObjective (IsComplete / OnObjectiveComplete) and
/// adds an id, description, required flag, a HUD world-marker position, and Activate/Deactivate/Tick
/// hooks so objective types can be event-driven or polled. Completion is signalled via MarkComplete();
/// concrete types decide WHEN that happens (external trigger, event, or timer).
/// </summary>
using System;
using UnityEngine;
using TankSandbox.Interfaces;

namespace TankSandbox.GameFlow
{
    public abstract class MissionObjective : IObjective
    {
        public string ObjectiveId { get; protected set; }
        public string Description { get; protected set; }
        public bool IsRequired { get; protected set; } = true;
        public Vector2 WorldPosition { get; protected set; }

        public bool IsComplete { get; private set; }

        /// <summary>Raised once when this objective completes.</summary>
        public event Action<MissionObjective> Completed;

        protected MissionObjective(string id, string description, bool isRequired, Vector2 worldPosition)
        {
            ObjectiveId = id;
            Description = description;
            IsRequired = isRequired;
            WorldPosition = worldPosition;
        }

        /// <summary>Called when the objective becomes active (subscribe to events here).</summary>
        public virtual void Activate() { }

        /// <summary>Called when the objective is torn down (unsubscribe here).</summary>
        public virtual void Deactivate() { }

        /// <summary>Per-frame hook for timer/poll-based objectives.</summary>
        public virtual void Tick(float deltaTime) { }

        /// <summary>Marks the objective complete (idempotent) and fires the hooks.</summary>
        public void MarkComplete()
        {
            if (IsComplete) return;
            IsComplete = true;
            OnObjectiveComplete();
            Completed?.Invoke(this);
        }

        public virtual void OnObjectiveComplete() { }
    }
}
