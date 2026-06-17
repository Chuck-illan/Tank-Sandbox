/// <summary>
/// Serializable description of one enemy wave: how many tanks, when, and what role it plays. Kept as a
/// plain serializable type embedded in WaveSchedule (no separate asset needed per wave).
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.GameFlow
{
    public enum WaveKind
    {
        /// <summary>Static defenders placed at level start (uses MapData.enemySpawnPositions).</summary>
        InitialDefenders,
        /// <summary>Timed reinforcement during the mission.</summary>
        Reinforcement,
        /// <summary>Escalation wave triggered when the player retrieves the item.</summary>
        Alert
    }

    [Serializable]
    public class WaveDefinition
    {
        public string waveName = "Wave";
        public WaveKind kind = WaveKind.Reinforcement;

        [Tooltip("Base number of enemy tanks (scaled up by level difficulty at spawn time).")]
        public int enemyTankCount = 3;

        [Tooltip("Seconds after the wave is triggered before it spawns.")]
        public float spawnDelay = 0f;
    }
}
