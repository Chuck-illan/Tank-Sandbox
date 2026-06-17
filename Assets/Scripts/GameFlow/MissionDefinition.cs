/// <summary>
/// Authored mission: identity, briefing text, the objective specs, and an optional time limit. Stage 5
/// ships the canonical "retrieve item then extract" mission; the objective spec list is structured so
/// more objective types (eliminate/survive) can be added without code changes to the mission flow.
/// </summary>
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.GameFlow
{
    public enum ObjectiveKind
    {
        RetrieveItem,
        ReachExtraction,
        // TODO (future): EliminateTargets, Survive — stub objective classes already exist.
        EliminateTargets,
        Survive
    }

    [Serializable]
    public class ObjectiveSpec
    {
        public ObjectiveKind kind = ObjectiveKind.RetrieveItem;
        public string objectiveId = "objective";
        public string description = "Objective";
        public bool isRequired = true;
        [Tooltip("Used by EliminateTargets/Survive stubs (count or seconds).")]
        public float amount = 0f;
    }

    [CreateAssetMenu(fileName = "Mission", menuName = "Tank Sandbox/GameFlow/Mission Definition", order = 1)]
    public class MissionDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string missionId;
        public string displayName;
        [TextArea] public string briefingText = "Infiltrate the enemy base, retrieve the package, and extract.";

        [Header("Objectives")]
        public List<ObjectiveSpec> objectives = new List<ObjectiveSpec>
        {
            new ObjectiveSpec { kind = ObjectiveKind.RetrieveItem,    objectiveId = "retrieve", description = "Retrieve the package" },
            new ObjectiveSpec { kind = ObjectiveKind.ReachExtraction, objectiveId = "extract",  description = "Carry it to extraction" },
        };

        [Header("Limits")]
        [Tooltip("0 = no time limit.")]
        public float timeLimitSeconds = 0f;
    }
}
