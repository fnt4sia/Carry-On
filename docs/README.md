# Carry On — technical documentation

Carry On is a chaotic 1–4 player local co-op airport baggage-handling game by Unbounded Souls.
The loop (reset 16 Dec 2026): a belt drops luggage and boxes into a pile, orders for one item each
queue in the top-left, and players carry or throw the ordered item into the gate before its timer
runs out, then earn a score and up to three stars.

The docs are organised by **where a thing lives**: one file per scene for that scene's UI and
setup, one per mechanic for gameplay, one per persistent service, plus a few cross-cutting ones.
Open the one that matches your task; don't load the folder. Code and serialized Unity assets are
the source of truth — if a doc disagrees with the code, the code wins and the doc gets fixed in the
same pass. Keep each file under ~400 lines: when one outgrows that, split it by topic rather than
appending.

## Scenes

| Doc | Covers |
|---|---|
| [Main menu](scenes/main-menu.md) | `MainMenu`: the diegetic banner, views and the camera lean, save / settings panels, board rows |
| [Lobby](scenes/lobby.md) | `MainMenu`: character lineup, join bubbles, player pins, the team panel |
| [Stage select](scenes/stage-select.md) | `ChooseStage`: planes, landing rings, boarding, the ticket, camera, node badges, routes, star total |
| [Stage-select map](scenes/stage-select-map.md) | `ChooseStage`: terrain, water, palette, island shallows, clouds, scene roots |
| [Levels](scenes/levels.md) | `Level1`–`Level4`: `LevelConfig` fields, balance, authoring checklist, the level validator, removed old scenes |
| [Game HUD](scenes/game-hud.md) | in every level: timer and score plaques, countdown, pause, the stage end card |

## Mechanics

| Doc | Covers |
|---|---|
| [Player](mechanics/player.md) | joining, spawning, movement, dash, grab / carry / throw, hand IK |
| [Animator](mechanics/animator.md) | the character graph: clips per body, base and upper-body layers, the mask, the dash clip, the lobby-only rare idle |
| [Luggage](mechanics/luggage.md) | the two items (luggage, box), spawn pacing, pooling, the pile, what was removed |
| [Conveyors](mechanics/conveyors.md) | belt steering, straight and turn pieces, seam rules, the two-collider design, the belt shader |
| [Stations](mechanics/stations.md) | station, input station and material: the E / hold-E flow, the structure, how to add one |
| [Delivery and scoring](mechanics/delivery-and-scoring.md) | Overcooked-style orders, the gate trigger, scoring, round flow, results |
| [Hazards](mechanics/hazards.md) | pressure plates, levers, gateways, sliding panels, elevators, rotating platforms, one-way doors, water — out of the loop on `redesign` |

## Services

| Doc | Covers |
|---|---|
| [Audio](services/audio.md) | `AudioManager`: music and SFX |
| [Camera](services/camera.md) | the three camera rigs — gameplay, Moving Out-style follow, stage select |
| [Scene loading](services/scene-loading.md) | `SceneLoader` and the cloud transition |
| [Save and progression](services/save.md) | `ProgressionService`: slots, what is saved, unlocks |

## Cross-cutting

| Doc | Covers |
|---|---|
| [Look and rendering](look.md) | post-processing, sun, palette, fonts, the WorldUI layer, overlay vs world space |
| [Decoration](decoration.md) | ambient planes, wind sway, signs, the logo TV, clouds, traffic |
| [Escalator](escalator.md) | the moving-step escalator: frame / steps mesh split, the step-path shader, tuning |
| [Workflow](workflow.md) | merging Carstenz's pushes, Unity MCP setup, layout history, git hygiene |

## Stack

- Unity `6000.3.14f1`, URP.
- New Input System, one shared `GameInput.inputactions`, `PlayerInputManager` for local join.
- Physics-driven luggage, a `ConfigurableJoint` carry, velocity-steering conveyors.
- `LevelConfig` ScriptableObjects for per-level rules. Feel and balance are serialized on the
  prefab that uses them.
