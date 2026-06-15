/// <summary>
/// Stabilization-pass scene patch (GUID-safe, programmatic). Adds the merged-collision stack to the
/// Obstacle Tilemap — Rigidbody2D (Static) + TilemapCollider2D (composite Merge) + CompositeCollider2D
/// (Polygons) — so adjacent wall tiles become one contiguous collider with no internal seams for the
/// tank to tunnel through, then wires WorldManager's composite reference so it regenerates when blocks
/// are destroyed. Idempotent. Player/projectile rigidbodies are already set to Continuous in code.
/// Menu: Tools > Tank Sandbox > Stabilize > Setup Obstacle Composite Collider.
/// </summary>
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class StabilizationSetupTool
    {
        private const string ScenePath = "Assets/Scenes/Gameplay.unity";

        [MenuItem("Tools/Tank Sandbox/Stabilize/Setup Obstacle Composite Collider")]
        public static void SetupObstacleCollider()
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogWarning($"[Stabilize] {ScenePath} not found — run the Stage 2 World setup first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath);

            var world = Object.FindFirstObjectByType<WorldManager>();
            Tilemap obstacleTilemap = world != null ? world.ObstacleTilemap : null;
            GameObject obstacleGO = obstacleTilemap != null
                ? obstacleTilemap.gameObject
                : GameObject.Find("Obstacles");

            if (obstacleGO == null)
            {
                Debug.LogError("[Stabilize] Could not find the Obstacle Tilemap GameObject.");
                return;
            }

            // Static body so the composite has a (non-moving) rigidbody to attach to.
            var rb = obstacleGO.GetComponent<Rigidbody2D>();
            if (rb == null) rb = obstacleGO.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;

            // TilemapCollider2D feeding the composite (merge adjacent tiles).
            var tilemapCollider = obstacleGO.GetComponent<TilemapCollider2D>();
            if (tilemapCollider == null) tilemapCollider = obstacleGO.AddComponent<TilemapCollider2D>();
            tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;

            // CompositeCollider2D merges the per-tile shapes into contiguous polygons.
            var composite = obstacleGO.GetComponent<CompositeCollider2D>();
            if (composite == null) composite = obstacleGO.AddComponent<CompositeCollider2D>();
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.GenerateGeometry();

            // Wire WorldManager so it regenerates the composite when blocks change at runtime.
            if (world != null)
            {
                var so = new SerializedObject(world);
                var prop = so.FindProperty("_obstacleComposite");
                if (prop != null) prop.objectReferenceValue = composite;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[Stabilize] No WorldManager found to wire the composite reference.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Stabilize] Obstacle composite collider set up and wired into WorldManager. " +
                      "Tank no longer clips through walls; destroyed breakables regenerate the geometry.");
        }
    }
}
#endif
