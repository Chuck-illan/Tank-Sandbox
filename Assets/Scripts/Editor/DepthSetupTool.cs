/// <summary>
/// One-click Stage 8 setup (GUID-safe, programmatic). Pure RENDERING — never touches physics, colliders,
/// movement, passability, or generation. "Grounded blocks" look: vehicles always draw above the flat wall
/// tiles (no occlusion / clipping), and depth comes from a soft drop-shadow the DepthRenderer casts onto
/// the ground south of each wall mass + the per-entity drop-shadows. The tool authors blockHeight on the
/// wall blocks (gates which cells cast a shadow), builds the shared shadow sprites, leaves the camera sort
/// at Default, keeps water on Stage 7's solid tiles, and adds a shadow + SortingGroup to the vehicle/turret/
/// item prefabs. A companion "Revert to Flat" entry restores the exact pre-Stage-8 look. Idempotent.
/// Menu: Tools > Tank Sandbox > World > Setup Stage 8 (2.5D)  /  Stage 8 - Revert to Flat.
/// </summary>
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;
using TankSandbox.World;

namespace TankSandbox.Editor
{
    public static class DepthSetupTool
    {
        private const string BlocksDir  = "Assets/ScriptableObjects/Blocks";
        private const string TilesDir   = "Assets/Art/Tiles";
        private const string SpritesDir = "Assets/Art/Sprites";
        private const string ScenePath  = "Assets/Scenes/Gameplay.unity";

        // Vehicle SortingGroup order — equals the vehicles' existing hull base order, so they layer above
        // the obstacle tilemap (1), terrain (0), and wall shadows (2). No Y-sort: plain order, vehicles
        // always on top of walls (the "grounded blocks" look). Matches the pre-Stage-8 layering on revert.
        private const int DepthSortOrder = 10;

        // ── Setup ───────────────────────────────────────────────────────────────

        [MenuItem("Tools/Tank Sandbox/World/Setup Stage 8 (2.5D)")]
        public static void SetupStage8()
        {
            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>($"{BlocksDir}/BlockRegistry.asset");
            if (registry == null) { Debug.LogError("[DepthSetup] BlockRegistry not found — run Stage 2 World setup first."); return; }
            registry.Initialize();

            // 1) Mark walls as raised (gates which cells cast a ground shadow). No geometry/sprite extrusion.
            AuthorRaised(registry, "indestructible_wall", 0.8f);
            AuthorRaised(registry, "brick_wall",          0.55f);

            // 2) Water: keep Stage 7's clean solid tiles; also undoes framed *_Depth tiles from a prior run.
            ResetWaterFlat(registry);

            // 3) Shared soft shadow sprites: entity ellipse + wall south drop-shadow (wired in PatchScene).
            var shadowSprite = MakeShadowSprite();
            MakeWallShadowSprite();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4) Prefabs FIRST (drop-shadow child + SortingGroup), before any scene open/save so the
            //    scene operations can't interrupt the prefab edits.
            AddDepthToPrefab("Assets/Prefabs/PlayerTank.prefab",      shadowSprite, sortingGroup: true,  shadowOrder: 5);
            AddDepthToPrefab("Assets/Prefabs/EnemyTank.prefab",       shadowSprite, sortingGroup: true,  shadowOrder: 5);
            AddDepthToPrefab("Assets/Prefabs/TurretStructure.prefab", shadowSprite, sortingGroup: true,  shadowOrder: 5);
            AddDepthToPrefab("Assets/Resources/ObjectiveItem.prefab", shadowSprite, sortingGroup: false, shadowOrder: 9);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 5) Scene last: camera sort + DepthRenderer + obstacle renderer on.
            PatchScene(enable: true);

