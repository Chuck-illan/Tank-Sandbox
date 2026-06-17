/// <summary>
/// One campaign level: the seed + difficulty fed to MapGenerator.Generate(seed, difficulty), the
/// mission and wave schedule to run, and the par values for scoring. Difficulty is the real driver of
/// the worldgen pass's strategic placement and the wave-count scaling.
/// </summary>
using UnityEngine;
using TankSandbox.World;

namespace TankSandbox.GameFlow
{
    [CreateAssetMenu(fileName = "Level", menuName = "Tank Sandbox/GameFlow/Level Definition", order = 0)]
    public class LevelDefinition : ScriptableObject
    {
        [Header("Identity")]
        public string levelId;
        public string displayName;

        [Header("Generation")]
        public bool useRandomSeed = false;
        public int seed = 12345;
        [Range(0f, 1f)] public float difficulty = 0.3f;
        [Tooltip("Optional: force a specific biome for this level (else seed-selected).")]
        public BiomeDefinition forcedBiome;

        [Header("Mission")]
        public MissionDefinition mission;
        public WaveSchedule waveSchedule;

        [Header("Scoring par")]
        public int parScore = 1000;
        public float parTimeSeconds = 180f;

        /// <summary>Resolves the seed to use (random if flagged).</summary>
        public int ResolveSeed() => useRandomSeed ? new System.Random().Next(int.MinValue, int.MaxValue) : seed;
    }
}
