# Levels

**Scripts:** `Game/Core/LevelConfig.cs`, `LevelContext.cs`, `Assets/Script/Editor/LevelValidator.cs`
**Assets:** `Assets/Config/LevelConfig_*.asset`

`LevelConfig` is the single source of level-wide rules and content. Each gameplay scene has
exactly one `LevelContext` selecting its asset; reusable prefabs read that context rather than
serializing their own copy. The scene still owns geometry, placement, identity, and unique
object-to-object wiring.

## Fields

| Group | Fields |
|---|---|
| Identity | `levelId`, `sceneName`, `displayName`, `description` |
| Progression | `unlockedByDefault`, `nextLevel` |
| Stage select ticket | `flightCode`, `originCode`, `originName`, `destinationCode`, `destinationName`, `previewImage` |
| Round | `gameTime`, `star1Score`, `star2Score`, `star3Score` |
| Content | `luggagePrefabs` (the items the belt drops) |
| Spawner pacing | `spawnInterval`, `maxActiveLuggage` |
| Scoring | `scoreCorrectDelivery` (points per filled order) |
| Orders | `orderItems`, `orderTime`, `orderInterval`, `orderMinGap`, `maxOrders` (per gate), `orderWrapChance`, `orderTagChance` |

`levelId` is a save key — renaming one after release orphans every existing save record and needs
an explicit migration. `OnValidate` enforces positive timings and ordered star thresholds.
`CalculateStars` has no test coverage (nothing here does), so check star thresholds by hand.