            Debug.Log("[DepthSetup] Stage 8 (2.5D) complete. Walls extrude up as feet-sorted sprites (vehicles in " +
                      "front draw over them, vehicles behind are occluded), entities cast shadows, camera Y-sorts. " +
                      "Use 'Stage 8 - Revert to Flat' to undo. Simulation untouched (collision footprints still 1 cell).");
        }

        [MenuItem("Tools/Tank Sandbox/World/Stage 8 - Revert to Flat")]
        public static void RevertToFlat()
        {
            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>($"{BlocksDir}/BlockRegistry.asset");
            if (registry != null) { registry.Initialize(); ResetWaterFlat(registry); }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            PatchScene(enable: false);
            Debug.Log("[DepthSetup] Reverted to flat. Elevation sprites hidden, camera sort default, entity shadows " +
                      "off. Block heights/sprites are kept (re-run Setup to restore the 2.5D look).");
        }

        // ── Block authoring ──────────────────────────────────────────────────────

        private static void AuthorRaised(BlockRegistry registry, string blockId, float height)
        {
            var block = registry.GetBlock(blockId);
            if (block == null) { Debug.LogWarning($"[DepthSetup] Block '{blockId}' not found — skipped."); return; }
            block.blockHeight = height; // >0 => this block casts a ground shadow (visual only)
            EditorUtility.SetDirty(block);
        }

        /// <summary>
        /// Water keeps Stage 7's clean solid tiles (deep dark, shallow light) — the recess reads from the
        /// dark deep core surrounded by the lighter shallow margin (distance-to-shore), with NO per-cell
        /// framing. Resetting here also undoes the framed *_Depth tiles from an earlier Stage 8 attempt.
        /// </summary>
        private static void ResetWaterFlat(BlockRegistry registry)
        {
            SetBlockTile(registry, "water",         AssetDatabase.LoadAssetAtPath<TileBase>($"{TilesDir}/Tile_WaterDeep.asset"));
            SetBlockTile(registry, "water_shallow", AssetDatabase.LoadAssetAtPath<TileBase>($"{TilesDir}/Tile_WaterShallow.asset"));
        }

        private static void SetBlockTile(BlockRegistry registry, string blockId, TileBase tile)
        {
            var block = registry.GetBlock(blockId);
            if (block != null && tile != null) { block.tile = tile; EditorUtility.SetDirty(block); }
        }

        // ── Scene patch ──────────────────────────────────────────────────────────

        private static void PatchScene(bool enable)
        {
            if (!File.Exists(ScenePath)) { Debug.LogWarning($"[DepthSetup] {ScenePath} not found."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(ScenePath);

            var grid = GameObject.Find("Grid");
            if (grid != null)
            {
                // Clear any leftover Elevation tilemap from an earlier tile-based attempt.
                if (grid.transform.Find("Elevation")?.GetComponent<Tilemap>() is Tilemap oldElev)
                    oldElev.ClearAllTiles();

                // Walls render via the Obstacle tilemap now — make sure its renderer is ON. (An earlier
                // version disabled it, which left walls black; this restores them in setup AND revert.)
                if (grid.transform.Find("Obstacles")?.GetComponent<TilemapRenderer>() is TilemapRenderer obstacleRenderer)
                    obstacleRenderer.enabled = true;
            }

            // Camera transparency sort (the only camera-side change; projection stays orthographic).
            var cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.transparencySortMode = enable ? TransparencySortMode.CustomAxis : TransparencySortMode.Default;
                cam.transparencySortAxis = enable ? new Vector3(0f, 1f, 0f) : new Vector3(0f, 0f, 1f);
                EditorUtility.SetDirty(cam);
            }

            // DepthRenderer on WorldSystems (pools the wall ground-shadows at runtime).
            var systems = GameObject.Find("WorldSystems");
            if (systems != null)
            {
                var depth = systems.GetComponent<DepthRenderer>();
                if (depth == null) depth = systems.AddComponent<DepthRenderer>();
                Wire(depth, "_worldManager", systems.GetComponent<WorldManager>());
                Wire(depth, "_camera", cam);
                Wire(depth, "_wallShadowSprite", AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesDir}/Wall_Shadow.png"));
                SetBool(depth, "_elevationEnabled", enable);
            }
            else Debug.LogWarning("[DepthSetup] WorldSystems not found — DepthRenderer not added.");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[DepthSetup] Scene patched (elevation {(enable ? "ON" : "OFF")}).");
        }

        // ── Prefab patch ─────────────────────────────────────────────────────────

        private static void AddDepthToPrefab(string path, Sprite shadowSprite, bool sortingGroup, int shadowOrder)
        {
            if (!File.Exists(path)) { Debug.LogWarning($"[DepthSetup] Prefab not found: {path} — skipped."); return; }
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                // Vehicles: whole entity sorts as one unit (preserves turret-above-hull internally) at
                // DepthSortOrder, which sits above the flat wall tiles + wall shadows — so vehicles never clip.
                if (sortingGroup)
                {
                    // NOTE: '??' bypasses Unity's overloaded == (fake-null), so use an explicit check.
                    var sg = root.GetComponent<SortingGroup>();
                    if (sg == null) sg = root.AddComponent<SortingGroup>();
                    sg.sortingOrder = DepthSortOrder;
                }

                if (root.transform.Find("Shadow") == null)
                {
                    var shadow = new GameObject("Shadow");
                    shadow.transform.SetParent(root.transform);
                    shadow.transform.localPosition = new Vector3(0f, -0.12f, 0f);
                    var sr = shadow.AddComponent<SpriteRenderer>();
                    sr.sprite = shadowSprite;
                    sr.color = new Color(0f, 0f, 0f, 0.35f);
                    sr.sortingOrder = shadowOrder; // below the hull, above ground
                    shadow.AddComponent<EntityShadow>();
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ── Sprite generation ──────────────────────────────────────────────────────

        /// <summary>
        /// Soft wall drop-shadow: darkest at the top (touching the wall's south edge), fading out downward
        /// (south) and at the sides. Pivot top-centre, so placed at a cell's south edge it hangs onto the
        /// ground south of the wall. Drawn below vehicles — pure depth cue, never overlaps/occludes a tank.
        /// </summary>
        private static Sprite MakeWallShadowSprite()
        {
            const int w = 18, h = 12;
            float cx = (w - 1) * 0.5f;
            return BuildSprite("Wall_Shadow", w, h, new Vector2(0.5f, 1f), 16f, FilterMode.Bilinear, (x, y) =>
            {
                float down = 1f - (float)y / (h - 1);              // 0 at top (near wall) .. 1 at bottom
                float vertical = Mathf.Clamp01(1f - down);          // strongest at top
                float horizontal = Mathf.Clamp01(1f - Mathf.Abs(x - cx) / (cx + 1f));
                return new Color(0f, 0f, 0f, 0.38f * vertical * horizontal);
            });
        }

        private static Sprite MakeShadowSprite()
        {
            const int w = 40, h = 24;
            return BuildSprite("Shadow_Ellipse", w, h, new Vector2(0.5f, 0.5f), 32f, FilterMode.Bilinear, (x, y) =>
            {
                float nx = (x - (w - 1) * 0.5f) / (w * 0.5f);
                float ny = (y - (h - 1) * 0.5f) / (h * 0.5f);
                float d = nx * nx + ny * ny;
                return new Color(0f, 0f, 0f, d <= 1f ? Mathf.Lerp(1f, 0f, d) : 0f); // soft ellipse
            });
        }

        /// <summary>Writes a PNG sprite asset with a custom pivot. Idempotent (overwrites in place).</summary>
        private static Sprite BuildSprite(string name, int w, int h, Vector2 pivot, float ppu,
            FilterMode filter, System.Func<int, int, Color> painter)
        {
            if (!AssetDatabase.IsValidFolder(SpritesDir)) AssetDatabase.CreateFolder("Assets/Art", "Sprites");
            string path = $"{SpritesDir}/{name}.png";

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, painter(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = ppu;
            importer.filterMode = filter;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaIsTransparency = true;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // ── Shared helpers ─────────────────────────────────────────────────────────

        private static void Wire(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) { p.objectReferenceValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
            else Debug.LogWarning($"[DepthSetup] Field '{field}' not found on {target.GetType().Name}.");
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field);
            if (p != null) { p.boolValue = value; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
    }
}
#endif
