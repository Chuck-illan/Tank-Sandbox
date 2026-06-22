# World System — Architecture & Expansion Roadmap

> **Status: pre-flight design doc for Stages 6–10.** This is the schema-of-record that
> `TankSandbox_Stages_6-9_Prompt.md` gates on — Stage 6 gameplay code does not start until the
> schema below is approved. It records how the world / movement / combat systems work *today*
> (as of `v0.5-alpha`) and the agreed design for the upcoming stages. No simulation code has
> changed yet.
>
> Read alongside the top-level [README](../README.md) and [architecture.svg](architecture.svg).

---

## 1. How the world works today

The world is a **2D Unity Tilemap** simulation. `WorldManager` is the single authority and owns
two `Tilemap` layers plus parallel data dictionaries; every other system goes through its public
API rather than touching tilemaps directly.

```
WorldManager (Singleton)
├── _terrainTilemap        walkable ground (grass / mud / sand / water)
├── _obstacleTilemap       solid + breakable obstacles  ── CompositeCollider2D (real physics)
├── _cellToBlockId         Dictionary<Vector3Int,string>   what block is in each cell
└── _blockHealth           Dictionary<Vector3Int,float>    per-cell breakable HP (cheap, no GameObjects)
```

### Block data model

All blocks are `ScriptableObject` assets looked up at runtime by `blockId` via `BlockRegistry`.

| Type | Class | Layer | Notes |
|---|---|---|---|
| Solid | `BlockDefinition` (`BlockCategory.Solid`) | obstacle | indestructible wall, has a collider |
| Breakable | `BreakableBlockDefinition` | obstacle | `maxHealth`, optional `replacementOnDestroy`, VFX |
| Terrain | `TerrainBlockDefinition` | terrain | walkable; carries a `TerrainEffectData` |

### The cross-system seams (contracts — extend additively, never change)

- `WorldManager.GetTerrainAt(Vector2) → TerrainEffectData` — movement reads this every physics step.
- `WorldManager.IsPassable(Vector2) → bool` — conservative ground-vehicle default; AI side-probes
  and generation use it. **Stays untouched.**
- `WorldManager.DamageBlock(Vector3Int, float)` — combat routes block damage here.
- `WorldManager.GetBlockAt(Vector3Int) → BlockDefinition`, `PlaceBlock`, coordinate conversion.
- `MapData` field set, `MapGeneratedEvent`, the turret `FireMount` transform, `HealthSystem`,
  `IDamageable.TakeDamage`.
- **`TerrainEffectData`'s field set** (`speedMultiplier`, `accelerationMultiplier`,
  `turnRateMultiplier`, `tractionMultiplier`, `isImpassableToGround`) is a declared seam.
  **Add new terrain *blocks* (assets), not new fields.**

### How movement, terrain, and collision interact

- **Obstacles** (solid/breakable) are real physics — the obstacle tilemap's `CompositeCollider2D`
  blocks tanks. `WorldManager` rebuilds the composite (batched, once per physics step) on changes.
- **Impassable terrain** (deep water) has **no collider**. `TankHullController.SlideAlongImpassableTerrain`
  enforces it by *probing* `GetTerrainAt` ahead of the hull and stripping only the velocity component
  heading into the water, so the tank slides along the edge and can always reverse out.
- **Movement modifiers** (speed/accel/turn/traction) come from the current cell's `TerrainEffectData`,
  sampled by `TerrainEffector` each `FixedUpdate` and consumed by `TankHullController`.

### How combat works today

- `WeaponDefinition` (cadence, spread, recoil, projectile ref) + `ProjectileDefinition` (ballistics,
  type, target filter) are both ScriptableObjects, shared by player, enemy tanks, and turrets.
- `Projectile` is **pooled** (never Instantiated per shot). It sets its velocity once at launch and
  flies straight. Wall hits = cell sampling against `WorldManager`; entity hits = `Physics2D` triggers
  → `IDamageable.TakeDamage`. Faction + owner checks prevent self-/friendly-fire.
