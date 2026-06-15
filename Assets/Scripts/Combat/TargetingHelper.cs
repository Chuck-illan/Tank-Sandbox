/// <summary>
/// Shared targeting maths used by BOTH EnemyAIController and TurretStructure so the aiming / line-of-
/// sight / accuracy logic lives in one place (no duplication). Line-of-sight is computed by marching
/// across WorldManager cells rather than a Physics2D ray, because the world is collider-free by Stage
/// 2/3 design — obstacle blocks exist only as tilemap data.
/// </summary>
using UnityEngine;
using TankSandbox.World;
using TankSandbox.Utilities;

namespace TankSandbox.Combat
{
    public static class TargetingHelper
    {
        /// <summary>
        /// True if nothing solid/breakable blocks the straight line between two world points. The
        /// endpoint cells are ignored so a shooter or target standing beside a wall isn't self-blocked.
        /// </summary>
        public static bool HasLineOfSight(Vector2 from, Vector2 to, float step = 0.25f)
        {
            var world = WorldManager.Instance;
            if (world == null) return true;

            Vector2 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.001f) return true;

            Vector2 dir = delta / distance;
            Vector3Int fromCell = world.WorldToCell(from);
            Vector3Int toCell = world.WorldToCell(to);

            for (float t = step; t < distance; t += step)
            {
                Vector2 sample = from + dir * t;
                Vector3Int cell = world.WorldToCell(sample);
                if (cell == fromCell || cell == toCell) continue;

                var block = world.GetBlockAt(cell);
                if (block != null && block.category != BlockCategory.Terrain)
                    return false; // solid or breakable obstacle blocks sight
            }
            return true;
        }

        /// <summary>
        /// Returns a world aim point offset from the true target by a random error angle, modelling
        /// imperfect accuracy. Pass a per-enemy error in degrees.
        /// </summary>
        public static Vector2 ApplyAimError(Vector2 fromPos, Vector2 targetPos, float errorDegrees)
        {
            Vector2 toTarget = targetPos - fromPos;
            if (errorDegrees <= 0f || toTarget.sqrMagnitude < 0.0001f) return targetPos;

            float error = Random.Range(-errorDegrees, errorDegrees);
            return fromPos + toTarget.Rotate(error);
        }

        /// <summary>True if <paramref name="aimDir"/> points within <paramref name="toleranceDeg"/> of the target.</summary>
        public static bool IsAimedAt(Vector2 fromPos, Vector2 aimDir, Vector2 targetPos, float toleranceDeg)
        {
            Vector2 toTarget = targetPos - fromPos;
            if (toTarget.sqrMagnitude < 0.0001f) return true;
            return Vector2.Angle(aimDir, toTarget) <= toleranceDeg;
        }
    }
}
