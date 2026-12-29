# Delivery and scoring

**Scripts:** `Game/World/DeliveryGate.cs`, `Game/UI/OrderPanel.cs`, `Game/Core/GameManager.cs`,
`Game/Scoring/{ScoreBoard, RoundScoreContext, GameResult}.cs`
**Prefabs:** `Prefab/Decoration/Gate Cylinder` (the round glass booth with its `DeliveryGate`, Level1–4),
`Prefab/Environment/Conveyor Gate` (a belt into a hole in the wall, Prototype),
`Prefab/UI/GameHUD` (the order cards)

Delivering an item into the gate is the only way to score.

## How it plays (Overcooked-style, 16 Dec 2026)

```text
orders queue in the HUD's top-left, one card each: LUGGAGE or BOX, with its own timer bar
  -> the first order firstOrderDelay (3 s) after GO, then a new one every orderInterval (10 s),
     up to maxOrders (5)
  -> board cleared early? the next order comes after orderMinGap (1 s), not the full interval
  -> an item enters the booth: it's taken at once, carried or thrown, whatever it is
       an order wants exactly it -> the oldest such order is filled, +scoreCorrectDelivery (10)
       no order wants it         -> it still goes, for nothing
  -> an order whose timer runs out disappears; nothing is subtracted
```

**One item per order.** A card asks for exactly one luggage or one box. More item types come later.
For now there's no colour and no "2 + 1" sets (Fitra).

**Some orders want it wrapped** (27 Dec 2026). Each new order rolls `orderWrapChance` once. The match is
strict both ways: a wrapped item only fills a wrapped order, and a plain one only a plain order.