- **No automated tests anywhere in the project.** The [level validator](scenes/levels.md#level-validator)
  and playtesting are the entire safety net.

## Repository layout

```text
Assets/
  Script/
    Game/Core/       shared runtime foundation, round controller, level context
    Game/Scoring/    plain C# score and result rules
    Game/Services/   scene loading, progression persistence
    Game/UI/         HUD presenter
    Game/{Player,Luggage,Stations,World}/
    MainMenu/        persistent player join and lobby
    ChooseStage/     map planes, nodes, level ticket
    Editor/          level validator (editor-only, excluded from builds)
  Config/            LevelConfig assets
  Prefab/            by area: Character, Decoration, Environment, Luggage, Manager, StageSelect,
                     UI (VFX prefabs included)
  Material/          .mat only, by area; Physics/ holds every physic material
  Texture/           loose textures our own materials use (Floor, Luggage, Machine)
  Model/             FBX files, each beside the textures/materials it imports
  Shader/            Shader Graphs only, plus the .hlsl their Custom Function nodes call — no
                     materials, no hand-written .shader (QuickOutline's two are third-party)
  Animation/         clips and controllers, one folder per character or animated prop
  Audio/             music and SFX clips
  Font/              .ttf files and their TextMesh Pro SDF assets
  InputAction/       GameInput.inputactions
  UI/                sprites, by screen (Gameplay, MainMenu, StageEnd, StageSelect)
  Settings/          URP assets, renderers, volume profiles, global settings
  Resources/Runtime/ persistent service bootstrap prefabs
  Scenes/{Menu,Stages}/
```

Every script compiles into Unity's single default assembly, `Assembly-CSharp`. There are **no
`.asmdef` or `.asmref` files** — an earlier `CarryOn.Core` / `CarryOn.Game` / `CarryOn.Menu`
split was removed on purpose to keep the project simple. Don't add them back without asking.
Scripts under `Assets/Script/Editor/` are still excluded from builds, which comes free from
Unity's `Editor/` folder-name rule rather than from any config file.

## Scenes

Build Settings has **three scenes ticked** ([the publisher build](scenes/levels.md#the-publisher-build), 30 Dec 2026):

| Index | Scene |
|---:|---|
| 0 | `Menu/MainMenu` |
| 1 | `Menu/ChooseStage` |
| 2 | `Prototype/Prototype` |

`Stages/Level1`–`Level4` are listed but unticked for now.

Each stage points its `LevelContext` at its own `LevelConfig_Stage1..4`, chained 1 → 2 → 3 → 4.
Level2–4 are Carstenz's layouts (3 Dec 2026). The old-design scenes (pile Level1, loop Level2,
Level3, Level4, DesignScene, Tutorial) were deleted in December 2026. `Menu/ChooseStage` is Carstenz's 3D island map ([stage select](scenes/stage-select.md)).
See [levels](scenes/levels.md#archived-scenes).

```text
MainMenu -> ChooseStage -> gameplay stage -> ChooseStage
    ^                              |
    +----------- lobby ------------+
```

All transitions go through the persistent async `SceneLoader`. Gameplay code should never call
`SceneManager.LoadScene` directly. Joined `PlayerInput` objects persist across the whole flow;
stage select deactivates them and each gameplay scene's `PlayerSpawner` repositions them.

## How the pieces own each other

Three ideas hold the project together:

1. **A prefab owns its own behaviour and its own children.** Edit the prefab once; every copy
   updates.
2. **Feel and balance live on the prefab that uses them**, as serialized fields with sane
   defaults in the script. `Assets/Config/Tuning/` and its five tuning ScriptableObject types
   were removed in July 2026 — the values moved onto the prefabs unchanged. Don't reintroduce
   them. Values are still never retyped per scene instance: edit the prefab, not the copy.
3. **Each gameplay scene has exactly one `LevelContext`**, and it picks that scene's
   `LevelConfig`. A prefab never carries its own level rules; it *asks* `LevelContext` for them.
   This is why editing one prefab can't overwrite every stage with Stage 1's values.

### Service lifetimes

`SingletonBehaviour<T>` standardises duplicate rejection, `Instance` cleanup, and persistence.

| Service | Lifetime | Created by |
|---|---|---|
| `PlayerSystem` | persistent | `Resources/Runtime/PlayerSystem.prefab`, before scene load |
| `AudioManager` | persistent | `Resources/Runtime/AudioManager.prefab`, before scene load |
| `SceneLoader` | persistent | `Resources/Runtime/SceneLoader.prefab`, code-built fallback |
| `ProgressionService` | persistent | code bootstrap, before scene load |
| `LevelContext` | one scene | authored once per gameplay scene |
| `GameManager` | one round | reusable gameplay prefab instance |
| `LuggageSpawner` / `PlayerSpawner` | one level | reusable scene prefab / component |

Persistent services are created **before any scene loads**, so they never appear in a hierarchy.
To edit one, open its prefab under `Assets/Resources/Runtime/`. Reach them through their
`Instance` / static API; never serialize a drag-and-drop reference from a reusable prefab to a
scene service.

### Dependency direction

Nothing enforces this now that the assembly split is gone — it's a convention you keep by hand:

```text
Core (shared infra, no scene/UI deps)
  ^                    ^
Game (gameplay)     Menu (MainMenu, ChooseStage)
```

`Game/Core/`, `Game/Scoring/`, and `Game/Services/` shouldn't reach into gameplay types like
`Luggage` or `DeliveryGate`. Gameplay and menu code shouldn't reach into each other. If a rule can be
plain C#, keep it free of scene and UI dependencies — that's what makes `ScoreBoard` reviewable by
reading it.

### Where a value belongs

| Kind | Goes in | Examples |
|---|---|---|
| Shared logic and child wiring | base prefab | colliders, animator, HUD texts, machine children |
| Feel and balance | serialized field on the component, edited on its prefab | player speed, grab joint, belt speed |
| Per-level rules and content | `LevelConfig` | timer, stars, item pool, spawn pacing, orders, scoring, next level |
| Which config a scene uses | scene `LevelContext` | one per gameplay scene |
| Placement and identity | scene override | transform, turn direction, connected gateways |
| Replaceable art | visual child or nested prefab | the box's stand-in cube, loading screen |

Use a prefab variant for a deliberate reusable family (a fast conveyor, a two-door gateway).
Don't retype values on a scene instance to make one object different unless that difference is
intentional content. When a field moves from a prefab into a config asset, revert the stale
override explicitly — nothing detects override drift, including the validator.

## Tags and layers

Logic identifies luggage by its `Luggage` component, never by tag. Layers only narrow physics
queries. Custom layers: `Water` (4), `Luggage` (6), `Player` (7), `GrabbedLuggage` (8),
`Wall` (9), `WorldUI` (10). `WorldUI` is required for the player indicator pins and any other
world-space overlay ([look](look.md#the-worldui-layer)).