- `ProjectileType` enum is currently `{ Direct, Piercing, Explosive }`.
- **Enemy turrets are already fully data-driven** — `TurretStructure` arms itself from a
  `WeaponDefinition`, so giving turrets different guns is an *authoring* task, not a code task.

---

## 2. Agreed schema (locked before Stage 6 code)

These are the data shapes the staged work below builds on. Locomotion style and water capability are
**independent axes** — the APC is *tracked AND amphibious*, so amphibiousness is a capability flag,
not a locomotion type.

### 2.1 `VehicleCapabilities` (`[Serializable]` payload)

```csharp
public enum Locomotion { Tracked, Wheeled }

[Serializable]
public class VehicleCapabilities
{
    public Locomotion locomotion = Locomotion.Tracked;
    public bool canTraverseShallowWater = true;    // everyone crosses shallow by default
    public bool canTraverseDeepWater    = false;   // APC sets this true

    // Multiplies the tile's base TerrainEffectData — keeps TerrainEffectData unchanged.
    // e.g. Wheeled: grass 1.1×, mud 0.6×, shallow water 0.5×.
    public TerrainModifierTable terrainModifiers;
}
```

### 2.2 `VehicleDefinition` (ScriptableObject — the single "selection unit")

`menuName "Tank Sandbox/Entities/Vehicle Definition"`. Bundles existing assets + capabilities + visuals:

```csharp
public string vehicleId, displayName;
public TankStats stats;                 // existing — health / speed / turn / traction
public WeaponDefinition weapon;          // existing — its armament
public VehicleCapabilities capabilities; // §2.1
// Visual profile for Stages 8–9: hull/turret sprites + a locomotion-visual hint
// (track vs wheel) consumed by the Stage 9 LocomotionAnimator.
public VehicleVisualProfile visuals;
```

### 2.3 `VehicleCatalog` (ScriptableObject)

An ordered `List<VehicleDefinition>` the selection UI reads.

### 2.4 Passability seam — additive overload

```csharp
// NEW — "who is asking?"
bool IsPassable(Vector2 pos, VehicleCapabilities caps);
//   shallow water → passable if caps.canTraverseShallowWater
//   deep water    → passable if caps.canTraverseDeepWater
//   everything else → unchanged
```
The existing `IsPassable(Vector2)` is **kept verbatim** as the conservative ground default (AI +
generation). Hull controllers (`TankHullController`, `EnemyHullDriver`) gain a reference to the active
`VehicleCapabilities` and consult it in `SlideAlongImpassableTerrain`; **with no capabilities set,
behaviour equals today's.**

### 2.5 `BlockDefinition` 2.5D fields (additive)

```csharp
[Header("2.5D (rendering only — Stage 8)")]
public float blockHeight = 0f;                 // 0 = flat (default); >0 = raised → casts a ground shadow
public BlockVisualProfile visualProfile = new BlockVisualProfile();  // reserved cosmetic tints
```
Rendering reads these; the simulation ignores them entirely (passability/collision/generation never read
`blockHeight`, `visualProfile`, or tile colour). Existing assets default to flat and render unchanged.
**As built in Stage 8 (see §9):** the final look keeps walls flat with vehicles always on top; `blockHeight`
is just the gate for "this block casts a south drop-shadow", and `BlockVisualProfile` is reserved cosmetic
tints (its own `[Serializable]`, not the vehicle one).

### 2.6 Track-mark decals (Stage 9)

Pooled, terrain-gated. A `TrackMarkEmitter` spawns decals at the rear contact points **only when the
current tile is mud or grass** (gate by block id/category via `WorldManager.GetBlockAt`, never by
colour), drawn from the existing `ObjectPool<T>` with a capped live count and time-based fade. Tracked
vehicles leave a paired tread ribbon; wheeled leave two thin lines. Marks sort above terrain, below
vehicles (respecting the Stage 8 sorting scheme).

### 2.7 `SurfaceTier` (Stage 7 schema refinement)

