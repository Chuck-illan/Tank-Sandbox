/// <summary>
/// The ordered campaign — a list of LevelDefinitions with rising difficulty. LevelController walks this
/// using the persisted currentLevel index.
/// </summary>
using System.Collections.Generic;
using UnityEngine;

namespace TankSandbox.GameFlow
{
    [CreateAssetMenu(fileName = "LevelSequence", menuName = "Tank Sandbox/GameFlow/Level Sequence", order = 3)]
    public class LevelSequence : ScriptableObject
    {
        public List<LevelDefinition> levels = new List<LevelDefinition>();

        public int Count => levels != null ? levels.Count : 0;

        public LevelDefinition GetLevel(int index)
            => (levels != null && index >= 0 && index < levels.Count) ? levels[index] : null;

        public bool HasNext(int index) => index + 1 < Count;
    }
}
