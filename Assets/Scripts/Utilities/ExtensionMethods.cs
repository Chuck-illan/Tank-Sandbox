/// <summary>
/// Grab-bag of extension methods for common Unity types (Vector2, Transform, etc.).
/// Add helpers here as gameplay systems need them — keeps call sites clean.
/// </summary>
using UnityEngine;

namespace TankSandbox.Utilities
{
    public static class ExtensionMethods
    {
        // ── Vector2 ──────────────────────────────────────────────────────────

        /// <summary>Returns a copy of the vector with its X component replaced.</summary>
        public static Vector2 WithX(this Vector2 v, float x) => new Vector2(x, v.y);

        /// <summary>Returns a copy of the vector with its Y component replaced.</summary>
        public static Vector2 WithY(this Vector2 v, float y) => new Vector2(v.x, y);

        /// <summary>Returns the vector rotated by <paramref name="degrees"/> around the Z axis.</summary>
        public static Vector2 Rotate(this Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(rad);
            float cos = Mathf.Cos(rad);
            return new Vector2(cos * v.x - sin * v.y, sin * v.x + cos * v.y);
        }

        /// <summary>Returns the angle in degrees this vector points toward.</summary>
        public static float ToAngle(this Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

        // ── Transform ────────────────────────────────────────────────────────

        /// <summary>Destroys all immediate children of this transform.</summary>
        public static void DestroyChildren(this Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
                Object.Destroy(t.GetChild(i).gameObject);
        }

        /// <summary>Sets only the X position in world space.</summary>
        public static void SetPositionX(this Transform t, float x)
        {
            var p = t.position;
            t.position = new Vector3(x, p.y, p.z);
        }

        /// <summary>Sets only the Y position in world space.</summary>
        public static void SetPositionY(this Transform t, float y)
        {
            var p = t.position;
            t.position = new Vector3(p.x, y, p.z);
        }

        // ── float ─────────────────────────────────────────────────────────────

        /// <summary>Remaps a value from one range to another.</summary>
        public static float Remap(this float value, float fromMin, float fromMax, float toMin, float toMax)
        {
            return toMin + (value - fromMin) / (fromMax - fromMin) * (toMax - toMin);
        }
    }
}