```csharp
public enum SurfaceTier { Land, ShallowWater, DeepWater }   // on TerrainBlockDefinition (additive)
[Header("Surface")] public SurfaceTier surfaceTier = SurfaceTier.Land;
```

The **single source of truth for tier-based passability** — `WorldManager.IsPassable(pos, caps)` resolves
ShallowWater against `canTraverseShallowWater` and DeepWater against `canTraverseDeepWater`; Land defers to
the block's own `isPassable`. Never inferred from colour and never re-read from the frozen
`TerrainEffectData` by gameplay code. Existing terrain assets default to `Land` and are unchanged. Also
pre-pays for the Stage 11 boat surface. `BiomeDefinition` gains an additive `BlockDefinition
shallowWaterBlock` (the ring block); the existing `waterBlock` is the **deep** block, and a null
`shallowWaterBlock` falls back to all-deep (v0.6 behaviour).

---

## 3. Stage roadmap

| Stage | Theme | Depends on | Headline risk |
|---|---|---|---|
| **6** | Vehicle system + per-vehicle capability seam | this doc | Passability seam must stay backward-compatible |
| **7** | Shallow / deep water tiers | Stage 6 | Generator determinism; amphibious override |
| **8** | 2.5D height rendering | (sequence after 7) | Must not touch physics/collision |
| **9** | Locomotion visuals: animated tracks/wheels + track-mark decals | Stages 6 & 8 | GC / draw-call cost; must pool |
| **10** | Guided / varied weapons (ATGM, auto-cannon, turret gun variety) | Stage 6 | New projectile-steering behaviour |

**Order rationale:** Stage 6 is the gating schema — APC-only deep-water crossing (7) and per-vehicle
track visuals (9) both need the vehicle/capability model first. 2.5D (8) is a pure rendering layer that
slots in once the simulation features are stable and gives the Stage 9 decals a finished world to sit
on. **Weapons behaviour (10) is deferred** — see §4.

### Per-stage summary

- **Stage 6 — Vehicle system.** `VehicleCapabilities`, `VehicleDefinition`, `VehicleCatalog`, the
  `IsPassable(pos, caps)` overload, hull controllers consulting capabilities, a `VehicleSelectPanel`
  (publishing `VehicleSelectedEvent`), and a `PlayerSpawner` driven by the chosen `VehicleDefinition`.
  Three starter vehicles: **Tank** (tracked, no water), **Wheeled ATGM** (wheeled, shallow-only),
  **APC** (tracked + amphibious). *No water tiers yet — this stage just makes "who is asking?" real.*
- **Stage 7 — Water tiers.** Two `TerrainBlockDefinition` assets: **ShallowWater** (light blue,
  `isImpassableToGround=false`, ~0.5× speed / ~0.6× traction, gated by `canTraverseShallowWater`) and
  **DeepWater** (dark blue, `isImpassableToGround=true`, gated by `canTraverseDeepWater`). Generator
  emits a deterministic shallow-water ring around every deep body; the clearance-aware flood-fill
  treats deep water as blocking for the default ground capability so a non-amphibious path is still
  guaranteed.
- **Stage 8 — 2.5D rendering.** Additive `blockHeight`/visual profile on `BlockDefinition`; a
  height-rendered tile/renderer (raised walls, recessed water); matching drop shadows + elevation on
  vehicles/projectiles/items; depth cue distinguishing shallow vs deep water. **No new
  `Physics2D`/colliders/rigidbodies.** Must be revertible to the flat v0.5 look.
- **Stage 9 — Locomotion visuals.** A `LocomotionAnimator` scrolling tracks (Tracked) or rotating
  wheels (Wheeled) proportional to hull velocity; the pooled, terrain-gated `TrackMarkEmitter` (§2.6).

---

## 4. Deferred — Stage 10: guided / varied weapons

