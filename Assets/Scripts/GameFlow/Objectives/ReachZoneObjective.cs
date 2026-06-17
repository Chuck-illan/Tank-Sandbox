/// <summary>
/// Objective: reach a target zone — used for extraction (optionally requiring the item be carried).
/// Completed externally by MissionManager when the ExtractionZone reports a valid entry. WorldPosition
/// marks the zone for the HUD waypoint during Extract.
/// </summary>
using UnityEngine;

namespace TankSandbox.GameFlow.Objectives
{
    public class ReachZoneObjective : MissionObjective
    {
        public bool RequiresItem { get; }

        public ReachZoneObjective(string id, string description, bool isRequired, Vector2 zonePosition, bool requiresItem)
            : base(id, description, isRequired, zonePosition)
        {
            RequiresItem = requiresItem;
        }
    }
}
