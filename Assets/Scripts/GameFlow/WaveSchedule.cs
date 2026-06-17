/// <summary>
/// Authored set of waves for a level: timed reinforcement waves plus the dedicated alert wave that
/// fires on item retrieval. Initial defenders are placed from MapData.enemySpawnPositions by the
/// WaveSpawner; the reinforcement/alert counts here add on top and are difficulty-scaled at spawn.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.GameFlow
{
    [CreateAssetMenu(fileName = "WaveSchedule", menuName = "Tank Sandbox/GameFlow/Wave Schedule", order = 2)]
    public class WaveSchedule : ScriptableObject
    {
        [Tooltip("Timed reinforcement waves triggered during the mission (kind = Reinforcement).")]
        public List<WaveDefinition> reinforcements = new List<WaveDefinition>();

        [Tooltip("The escalation wave spawned when the player retrieves the item.")]
        public WaveDefinition alertWave = new WaveDefinition { waveName = "Alert", kind = WaveKind.Alert, enemyTankCount = 4 };

        [Tooltip("Extra enemies multiplied onto counts at max difficulty (1.0).")]
        public float difficultyCountScale = 1.0f;
    }
}