> **Scope note (decided 2026-06-17):** the **guided ATGM projectile** is moved *out* of the vehicle
> stage and deferred to its own weapons stage. Stage 6 ships the **Wheeled ATGM vehicle** armed with a
> placeholder straight-fire `WeaponDefinition`; the cursor/wire-guided behaviour lands in Stage 10.
> This keeps Stages 6–9 about world/vehicle/visual systems and isolates the only genuinely new
> *combat* code.

Stage 10 covers the weapon behaviours the vehicle classes imply:

1. **Guided ATGM missile** — the real new code. Add `ProjectileType.Guided` + a `turnRate`
   (degrees/sec) field on `ProjectileDefinition`. The projectile reads the firer's live aim/cursor each
   `FixedUpdate` and steers toward it (turn-rate-limited for the wire-guided feel). `Launch` gains a
   guidance hook so `WeaponController` supplies the live aim target. Pooling, faction, and hit logic
   unchanged.
2. **APC auto-cannon** — authoring only: a `WeaponDefinition` with high `fireRate`, lower `damage`.
3. **Varied enemy turret guns** — authoring only: assign different `WeaponDefinition` assets to turret
   prefabs/stats. Already supported by the data-driven `TurretStructure`.

When Stage 10 is scheduled it should follow the same per-stage convention (idempotent Editor tool,
additive seams, tag + README row).

---

## 5. Cross-cutting bar (every stage)

- New cross-system communication goes through the **EventBus**; new tunable data lives in
  **ScriptableObjects**.
- The stage's **Editor setup tool is idempotent** (safe to re-run) and **GUID-safe** (builds
  assets/wiring programmatically) under `Tools → Tank Sandbox → …`.
- **No stable seam signature changed** — all additions are additive and default to current behaviour.
- Every new script carries an XML-doc `<summary>` header.
- `README.md` build-history table updated; the stage is tagged (`v0.6-…` … `v0.10-…`).
- Any schema choice made during a stage is recorded back into this document.

---

## 6. As-built decisions — Stage 6 (`v0.6-vehicles`)

Schema details finalised while implementing the vehicle system. These extend §2 without changing it.

- **`TerrainModifierTable` keying + composition.** Keyed by terrain `blockId` (a `List<Entry>`, each entry
  carrying the four movement multipliers — speed / accel / turn / traction). `Compose(blockId, baseEffect)`
  returns the *same* base instance when no entry matches (identity — the Stage 6 case for every terrain),
  and a **new** `TerrainEffectData` when one does, so the shared instance handed out by `GetTerrainAt` is
  never mutated. `isImpassableToGround` is copied through untouched — passability is a capability decision,
  not a multiplier. Lives on `VehicleCapabilities.terrainModifiers`; consumed by `TerrainEffector` each
  `FixedUpdate`. Empty table ⇒ behaviour identical to v0.5.
- **Runtime configuration entry points** (the spawner drives these; serialized `_stats` stays the prefab
  fallback so an un-configured spawn still works):
  - `TankHullController.Configure(TankStats, VehicleCapabilities)` and the identical
    `EnemyHullDriver.Configure(...)` — swap stats + set capabilities. Null caps ⇒ today's ground default.
  - `TurretController.SetStats(TankStats)` — drives turret turn rate.
  - `TerrainEffector.SetModifierTable(TerrainModifierTable)`.
  - `PlayerTank.Configure(TankStats)` — sets stats and re-initialises `HealthSystem` to the new max.
  - All orchestrated by `PlayerVehicleConfigurator.Apply(VehicleDefinition)` on the player prefab.
- **Passability overload behaviour this stage.** `IsPassable(pos, caps)`: impassable-to-ground terrain
  (deep water) is passable iff `caps.canTraverseDeepWater`; everything else defers to the existing logic.
  `caps == null` returns exactly the base result. **`canTraverseShallowWater` is a no-op in Stage 6** —
  there is no shallow tier to gate yet; Stage 7 adds the `ShallowWater` terrain that this flag will gate.