**Some orders want a VIP tag** (29 Dec 2026). `orderTagChance` works the same way, rolled separately,
and is just as strict. Tags come from the [tag machine](stations.md#tag-machine-22-dec-2026).

**Taken the moment it's in.** There is no button and no judging step. The item vanishes as it
crosses into the booth, and that includes an item a player walks in carrying. The first order of
that type is filled. All orders last the same `orderTime`, so the first match is also the one
closest to running out.

**Sounds:** `Score` on a filled order (played by `GameManager` when points are added, not by the
gate, which used to play it a second time), `wrong` on an item nobody ordered and on an expired order.

## The booth trigger

A `SphereCollider` trigger on the `Gate Cylinder` root: centre `(0, 0.65, 0)`, radius `11.78`
local, which is 7.07 m in Level1 at its 0.6 scale. That is 0.5 inside the inner corner of the
`Booth Walls` ring (12.28 local). An item resting against the *outside* of the glass therefore never
reaches it, and one in the doorway counts as soon as its edge crosses into the booth. If the booth
art changes, measure the inner face from the `Booth Walls` boxes again.

- The root is on `Default`, which collides with both `Luggage` and `GrabbedLuggage`, so loose and
  carried items both trigger it. Players also enter it, but `Luggage.TryGetFromCollider` ignores
  anything that isn't an item.
- `IsDelivered` is set first, so an item with several colliders is only taken once. Then
  `DestroyLuggage` drops whoever is holding it and returns it to the pool. Renting the item out
  again resets the flag.
- Orders count down on scaled time, and pause and the end of the round run at time scale 0. The opening
  shot and the 3-2-1 don't, so the gate also waits on `GameManager.IsWaitingToStart`.
- `firstOrderDelay` (on the gate; 3 s on the `Gate Cylinder` prefab) is the pause after GO before the
  gate's first order. It's used once per round and has no say in the later ones.
- A station material (anything with `StationMaterial`) never fills an order, whatever its `type`.
  It vanishes like an unordered item ([stations](stations.md)).

## The conveyor gate (29 Dec 2026)

`Conveyor Gate.prefab` is the gate in Prototype. It is three hand-loaded belts
([conveyors](conveyors.md#hand-loaded-belts)) running into the small hole in the glass booth, with the
`DeliveryGate` and its box trigger inside the tunnel. An item counts only once the belt has carried it
through the hole, about 1.3 s after it is put on. The belts sit low, so an item can be put down on them. The round booth around it is just the room, with its
doors open. The belts need the material whose stripes match the gate's angle (`ConveyorBelt_GateLeft`,
`_GateRight`). Level1–4 still use `Gate Cylinder`.

Checked in Play on both gates: an item whose tag doesn't match the order paid 0, and an exact match
paid 10.

## Several gates

A level can have more than one `DeliveryGate` (Fitra, 22 Dec 2026: levels will use two). The code
doesn't care how many: each gate runs **its own orders** on the level's rules, so two gates make
twice the orders. Tune `orderInterval` / `maxOrders` (per gate) for that.

- **`number`** (serialized on the gate, 1 by default) tells gates apart. Each gate in a scene needs
  its own; the validator errors on a duplicate. Set it on the gate in the scene.
- **Number sign:** `Prefab/UI/Gate Sign.prefab`, a world-space canvas holding the same
  `Prefab/UI/Gate Tab.prefab` the order cards use, so restyling the tab changes both. It sits on the band at the top of the booth, over the door, and is fixed to the gate's own
  rotation, so it faces the way the door does. It's authored inactive. `DeliveryGate.Start`
  shows it only when the scene has **more than one gate**, so single-gate levels look as before. At first it floated above the roof, which put it off the
  top of the screen and behind the order cards.

**What went with the dispatch booth** (16 Dec 2026): the dispatch button, the trapdoor, the door
animation, `Hold Centre` and the monitor's `Order Screen`. The doors are authored open and nothing
turns them now. These assets are still on disk, unused: `Prefab/Decoration/LuggageButton_Body.asset`,
`LuggageButton_Cap.asset` and `Gate Cylinder_Hole.asset`, and `Material/World/Dispatch Button Cap.mat`
and `Trapdoor Hole.mat`.

**The main menu's `Gate.prefab` is decoration.** Its colour `Gate` script was deleted. `Gate Point`
keeps its trigger box, but nothing listens to it.

## Order rules (LevelConfig)

| Field | Default | Meaning |
|---|---|---|
| `orderItems` | Luggage, Box | which items an order may ask for (picked at random) |
| `orderTime` | 35 s | how long an order stays up (Level3/4: 60 s) |
| `orderInterval` | 10 s | time between new orders |
| `orderMinGap` | 1 s | shortest wait between an order leaving (filled or run out) and the next one arriving. A cleared board waits only this long |
| `maxOrders` | 5 | most orders up at once, **per gate**. `GameHUD` has 8 cards, so two gates need a max of 4, or two more cards |
| `orderWrapChance` | 0 | share of orders that want the item wrapped, 0 to 1. Prototype: 0.5. Above 0 the level needs a wrapping machine |
| `orderTagChance` | 0 | share of orders that want a VIP tag, 0 to 1. Prototype: 0.3. Above 0 the level needs a tag machine |
| `scoreCorrectDelivery` | 10 | points per filled order, wrapped or not |

**How many are really up:** about `orderTime / orderInterval`, rounded up. At 35 s and 10 s that's 4;
at 60 s (Level3/4) it reaches the cap of 5. On 27 Dec 2026 Fitra found 10 s with no gap spammy, tried
15 s, and settled on 10 s with the 1 s gap.

Every item in `orderItems` must come out of the level's `luggagePrefabs`, or orders for it can never
be filled. **The level validator checks this**, and it also checks that the scene has a
`DeliveryGate` with a trigger on its own object, that gate numbers are unique, and, with
`orderWrapChance` or `orderTagChance` above 0, that the scene has that machine and an input station that
hands out its material.

## The order cards

`GameHUD/Orders`, top-left: eight `Order Card`s hanging from the top of the screen, each showing the
item, what it still needs (a tag, a wrapper), its gate and a timer bar. `OrderPanel`
finds every `DeliveryGate` and gives each order its own card on `OrdersChanged`; the card runs its own
timer bar and motion. See [game HUD](../scenes/game-hud.md#order-cards).

## Scoring

**Score = `scoreCorrectDelivery` × orders filled.** Nothing subtracts points. Every filled order is
one `RoundScoreContext.TryRecordDelivery`, so the delivery count is the number of orders filled.

> **Scoring has no safety net.** There are no tests in this project, and a scoring bug is
> invisible during playtesting: the game just feels unfair. Re-check the numbers by hand when you
> touch `DeliveryGate`. Star thresholds are 30 / 60 / 90 on Prototype (3 / 6 / 9 orders, for the
> publisher build) and still 90 / 180 / 300 on Stage 1–4 (9 / 18 / 30 orders in
> 120 s) and haven't been tuned for this flow.

Checked in Play (16 Dec 2026, Prototype): a box dropped into the booth with a box order up took
the score from 0 to 10 and filled the order. A luggage with no luggage order up vanished and left
the score at 10. With tags (22 Dec 2026, both gates asking for luggage): untagged into Gate 2 →
0, Gate-2 tag into Gate 1 → 0, Gate-2 tag into Gate 2 → +10.

## ScoreBoard

`ScoreBoard` has no `MonoBehaviour`, scene, or UI dependency. It tracks the team score (clamped at
zero) and the team's delivery count. `RecordDelivery` increments the count and then applies the
score through `ApplyScore`. There is no per-player score (cut 20 Oct 2026).

`RoundScoreContext` binds the active board for the round. The gate calls `TryRecordDelivery`, and
that is the only way the score changes. It unbinds when the round ends, so a late object can't
change a finished result.

## Round flow

```text
resolve LevelConfig -> reset ScoreBoard -> publish initial time
  -> timeScale 0; waits for the loading transition to clear
  -> timeScale 1: belts run, while bags, players and gates wait on IsWaitingToStart
  -> opening shot: the camera zooms in (CameraIntro, 5 s), with no UI on screen
  -> 3/2/1 countdown on unscaled time
  -> RoundStarted (IsWaitingToStart off, SFX + music)
  -> timer and scoring
  -> EndRound at zero (timeScale 0, Time's Up SFX, music fades out over 1.25 s)
  -> GameResult -> ProgressionService + RoundEnded
```

`GameManager` owns round state and input, and holds no HUD or ambient-decoration references. The
shared `System/Pause` action toggles pause only after start and before end. Scene transitions go
through `SceneLoader`, which resets `Time.timeScale` to 1 just *before* activating the new scene,
so the round's `StartRound` freezing time in `Start` sticks. The cloud transition keeps covering
the level for about 1.4 s after it activates, so `StartRound` waits for `SceneLoader.IsLoading` to
clear before it plays the opening shot ([camera](../services/camera.md#cameraintro--the-opening-shot))
([services](../services/scene-loading.md#the-cloud-transition)).

## Events and result

`GameManager` publishes score, time, countdown, round start, pause, and round end.
`ScoreBoard` owns its finer-grained score and delivery events. `GameHUD` consumes only the
presentation-facing ones. Presenters listen to gameplay state and never own rules, so visuals can
be swapped without touching a mechanic. `OrderPanel` follows the same rule with `DeliveryGate`.

`GameResult` carries level ID, team score, deliveries, and earned stars. `ProgressionService`
records it; see [services](../services/save.md).

## History

- **Until September 2026:** colour flights. The old `Gate` scored each bag on entry and bounced
  wrong colours.
- **19 Oct – 16 Dec 2026:** `DispatchGate`, Crashout-Crew style. Bags were loaded into the booth,
  a button sent the flight, the floor opened, and the flight paid
  `(10 × bags + 1 × seconds left) × combo`.
- **27 Dec 2026:** `Gate Manifest Signage`, the old order monitor (blank since the reset), was removed
  from every level and its prefab deleted. Its mesh is still in `Model/Level/level1.fbx`.
- **16 Dec 2026:** reset to Overcooked-style orders (this file). Colour, wrapping, paint and every
  machine were deleted with it. `f349f28` is the last commit with the old systems.
