/// <summary>
/// Maps a single difficulty value (0..1) onto concrete strategic-placement parameters: scoring
/// weights for base selection and fortification counts/biases. Each field is a [min@0, max@1] pair
/// lerped by difficulty, so raising difficulty smoothly shifts the enemy base toward more defensible
/// terrain, adds turrets/enemies, and makes turret placement favour chokepoints and flank denial.
/// Stage 5's LevelController will pass the difficulty per level; here it's a stub source.
/// </summary>
using UnityEngine;

namespace TankSandbox.World
{
    /// <summary>Concrete parameters resolved from a difficulty value — consumed by StrategicPlacer.</summary>
    public struct ResolvedDifficulty
    {
        public float Difficulty;
        public float DefensibilityWeight;
        public float ChokepointWeight;
        public float DistanceFromSpawnWeight;
        public float CoverWeight;
        public int TurretCount;
        public int EnemyCount;
        /// <summary>0 = naive ring around base; 1 = strongly favour chokepoints + covering the approach.</summary>
        public float FlankDenialBias;
        /// <summary>Number of extra breakable cover blocks to stamp around the base.</summary>
        public int ExtraCover;
    }

    [CreateAssetMenu(fileName = "DifficultyProfile", menuName = "Tank Sandbox/World/Difficulty Profile", order = 31)]
    public class DifficultyProfile : ScriptableObject
    {
        [Header("Base-selection weights  (x = at difficulty 0, y = at difficulty 1)")]
        public Vector2 defensibilityWeight = new Vector2(0.40f, 1.00f);
        public Vector2 chokepointWeight = new Vector2(0.20f, 0.80f);
        public Vector2 distanceFromSpawnWeight = new Vector2(0.60f, 0.50f);
        public Vector2 coverWeight = new Vector2(0.20f, 0.70f);

        [Header("Fortification  (x = at difficulty 0, y = at difficulty 1)")]
        public Vector2Int turretCount = new Vector2Int(1, 5);
        public Vector2Int enemyCount = new Vector2Int(2, 6);
        public Vector2 flankDenialBias = new Vector2(0.15f, 1.00f);
        public Vector2Int extraCover = new Vector2Int(0, 8);

        /// <summary>Resolves all parameters for a given difficulty in [0,1].</summary>
        public ResolvedDifficulty Resolve(float difficulty)
        {
            float d = Mathf.Clamp01(difficulty);
            return new ResolvedDifficulty
            {
                Difficulty = d,
                DefensibilityWeight = Mathf.Lerp(defensibilityWeight.x, defensibilityWeight.y, d),
                ChokepointWeight = Mathf.Lerp(chokepointWeight.x, chokepointWeight.y, d),
                DistanceFromSpawnWeight = Mathf.Lerp(distanceFromSpawnWeight.x, distanceFromSpawnWeight.y, d),
                CoverWeight = Mathf.Lerp(coverWeight.x, coverWeight.y, d),
                TurretCount = Mathf.RoundToInt(Mathf.Lerp(turretCount.x, turretCount.y, d)),
                EnemyCount = Mathf.RoundToInt(Mathf.Lerp(enemyCount.x, enemyCount.y, d)),
                FlankDenialBias = Mathf.Lerp(flankDenialBias.x, flankDenialBias.y, d),
                ExtraCover = Mathf.RoundToInt(Mathf.Lerp(extraCover.x, extraCover.y, d)),
            };
        }
    }
}