- **Hull water-edge slide.** Both hull controllers lift the impassable-terrain slide constraint entirely
  for amphibious vehicles (`canTraverseDeepWater`), so the APC drives across water freely; all other /
  un-configured vehicles keep the v0.5 slide-and-never-jam behaviour verbatim.
- **Selection flow.** `VehicleSelectPanel` builds one button per `VehicleCatalog` entry at runtime (so a
  4th vehicle needs no UI code), shown while `MissionPhase == Briefing`. Picking publishes
  `VehicleSelectedEvent { VehicleDefinition }`; `PlayerSpawner` re-applies it to the **live** player while
  time is frozen (no respawn — the camera target stays valid). Each mission **re-defaults** to
  `VehicleCatalog.vehicles[0]` at spawn, and the picker resets its highlight to that default, so spawned
  vehicle and highlight always agree at mission start.
- **Placeholder weapons reuse existing projectiles.** The ATGM (straight-fire) and APC auto-cannon
  `WeaponDefinition`s reference the existing `Shell_Standard` / `Bullet_Light` projectiles — `ProjectilePool`
  creates pools on demand, so no pool/prewarm changes were needed. Guided ATGM behaviour remains Stage 10.
- **Catalog location.** `VehicleCatalog` is saved to `Assets/Resources/VehicleCatalog.asset` and wired into
  the scene; `PlayerSpawner` and `VehicleSelectPanel` both fall back to `Resources.Load` if the scene
  reference is missing (same resilience pattern as the Stage 5 campaign asset).

> **Known limitation carried into Stage 7.** The amphibious APC can now *enter* impassable water (the
> hull slide constraint is lifted for `canTraverseDeepWater`), but the current single `Water` tile has
> `speedMultiplier = 0`, so the APC stalls once inside and cannot drive out. This is expected: Stage 6
> only makes "who is asking?" real and ships no water movement values. **Stage 7 fixes it** by splitting
> water into ShallowWater / DeepWater tiers with non-zero amphibious speed (and the APC's
> `terrainModifiers` entry for deep water). Until then, keep the APC out of water.

---

## 7. As-built decisions — Stage 7 (`v0.7-water`)

- **`SurfaceTier` is the tier authority** (see §2.7). `WorldManager.IsPassable(pos, caps)` switches on it;
  the parameterless `IsPassable(Vector2)` is **unchanged** (DeepWater `isImpassableToGround` ⇒ false,
  ShallowWater passable ⇒ true) so it remains the conservative ground default for AI + generation.
- **Two tiers, existing water reused.** Rather than create a separate DeepWater asset and orphan the old
  one, the Stage 7 tool **upgrades the existing `water` block in place** into DeepWater (dark tile,
  `surfaceTier = DeepWater`) — so every biome's `waterBlock` reference and every seed's water *extent*
  stay identical — and creates a new **ShallowWater** asset (`blockId water_shallow`, light tile,
  `speedMultiplier 0.5`, `tractionMultiplier 0.6`). Both registered in the `BlockRegistry`.
- **Deep water gets a non-zero amphibious crawl** (`speedMultiplier 0.35`, `tractionMultiplier 0.5`,
  still `isImpassableToGround = true`). Only amphibious vehicles ever experience it (ground vehicles are
  blocked from entering), so this is what makes "APC crosses deep water" actually work and resolves the
  Stage 6 known limitation; it also lets the slide safety valve drive a mis-placed ground vehicle out.
- **Hull slide is now tier-aware via the seam.** Both hull controllers' `SlideAlongImpassableTerrain`
  probe neighbours with `!WorldManager.IsPassable(neighbour, _capabilities)` instead of a hardcoded
  `isImpassableToGround` read, and the self-safety check is `!IsPassable(pos, _capabilities)`. The Stage 6
  amphibious early-out is gone — it's subsumed (an amphibious vehicle finds all water neighbours passable,
  so no normal is built). Null/land-only caps ⇒ deep blocks, shallow passes ⇒ matches v0.6. Obstacles
  don't enter the slide in practice (the composite collider keeps the hull beyond probe range).