Each item prefab sets its own `type`. `luggagePrefabs` is what the belt drops, scarcest first (see
[luggage](../mechanics/luggage.md#spawn-pacing)). Items never expire and nothing subtracts points:
an order that runs out just disappears. Which items orders ask for and how they're paced are level
rules too, so they live here and not on the gate ([delivery](../mechanics/delivery-and-scoring.md#order-rules-levelconfig)).

## Current balance

All four stages are `Scenes/Stages/Level1–4`, each with its own config, chained 1 → 2 → 3 → 4. They are
[switched off for the publisher build](#the-publisher-build) (30 Dec 2026). Level2–4 are Carstenz's layouts (`eb2954e`); every stage uses
the booth `DeliveryGate` ([delivery](../mechanics/delivery-and-scoring.md)).

Since the 16 Dec 2026 reset, every config (Prototype included) drops the same two items and orders
the same two:

| Config | Round | Stars | Spawn | Max active | Belt pool | Orders ask for | Order timer | New order every | Max orders |
|---|---:|---|---:|---:|---|---|---:|---:|---:|
| Stage 1, 2 | 120s | 90 / 180 / 300 | 2.5s | 20 | Normal Luggage, Box | Luggage, Box | 35s | 15s | 5 |
| Prototype | 120s | 30 / 60 / 90 | 2.5s | 12 | Normal Luggage, Box | Luggage, Box | 70s | 25s | 3 per gate |
| Stage 3, 4 | 120s | 90 / 180 / 300 | 2.5s | 20 | Normal Luggage, Box | Luggage, Box | 60s | 15s | 5 |

None of them is balanced for the new orders yet. The stars still assume the old dispatch payouts.
At 10 points an order, 3 stars means 30 orders in 120 s.

Prototype alone asks for wrapping (0.5 of orders) and VIP tags (0.3), and it has two gates. Each gate runs its own orders, so a level
with two gates gets twice the orders on the same numbers. Six cards is what fits along the top.

**The belt tops up scarcest-first,** so it runs luggage, box, luggage, box… Every item in
`orderItems` must come out of `luggagePrefabs`, or an order for it can never be filled. The
validator checks this.

**The old Level1 was a pile, not a loop** (September 2026, following a layout sketch from Fitra).
That layout was `Scenes/Archive/Level1.unity`, deleted in December 2026 (git history has it). West to east:

| Piece | Where | Notes |
|---|---|---|
| `Environment/Functional/Baggage Feed` | through the west wall, belt end x −35.7 | the old loop prefab instance, unpacked and cut down to its five feed straights, spawner and door. The door is now the `ConveyorDoorOut` prefab, whose curtain strips carry `BaggageDoorCurtain`; the old copies froze open |
| `Environment/Functional/LuggageDropPen` | at the belt end | the pile — see [luggage](../mechanics/luggage.md#the-pile) |
| `Obstacles/Fountain (Centre)` | (−15.3, 32.8), 7 m across | splits the walk between pile and gate into a north and a south lane |
| `Obstacles/Palm (North)` | (−12, 43.5) | |
| `Obstacles/Bench (South)` | (−19.2, 21) | a bench, not a second palm: from the 42° camera a palm's canopy hides players behind it |
| `Environment/Floor Zones/Gate Runway` | x −11.5…6, z 27.6…35.6 | red carpet from the fountain to the gate |

There is no belt `LuggageSink` any more; `Gameplay Stations/Luggage Sink` is only the void catcher
under the map, which is what the validator's sink check finds.

### The new Level1 environment

`Scenes/Stages/Level1.unity` rebuilds Level1 inside `Model/Level/level1.fbx`. Since 18 Oct 2026
it is the build's `Level1`, so stage select's Level 1 island (`LevelConfig_Stage1`) opens it.

| Piece | What |
|---|---|
| `Level Colliders` | the FBX ships **no colliders**: a floor box (top y −4.05) and `Wall`-layer boxes around the room. The three `Door Gap` boxes block **only the Player layer**. See [conveyors](../mechanics/conveyors.md#authoring-rules). Also three `Tree Pot` capsules (see props below) |
| Props | since 19 Oct 2026 every floor-level prop inside the room is solid: a non-convex `MeshCollider` (added component) on 41 `level1` children — the centre island `Cube.008`, chairs, box piles, trolleys, planter rows, pot plants, pillars, kiosks, rope barriers, fire extinguisher. The three indoor trees get a capsule round the pot only (`Level Colliders/Tree Pot - *`), so the canopy doesn't catch thrown bags. Left walk-through on purpose: the belt railings (`ConveyorPemisah`, they'd snag bags at the belt end), overhead signs and screens, and everything outside the walls. All on `Default`, so they block walking and bags but not grabbing (`grabBlockLayer` is `Wall`) |
| `PlayerSpawner` | four points in a 2×2 grid at x −57.5 / −53.9, z −5 / −0.5, south of the island. They used to sit on the planter row and behind it, which the new colliders walled off |
| `level1/Escalator (Moving)` | one twin `Prefab/Decoration/Escalator` at world scale (2, 1.56, 1.09) over the footprint of the FBX's two static lanes (`Escalator`, `Escalator.002`, now deactivated), so the steps move ([escalator](../escalator.md)) |
| `level1/Ambient Traffic (Cars)` / `(Planes)` | two `AmbientTraffic` prefab instances. Cars: one lane at x −95.5 between the windows and the cone line, every 3–7 s, at world scale 0.6 (the parked bus's size). Planes: `Pesawat1` / `Pesawat2` rolling along the runway at x −142, every 10–18 s, at scale 0.22 so their wings clear the parked bus. The fixed shot only sees ground level through the windows, so only a plane's lower half ever shows. Each instance empties the other group's fleet. The GameManager prefab's own `AmbientAirplaneSpawner` is switched off here: it flew at x +115, behind the camera |
| `Functional/Baggage Loop` | out of the east door, north, two left turns, south into the west door, and `Sink In` behind it. Built on the old environment's U-loop footprint (legs 11.5 m apart, so the top connector overlaps each turn by 0.38 m) |
| `Functional/Baggage Feed` | flat, out of the big door, ending where the art's slope began. Its six straights are 1.5× wider than stock (19 Oct 2026; deck 2.96 m) so bags ride off-centre, and the art's railings either side were moved out 0.70 m to match. The spawner drops bags up to 0.5 m either side of centre (`lateralSpread`). Bags pile on the floor with no pen. A `Luggage Drop Scatter` at the end throws each bag once as it leaves the belt, out onto the heap, so the belt rarely backs up ([luggage](../mechanics/luggage.md#the-pile)) |
| `Baggage Feed/Spawner` | the only spawner; the loop's second one (which doubled the cap to 24) is gone |
| `Gameplay Stations` | `Gate Cylinder` (the `DeliveryGate` booth: an item that enters is taken at once) and the void sink — see [delivery](../mechanics/delivery-and-scoring.md) |

The environment's own belts, doors, curtain strips, booth and sign are removed from the `level1`
instance as *removed-GameObject* overrides; revert them to get the art back.

**The whole level is built at 0.6 scale** (18 Oct 2026, Fitra: the hall was too big for the
players and bags). Players and bags keep their size; everything else was shrunk around
`(−54.75, −4.05, −33.5)`, the belts' centre at floor height, so the floor stayed at y −4.05:

- `level1`, `Functional`, `Gameplay Stations` and `Level Colliders` carry scale **0.6** on their
  roots. **Put new level pieces under one of those roots**, or they come in 1.67× too big.
- World-unit fields don't follow the transform, so they were scaled by hand: the two turns'
  `centerRadius` (2.89 → 1.734, a scene override), `ArenaCamera.driftAmplitude` and
  `ArenaFollowCamera`'s distances (13.2 / 20.4, margin 4.2).
- The three belt doors are at 0.8 of their old size, not 0.6. A bag rides upright and is 3.2 m
  tall; at 0.6 the headers would cut through it. Now there's 3.44 m under the loop doors' headers
  and 4.15 m under the feed door's.
- Belt speed and the round's star thresholds are unchanged. Walks are 0.6× as long, so the star bar
  wants a playtest.

**Level1 runs the fixed `ArenaCamera`; Level2 runs the follow camera.** Both Main Cameras carry
`ArenaFollowCamera` and `ArenaCamera` as scene overrides in place of `MultiplayerCamera`; flip the
two checkboxes to swap shots. Level1 switched to the fixed shot on 18 Oct 2026, with its pose at
`(−38.6, 19.89, 7.05)` rotated `(42.2, 270, 0)` (the old 45° shot reframed for the 0.6 hall).
Level2's authored pose is `(-14.82, 25.1, 7)`, rotated `(42.12, 0, 0)`.

The rotation is shared ground: `PlayerMovement` derives its movement axes from it, so changing the
angle turns the controls too.

Under the **fixed** shot everything playable must sit inside one frustum — belt and pile, all four
spawn points and the gate — and nothing enforces it. Under the **follow** shot that constraint
relaxes; the orders are HUD cards, so they stay on screen either way. Each level also carries a `Clone` marker wired
into the camera's `extraTargets` for testing two-player framing solo; it renders, so deactivate it
before a build. See [services](../services/camera.md).

Stage 1 pays 10 per filled order ([delivery](../mechanics/delivery-and-scoring.md)). Its
thresholds (90 / 180 / 300) were set for the old dispatch payouts and haven't been re-tuned. The
order timer is 35 s (Fitra, 20 Oct 2026): a pile-to-gate round trip is about 45 m each way, so a
solo player needs ~10 s per item.

Stage 1 is unlocked by default and the chain runs 1 → 2 → 3 → 4, so the map draws a route between
every pair of islands. A stage only opens if its scene is ticked in Build Settings
(`ProgressionService.IsUnlocked`), so the chain can name stages that have no content yet: they
stay locked islands at the end of a route.

## Config ↔ scene mapping

Every live config names a real scene, the scene's `LevelContext` points back at it, and the scene
is in Build Settings — `SceneLoader` checks Build Settings before loading, so the config alone is
never enough.

| Config | `sceneName` | Build index | Luggage pool |
|---|---|---:|---|
| `LevelConfig_Stage1` | `Level1` | — (unticked) | Normal Luggage, Box |
| `LevelConfig_Stage2` | `Level2` | — (unticked) | Normal Luggage, Box |
| `LevelConfig_Stage3` | `Level3` | — (unticked) | Normal Luggage, Box |
| `LevelConfig_Stage4` | `Level4` | — (unticked) | Normal Luggage, Box |
| `LevelConfig_Prototype` | `Prototype` | 2 | Normal Luggage, Box |

**`Scenes/Prototype/Prototype.unity` is the sandbox for new mechanics.** It has its own
`LevelConfig_Prototype` (`levelId` `prototype`, no `nextLevel`), so a round there never writes a stage's
save. Press Play in it and `DebugAutoJoin` joins two keyboard players, or reach it from the map. Mechanic work done there lands in shared scripts and prefabs, so it reaches Level1–4 too. That
is expected (Fitra); keep the stages' layouts intact.

**Its map is `Model/Level/LevelPrototype.fbx`** (29 Dec 2026), two mirrored rooms with a wall between
them. Roots:

| Root | Scale | Holds |
|---|---:|---|
| `Level Map` | 0.6 | the FBX. Its own belts, stations, door strips, sliding doors and buttons are deleted from the instance, because prefabs stand in for them |
| `Functional` | 0.6 | `Baggage Loop` through both rooms, `Baggage Feed` with the spawner (left room), `Gate 1 (Left)`, `Gate 2 (Right)` |
| `Stations` | 1 | left room: tag machine. Right room: wrapping machine, wrapper box and the tag box, so tags cross on the loop |
| `Level Colliders` | 0.6 | floor, walls, glass booths, pots, counters, and boxes above and beside every opening |

- **The rooms need each other.** Players can't cross; the wall's door gaps and the booth holes block only
  the `Player` layer. P1 starts left and P2 right, and an item crosses on the loop or by a throw.
- **A thrown item can't leave the map** (29 Dec 2026). Those door blockers let items through at any height, so
  `… Top` and `Hole Side` boxes close everything but the opening itself. Give a new opening the same.
- The loop and the gate belts are [sunk into the floor](../mechanics/conveyors.md#hand-loaded-belts) so items are
  put down, not thrown. The feed belt keeps its height.
- Moved from where the FBX has them: the front wall and roof edge are sunk so they don't hide the rooms,
  the glass booths sit level with the floor, and the counters are low enough to reach a machine on them.
- The border on the floor around the feed is `Plane.042`, with `Material/Map/CautionArea` on it. Keep its
  tiling at 1: the stripes in the texture don't meet at its edges, so a repeat shows a broken stripe.
- Fitra sets the camera by hand in the scene and is still tuning it; read it there, don't overwrite it.
- Its lighting, grade and renderer are its own: [the Soft Look](../look.md#the-soft-look-prototype).

### The publisher build

Since 30 Dec 2026 the build holds one level, Prototype (Fitra, for the publisher to test). Ticked in Build
Settings: `Menu/MainMenu`, `Menu/ChooseStage`, `Prototype/Prototype`. `Stages/Level1`–`Level4` are listed but
unticked, and their islands in `ChooseStage` are switched off. `Prototype Island` stands on Level 1's spot, the
only open sea near the planes; it is unlocked from the start and has no `nextLevel`, so no route.

To bring the stages back: tick the four scenes, switch on the four `Level N Island` objects under `Level Islands`,
and switch off `Prototype Island` (or move it).

`SceneLoader` loads by name, so no two scenes in the build may share a file name.
*Validate All Build Scenes* skips an unticked scene.

**Build Settings decides which stages a build contains.** Stage select routes Node 1–4 at
`LevelConfig_Stage1..4`. A node whose scene isn't ticked reads as locked whatever the save says:
grey ring, no badge, planes fly over it. So an old save that unlocked an archived stage can't
land on it either.

The old flat stage-select scene was deleted on 30 Sep 2026; Carstenz's 3D map took its name. The
old `Test` decoration-staging scene was deleted in `0f39a36`.

## Adding a stage

A stage is three things that point at each other — a scene, a `LevelConfig`, and an island on the
map — plus one line in Build Settings. Do them in this order:

1. **The scene.** Duplicate `Scenes/Stages/Level1.unity` — it already has the `Level Context`,
   `GameManager.prefab` (with its `GameHUD`), the spawner, the `PlayerSpawner` and its four spawn
   points, the camera rig, gates and belts — and rebuild the layout. Building one from empty
   instead: one root `Level Context`; a fresh `GameManager.prefab`; a fresh `Prefab/Luggage/Spawner.prefab`; a
   `PlayerSpawner` with four ordered spawn points; the camera, one `Gate Cylinder` (the
   `DeliveryGate`), void coverage, and conveyors. A feed belt ends in a
   `LuggageDropPen` with its root at the belt's end and +X along it; a looping belt needs a
   `LuggageSink` across it instead.
2. **The config.** Duplicate a `Config/LevelConfig_Stage*.asset` and fill every group in
   [Fields](#fields): a unique `levelId` (a save key — never rename it once shipped), `sceneName` =
   the scene's file name exactly, the map's ticket copy (`flightCode`, origin and destination
   codes and names, `previewImage`), the round (`gameTime`, star scores), the luggage pool and
   pacing. Leave `unlockedByDefault` off unless it is the first stage. Point the scene's
   `Level Context` at it.
3. **Build Settings.** Add the scene. A stage whose scene isn't in Build Settings never fills its
   ring — the group gets the wrong-action sound and an error instead.
4. **The chain.** Set the *previous* stage's `nextLevel` to the new config. That one field unlocks
   the stage when the previous one is finished and draws the dashed route to it.
5. **The island.** In `ChooseStage`, drag one of the five templates in
   `Prefab/StageSelect/Level Islands/` under `Level Islands` (y 5.2 — landed planes and the
   sea-level landing ring both hang off that) and set its `Level` to the new config. That one
   field is the whole wiring: the badge, ring, route, ticket and star total all read the config.
   The island carries its own art, badge, ring, route and shallows, so moving it moves the whole
   stage. Keep `Plane Spawn` outside every ring, keep the island inside `MapController`'s
   `mapCenter` ± `mapHalfExtents`, and re-tune the previous island's `Route` bends if the new route
   crosses an islet ([stage select](stage-select.md#routes)).
6. **Check it.** Run **Carry On ▸ Validate Open Scene** in the new scene, then play it from
   `MainMenu` → stage select, so the save, unlock, ticket and route are exercised too.

### While authoring

Never place a per-level `AudioManager`, `PlayerSystem`, `SceneLoader`, or `ProgressionService` —
persistent services bootstrap themselves before any scene loads.

**Content matching:** every item in `orderItems` must be in `luggagePrefabs`, or an order for it
can never be filled. The validator checks this.

**Overrides:** keep scene overrides for transform, gate number, intentional turn direction, spawn
points, and connected interactables. Apply single intended properties from Unity's Overrides
panel; never Apply All from a configured instance. When a field moves from a prefab into a config
asset, revert the stale override explicitly — nothing detects override drift.

### Floors

`Assets/Prefab/Decoration/FloorTile.prefab` is a 1 × 1 m floor piece: the root's X/Z scale is its
size in metres (default 10 × 10), the walkable surface sits at the root's Y, and a 0.5 m
`BoxCollider` hangs below it. Change the look by dragging any `Assets/Material/Map/Floor_*.mat`
onto it (it lands on the `Surface` child). The artist's source images are in
`Assets/Texture/Floor/`.

The `Floor_*` materials use `Shader Graphs/FloorTexture`, which maps the texture in **world
space** (`_TileSize` = metres per texture repeat). Scaling a piece never stretches the pattern,
neighbouring pieces line up, and the materials also work on the older `Floor.prefab` meshes, whose
UVs are collapsed onto one palette texel. Because the mapping ignores the object's rotation, use
`_PatternRotation` to turn a pattern, and `_BaseColor` (Tint) to pull a texture toward the palette.
Checkers default to a 24 m repeat (2 m squares, like `FloorChecker`); carpets to 8 m.

Keep the `Floor_*` catalog untinted. For a place-specific look, make a **Material Variant** of a
catalog material and override only what differs — `MainMenu` uses
`Assets/Material/Map/Floor_MainMenu.mat`, a variant of `Floor_Checkered3_BiggerBlue` with a
lavender Tint. There the floor is `MenuEnvironment/Interior/Floor_Terminal` plus a blue-carpet
`Rug_Lineup` under the lobby slots, both with their collider switched off (the menu's physics
ground is a separate mesh at y −3.80). The old checker slab, `Floor_Terminal_Indoor`, is kept
disabled next to them.

`Level1` zones its floor by job, under `Environment/Floor Zones`. The hall is
`Assets/Material/Map/Floor_Level1.mat`, a variant of `Floor_Checkered3_BiggerBlue` with a purple
Tint (0.62, 0.52, 0.85). The gate approach is `Floor_RedCarpet`, and the pile is navy carpet inside
the pen prefab. The hall is two tiles, `Hall West` and `Hall East`, split at x = −21, because the
old floor steps from y 0.00 to 0.10 there. Every tile sits 2–5 cm above the old `Floor` meshes with
its collider off; physics stays on the old meshes. Stack zones by height — hall 0.02 / 0.12, pen
0.05, runway 0.15 — or they z-fight. Pick zone colours against the bags, not in isolation: a colour
that swallows red, green or yellow luggage makes the level harder to read.

### Route QA

- Deck height and uniform scale at every seam.
- `BeltSurface.physicMaterial` on each solid deck.
- Triggers cover the visible route, and exit velocity lands on the next surface.
- Run every pool item (luggage and box) through the route.
- Sink volumes recycle missed luggage without catching valid deliveries.

### Play Mode acceptance

- zero missing-script or missing-reference errors on load;
- correct level name, timer, and pool, with exactly one active HUD;
- 1–4 real players spawn at distinct points;
- pause and resume restore `Time.timeScale`;
- orders appear top-left, and an ordered item carried or thrown into the gate fills one;
- the team score and delivery count update;
- results persist stars and unlock, and Continue returns to stage select.

## Level validator

`Assets/Script/Editor/LevelValidator.cs`, namespace `CarryOn.EditorTools`. Editor-only because of
Unity's `Editor/` folder rule — there is no assembly definition (see [README](../README.md)).

| Menu | Does |
|---|---|
| **Carry On ▸ Validate Open Scene** (`Ctrl/Cmd + Shift + V`) | validates the scene you're looking at |
| **Carry On ▸ Validate All Build Scenes** | opens each enabled build scene, validates, restores yours |

Findings log with the offending object as context, so clicking the console entry selects it.
Scenes with no `LevelContext` (MainMenu, ChooseStage) are skipped. Errors mean broken; warnings
mean it runs but is probably wrong.

**Level wiring** — exactly one `LevelContext` with a config; the config's `sceneName` matches the
scene it's actually used in; at least one luggage prefab, no empty slots, every entry has a
`Luggage`; a `GameManager`, `LuggageSpawner`, `LuggageSink`, `PlayerSpawner` with points; at least
one `DeliveryGate`, each with a trigger collider on its own object; `orderItems` not empty, and
every item in it dropped by some `luggagePrefabs` entry (16 Dec 2026).

**Stations** — each `Station` has a `requiredMaterial` that some `InputStation` in the scene hands
out, and an `itemSlot` (warning); each `InputStation` has a material.

**Gates and order machines** — no two `DeliveryGate`s share a `number`. With `orderWrapChance` or
`orderTagChance` above 0, the scene has that machine and an `InputStation` with its material.

**Conveyor seams** — non-zero `moveSpeed`; a turn has its `turnPivot`; uniform scale (a straight
may be widened along its own X); the
`BeltSurface` physic material on every deck; and the same deck height
(`position.y + 4.0 × scale.y`) on any two belts that touch seen from above. Separate runs may differ
(29 Dec 2026).

**Known findings (30 Dec 2026):** Validate All Build Scenes reports 2 belt-stripe errors, both on
MainMenu's conveyor turns, and nothing else. With Level1–4 ticked again it reports 14: the rest are
Carstenz's rotated feed belts and turns (the belt materials only scroll along world axes).

Add a check whenever you catch yourself saying "I forgot to…". Rule of thumb: if the mistake can
be described numerically or as a missing reference, it belongs here. If it needs eyes — does the
route feel good, is the camera framing nice — it stays manual QA.

## Testing with DebugAutoJoin

All four stages (`Level1`–`Level4`) carry `DebugAutoJoin`. On Play pressed straight in a level
(execution order `-200`, editor-only) it asks the persistent `PlayerSystem` to join two real
`PlayerInputManager` players. **It only does this when nobody has joined yet**: players who came
through the lobby are the roster, and it never adds to them. Until 4 Dec 2026 it topped any count
below two up to two, so a solo run arrived in the level with an extra KeyboardRight player.

| Player | Scheme | Move | Dash | Grab | Use station |
|---|---|---|---|---|---|
| P1 | `KeyboardLeft` | WASD | Left Shift | E | F |
| P2 | `KeyboardRight` | arrows | Right Shift | `/` | L |

This is the production input path — no `InjectInput`, no placed character clones, no special
pause branch. Actions, spawning, stealing and scoring all reproduce the shipped setup.

**Smoke test**

1. Enter Play Mode, wait for the 3–2–1 countdown.
2. Confirm two players with distinct schemes spawn at distinct points.
3. Move, dash, grab, steal, drop, and throw.
4. Deliver an ordered item (score +10, its card goes) and an unordered one (it vanishes, no score).
5. Pause and resume; confirm `Time.timeScale` returns to 1.
6. Check the Console for new warnings and errors.

## Archived scenes

None any more. `Scenes/Archive/` was emptied and removed in December 2026: the old `Level1`
(September pile), `Level2` (belt loop + wrapping), `Level3`, `Level4`, `DesignScene` and `Tutorial`
are gone, along with `LevelConfig_Tutorial`, `LevelConfig_Design` and `TutorialRoom.cs`. Git
history has them (the last commit of the old design is `bc233e5`) if a layout is worth mining.
