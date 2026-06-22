# Tank Sandbox

A 2D top-down tank battle game built in **Unity 6.4** (URP · New Input System · C# 9), developed as a clean, extensible, data-driven foundation. You infiltrate a procedurally generated, terrain-aware enemy map, retrieve a package deep in a fortified base, survive the alert escalation, and fight your way back to extraction.

**Status:** `v0.5-alpha` — a complete, playable vertical slice (main menu → mission → win/lose → next level), with deterministic procedural generation, pooled combat, an FSM enemy AI, and a functional UI. Art and audio are placeholders.

![Architecture overview](docs/architecture.svg)

---

## Gameplay loop

**Main Menu → Start → Briefing → Infiltrate → retrieve the package → base goes to ALERT → fight out to Extraction → Success/Fail → Next / Retry.**

- Drive a hull + independently-aiming turret tank; terrain (mud/sand/water) affects movement.
- Destroy breakable walls and enemy tanks/turrets; pooled projectiles, no GC spikes.
- Three rising-difficulty levels (0.2 / 0.5 / 0.8); score and high score persist across runs.

| Action | Control |
|---|---|
| Move / steer | `W` `S` / `A` `D` (or left stick) |
| Aim turret | Mouse (or right stick) |
| Fire | Left mouse (or right trigger) |
| Pause | `Esc` (or Start) |

---

## Core design principles

- **EventBus is the only cross-system channel.** Unrelated systems never hold references to each other — they `Publish<T>` / `Subscribe<T>` plain event structs. Within a single subsystem, components reference each other directly.
- **Data-driven via ScriptableObjects.** Blocks, biomes, tank/enemy stats, weapons, map configs, difficulty curves, levels, missions, and wave schedules are all assets — new content needs no code changes.
- **Stable seams.** A handful of signatures are contracts the rest of the game builds on and must stay stable: `WorldManager.GetTerrainAt / IsPassable / DamageBlock`, `MapData` fields, `MapGeneratedEvent`, the turret `FireMount` transform, `HealthSystem`, and `IDamageable.TakeDamage`.
- **Deterministic generation.** The whole world (biome, terrain, analysis, placement) is a pure function of the level seed + difficulty — same inputs always produce the same map.
- **Reusable building blocks.** A generic `Singleton<T>`, `ObjectPool<T>`, and interface set (`IDamageable`, `IInteractable`, `IObjective`, `ITerrainEffectable`, `INetworkEntity`) underpin everything.

---

## How generation works (terrain-first)

The map generator **inverts the usual dependency** — it builds terrain first, then reasons about it, then places strategically:

1. **BiomeSelector** picks a biome deterministically from the seed (Wetlands / Desert / Badlands).
2. **Cellular-automata terrain** grows one continuous landscape from the biome (ground via Perlin + smoothing; water + obstacles via CA fill → smooth → cluster-cleanup). An indestructible border rings the map.
3. **TacticalAnalyzer** produces per-cell scoring grids: defensibility, chokepoints, cover, openness, distance-from-spawn.
4. **StrategicPlacer** + **DifficultyProfile** choose the player spawn (open, fair), the enemy base (weighted tactical score, far from spawn), objective, extraction, the approach vector, and difficulty-scaled turret / enemy / cover positions that deny the player's route.
5. Soft **regions** (EnemyBase / Canyon / OpenField) are labelled as *output*, and a clearance-aware flood-fill **guarantees** a tank-navigable spawn → objective → extraction path (carving a corridor if needed).

`MapGenerator` exposes `OnDrawGizmos` heatmaps (toggle defensibility / cover / openness / distance / chokepoint) plus the approach vector and all markers — select **WorldSystems** to see the reasoning.

---

## Project structure

```
Assets/
  Scripts/
    Core/            GameManager, EventBus, SaveSystem, AudioManager, SceneLoader, SettingsManager
      Events/        plain serializable event structs (the EventBus payloads)
    Interfaces/      IDamageable, IInteractable, IObjective, ITerrainEffectable, INetworkEntity
    Utilities/       Singleton<T>, ObjectPool<T>, ExtensionMethods
    World/           WorldManager, MapGenerator, BiomeSelector, TacticalAnalyzer, StrategicPlacer,
                     block/biome/config definitions, ChunkManager, MapData
    Entities/        PlayerTank, EnemyTank, EnemyAIController, TurretStructure, HealthSystem, *Stats
    Movement/        TankHull/TurretController, TerrainEffector, EnemyHullDriver, TankInputReader, CameraRig
    Combat/          WeaponController, Projectile, ProjectilePool, Faction(Member), Targeting*, weapon defs
    GameFlow/        LevelController, MissionManager, ObjectiveTracker, WaveSpawner, ScoreManager,
                     ObjectiveItem, ExtractionZone, PlayerCarryState, Objectives/, level/mission/wave defs
    UI/              HUDController, MainMenuController, BriefingPanel, PauseMenu, MissionResultPanel
    Editor/          per-stage GUID-safe setup tools (see below)
  ScriptableObjects/ Blocks/ Biomes/ Weapons/ Enemies/ Levels/ Missions/ Waves/
  Prefabs/           PlayerTank, EnemyTank, TurretStructure, ObjectiveItem, ExtractionZone
  Resources/         Campaign + item/zone prefabs (runtime fallbacks)
  Scenes/            Bootstrap, Gameplay
docs/                architecture.svg
```

---

## Setup & running (from a fresh clone)

Because Unity assigns asset/scene/prefab **GUIDs on import**, the example content and scene wiring can't be hand-authored — instead each stage ships a **GUID-safe Editor tool** that builds its assets and wires the scene programmatically. Open the project in **Unity 6.4**, then run these once, in order, from the top menu:

1. **Tools → Tank Sandbox → World → Setup Stage 2 (Assets + Scene)** — blocks, tiles, registry, the Gameplay scene (Grid + Tilemaps + WorldSystems).
2. **Tools → Tank Sandbox → Player → Setup Stage 3** — tank stats, placeholder sprites, the wired PlayerTank prefab, camera.
3. **Tools → Tank Sandbox → Combat → Setup Stage 4** — weapons/projectiles, enemy + turret prefabs, ProjectilePool.
4. **Tools → Tank Sandbox → World → Setup Worldgen (Biomes + Config)** — biomes, difficulty profile, terrain-aware config.
5. **Tools → Tank Sandbox → GameFlow → Setup Stage 5 (Mission Loop + UI)** — campaign/mission/wave assets, item/zone prefabs, GameFlowSystems, and the UI canvas.
6. **Tools → Tank Sandbox → Vehicles → Setup Stage 6 (Vehicles + Selection)** — vehicle stats/weapons/sprites, the three `VehicleDefinition`s + `VehicleCatalog`, the player-prefab configurator, and the in-briefing vehicle picker.
7. **Tools → Tank Sandbox → World → Setup Stage 7.1 (Water Fix)** — deep (dark) + shallow (light) `SurfaceTier` tiers, the water-dominant **Lakelands** biome, distance-to-shore depth, and the `DrowningHazard` on the vehicle prefabs.
8. **Tools → Tank Sandbox → World → Setup Stage 8 (2.5D)** — raised walls, recessed/shimmer water, entity shadows, and Y-sort depth (rendering only; *Stage 8 - Revert to Flat* undoes the look).

Then open **`Assets/Scenes/Gameplay.unity`** and press **Play** → Main Menu → Start → pick a vehicle in the briefing.

> Collision is set up at runtime by `WorldManager`, so the optional **Stabilize → Setup Obstacle Composite Collider** tool is only for visualising wall colliders in the Editor.

---

## Extending it

The systems were built to be picked up later. Common extension points:

- **New block / terrain / weapon / enemy / biome / level / mission / wave** → create the relevant ScriptableObject asset; no code changes.
- **New vehicle** → author a `VehicleDefinition` (stats + weapon + `VehicleCapabilities` + sprites) and append it to the `VehicleCatalog`; the briefing picker and spawner pick it up with no code changes.
- **New objective type** → subclass `MissionObjective` (the `EliminateTargetsObjective` / `SurviveObjective` stubs show the event/timer pattern); add a case in `MissionManager.BuildObjectives`.
- **New AI behaviour** → `EnemyAIController` is an `enum`+`switch` FSM with isolated `TickX` methods and a flagged seam for upgrading to a behaviour tree.
- **Per-level difficulty** is already real: `LevelController` feeds `LevelDefinition.difficulty` into `MapGenerator.Generate(seed, difficulty)`, scaling base placement and wave counts.
- **Multiplayer** → every networked entity already implements the `INetworkEntity` stub (NetworkId / SyncState / OnNetworkSpawn) marking where sync goes.

---

## Build history (tags)

| Tag | Stage |
|---|---|
| `v0.1-core` | Core engine: GameManager, EventBus, Singleton, ObjectPool, interfaces, SaveSystem |
| `v0.2-world` | World system: block tilemaps, parallel data layers, procedural map generation |
| `v0.3-player` | Player tank: hull/turret movement, terrain effects, follow camera |
| `v0.4-combat` | Combat: pooled projectiles, weapons, enemy AI FSM, turret structures |
| `v0.4.1-stabilized` | Composite tilemap collision + impassable-terrain sliding; cellular-automata generation |
| `v0.4.2-worldgen` | Terrain-aware generation: biomes, tactical analysis, strategic difficulty-scaled placement |
| `v0.5-alpha` | Mission loop: levels, mission phases, objectives, wave spawning, scoring, UI |
| `v0.6-vehicles` | Vehicle system: per-vehicle capabilities + additive passability seam, selectable Tank / Wheeled ATGM / APC, in-briefing vehicle picker (water capability plumbed but inert until Stage 7) |
| `v0.7-water` | Shallow / deep water tiers (`SurfaceTier`): deep water blocks ground vehicles (slide along edge), shallow wades slowed, APC crosses both; deterministic zero-RNG shallow-ring split in the generator |
| `v0.7.1-water-fix` | Water revision: distance-to-shore depth (deep cores + scaling shallow margins, passable puddles on land), water-dominant **Lakelands** biome, and deep water as a **drown hazard** (drive in, sink, destroyed after a grace window) instead of an invisible wall — APC still crosses, AI still routes around |
| `v0.8-depth` | 2.5D height rendering (rendering-only): raised walls with side faces + shadows via a collider-less Elevation tilemap, recessed deep / shimmer shallow water, entity drop-shadows, Y-axis transparency sort for occlusion — simulation byte-identical to v0.7.1; revertible to flat |

---

## Known limitations / roadmap

- Enemy navigation is direct steering with obstacle side-probes — **A\* pathfinding** is a flagged TODO.
- Menus are **in-scene canvas panels** (single-scene alpha); splitting MainMenu/Bootstrap into dedicated scenes via `SceneLoader` is a documented next step.
- The Stage 2 `ObjectiveSpawner` still lingers passively (its role is now `StrategicPlacer`) — safe to remove.
- All visuals/audio are **placeholders** (generated colored sprites, stubbed AudioManager).
- `INetworkEntity` is a **stub** — no networking implemented yet.

---

*Conventions for contributors: every script carries an XML-doc header describing its role; cross-system communication goes through the EventBus; gameplay data lives in ScriptableObjects; no third-party packages beyond what ships with Unity 6.4.*