- **Generator: zero-RNG shallow/deep split.** `ClassifyWaterBlock` (in `ApplyWaterAndObstacles`) re-types
  each already-water cell as a pure post-process on the finished water/obstacle masks: a water cell
  touching any non-water 4-neighbour (incl. map edge / obstacle-overridden cell) → shallow ring, else →
  deep interior. **No `rng` calls in this pass**, so every existing `seed + difficulty` keeps an identical
  land + obstacle layout; only the water cells' tier changes (and shallow cells flip to passable, which is
  the intended gameplay change). Null `shallowWaterBlock` ⇒ all-deep fallback.
- **Path guarantee holds without new code.** Classification runs before `RecomputePassable` +
  `EnsureConnectivity`, so DeepWater (impassable) is routed around / corridor-carved and ShallowWater
  (passable, costed) may be pathed through — the existing non-amphibious guarantee already re-validates
  against the new passability.
- **`waterAmount` deliberately NOT bumped.** To honour the determinism criterion (same extent as v0.6),
  the tool leaves biome `waterAmount` untouched; Wetlands (0.35) shows tiered water clearly for testing.

---

## 8. As-built decisions — Stage 7.1 water fix (`v0.7.1-water-fix`)

A corrective revision (lands before Stage 8). Three design changes; **supersedes parts of §7**.

- **Depth by distance-to-shore (replaces the 1-cell ring).** `ComputeShoreDistance` is a multi-source BFS
  distance transform over the finished water mask (sources = every non-water cell). A water cell is
  ShallowWater when its shore distance ≤ `shallowMarginCells` (new on `MapGenerationConfig`, default 2;
  per-biome `BiomeDefinition.shallowMarginOverride`), DeepWater beyond. Result: small puddles are entirely
  shallow/passable; large bodies get deep cores with shallow margins that scale with body size. Still a
  **pure, zero-RNG post-process** on the mask — reproducible from the seed.
