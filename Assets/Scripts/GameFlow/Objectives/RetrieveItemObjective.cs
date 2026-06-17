/// <summary>
/// Objective: pick up the mission item (deep in the enemy base). Completed externally by MissionManager
/// when ItemRetrievedEvent fires. WorldPosition marks the item for the HUD waypoint during Infiltrate.
/// </summary>
using UnityEngine;

namespace TankSandbox.GameFlow.Objectives
{
    public class RetrieveItemObjective : MissionObjective
    {
        public RetrieveItemObjective(string id, string description, bool isRequired, Vector2 itemPosition)
            : base(id, description, isRequired, itemPosition) { }
    }
}