- **Lakelands biome + passable puddles elsewhere.** A new water-dominant biome (`waterAmount 0.5`,
  `caIterationsOverride 6`) generating deep-cored lakes with shallow margins and land islands; registered
  in `MapGenerationConfig.biomes`. Land biomes get **low** `waterAmount` (Wetlands 0.15 / Desert 0.05 /
  Badlands 0.10) so their water stays small → all-shallow → no impassable deep blobs. **Determinism
  trade-off accepted:** adding a candidate biome reshuffles the seed→biome pick and the tuned amounts
  change extents, so maps differ from `v0.7`; determinism holds going forward. Use `forcedBiome` to test
  a specific biome; Stage 13 can pin biomes per level. (This reverses §7's "don't bump waterAmount".)
- **Drown instead of wall.** Deep water is no longer blocked in the hull slide — `SlideAlongImpassableTerrain`
  is **removed from both hull controllers**, so a non-amphibious vehicle physically drives into deep water.
  A capability-gated `DrowningHazard` (on the player + enemy prefabs) then runs: over DeepWater with
  `!canTraverseDeepWater`, it cuts control + weapons, plays a sink cue (scale-down + tint), and after
  `drownSeconds` (≈0.9s) routes a lethal hit through the existing `HealthSystem` death seam (player →
  mission fail, enemy → `EnemyDestroyedEvent` + pool return). Reversing onto passable ground before the
  timer cancels and recovers. Amphibious vehicles and shallow water never drown. Publishes
  `VehicleDrowningEvent` / `VehicleDrownedEvent`. The check is capability-driven (tier-not-traversable ⇒
  hazard) so **Stage 11 boats invert it** (land/shallow becomes their hazard) with no new mechanism.
- **Decoupling: physical entry vs. pathing.** `IsPassable(pos, caps)` still reports DeepWater as not
  passable for non-amphibious caps, so generation's path guarantee routes the spawn→objective→extraction
  corridor around deep water and `EnemyHullDriver.AvoidObstacles` keeps enemies from pathing in (if shoved
  in by recoil/collision they drown — acceptable emergent behaviour). `IsPassable(Vector2)` unchanged.
- **Hull `Configure(stats, caps)` keeps its signature** but no longer stores caps (water behaviour moved
  to `DrowningHazard`); the param is retained so the Stage 6 call site is untouched. `PlayerVehicleConfigurator`
  now also calls `DrowningHazard.Configure(capabilities)`.

---

## 9. As-built decisions — Stage 8 2.5D depth (`v0.8-depth`)

**Rendering only.** No `Physics2D`, colliders, rigidbodies, movement, passability, or generation changed;
every collider footprint stays 1 cell and the obstacle `CompositeCollider2D` is untouched.

- **Schema (§2.5):** `BlockDefinition.blockHeight` (float, default 0) + `BlockVisualProfile`
  (`topTint`, `sideTint`, `shadowStrength`, generated `TileBase elevationTile`). Its own `[Serializable]`,
  not the vehicle profile. Defaults render identically to v0.7.1.
- **"Grounded blocks" — vehicles always on top, depth from shadows (final approach after 3 iterations).**
  Walls render as their **flat** tiles (unchanged); vehicles (`SortingGroup` order 10) always layer above
  them (camera sort stays **Default**, plain order) — so there is **no Y-occlusion and nothing clips**.
  Depth comes from soft **drop-shadows**: the `DepthRenderer` pools a shadow sprite south of each wall
  mass's **exposed south edge** (cells with `blockHeight > 0` and no raised block to the south), sorted
  above the ground (order 2) and below vehicles; plus the per-entity ellipse shadows. `blockHeight` is now
  only a *gate* for "casts a shadow" — no geometry is extruded.
- **Why (the three iterations):** (1) per-cell **south-extruded tiles** → stacked-cube stepping; a
  neighbour-aware plateau pass helped but (2) any **down** overhang occludes the *front* (wrong) side and
  can't occlude behind, so (3) **up-extruded feet-sorted sprites** were tried — correct in theory but in a
  dense top-down wall mass the tall overlapping sprites read as confusing clipping either way. Conclusion:
  per-tile 3D occlusion is the wrong tool here. The grounded-blocks look (vehicles always on top + shadows)
  is readable, glitch-free, and is the agreed **option 2**. Baked wall overhang-shadows (the earlier "dark
  glitch") are gone; the only wall shadow is the ground decal below vehicles.
- **Y-occlusion:** camera `transparencySortMode = CustomAxis (0,1,0)`. Terrain renderer dropped to
  sortingOrder −10 (always behind). Entities get a `SortingGroup` (order 0) so each vehicle sorts as **one
  unit** by Y against the elevation tiles while preserving its internal order (turret above hull). Projectiles
  keep their high fixed order (render above — "sort sensibly"); not modified (pooled/code-built).
- **Water depth by contrast (no per-cell framing).** An early attempt at a per-cell inner-shadow ring made
  water bodies look like a grid of framed squares, so it was dropped: water keeps Stage 7's clean solid
  tiles (deep dark, shallow light) and the recessed read comes from the **dark deep core surrounded by the
  lighter shallow margin** (distance-to-shore from Stage 7.1). The tool resets the water blocks to those
  solid tiles (also undoing the framed `*_Depth` tiles from the first run).
- **Entity shadows:** a soft elliptical drop-shadow child (semi-transparent, slight −Y) on the
  vehicle/turret/item prefabs, sorted below the hull within the `SortingGroup`. A tiny `EntityShadow`
  hides it when depth is off.
- **Revert path:** `DepthRenderer.SetElevationEnabled(false)` (and the *Stage 8 → Revert to Flat* menu)
  restores the exact flat look — hides the Elevation layer, re-enables the obstacle renderer, resets the
  camera sort to Default, restores solid water tiles, and (via `DepthRenderer.DepthEnabled`) hides entity
  shadows. Block heights/profiles are kept so re-running Setup restores the look. Idempotent: re-running
  refreshes tile sub-assets in place (no accumulation) and re-uses existing components.
