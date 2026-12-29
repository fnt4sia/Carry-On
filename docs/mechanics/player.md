# Player

**Scripts:** `MainMenu/PlayerSystem.cs`, `MainMenu/DebugAutoJoin.cs`,
`Game/Player/{PlayerSpawner, PlayerMovement, PlayerSmoothing, PlayerGrab, HoldPose, PlayerHandIK, JointBreakHandler,
PlayerIndicator, PlayerRingIndicator}.cs`
**Prefabs:** `Assets/Prefab/Character/{Annie, Bun Jovi, Scannor, ZipZub}.prefab` — all feel values
are serialized per prefab (the four currently share Annie's tuning; they were cloned from her).

One to four players share a screen. Everything a player *is* — body, movement feel, grab rules,
animator — lives on that player's character prefab.

## Joining

Joining is polled only in `MainMenu`, because one physical keyboard is shared by two schemes:

| Join input | Scheme | Gameplay half |
|---|---|---|
| Space | `KeyboardLeft` | WASD, Left Shift, E, F |
| Right Shift | `KeyboardRight` | arrows, Right Shift, `/`, L |
| gamepad South (A / Cross) | `Gamepad` | one unpaired gamepad, whole |
| gamepad North (Y / Triangle) on a pad already in use | `GamepadLeft` + `GamepadRight` | that pad, halved — see below |

A keyboard scheme is free when no current player uses its scheme name; a gamepad is free when no
player has paired that device. `LastJoinFrame` stops a join press from also submitting a menu
button in the same frame. That only works because `PlayerSystem` runs at execution order `-1100`,
ahead of the `EventSystem` (`-1000`): at the old `-100` the click landed first, so the second pad's
join press opened New Game and the third picked a save slot.

**Tested with four virtual pads (10 Nov 2026), not yet with four real ones.** Four whole pads, and
three pads with one split, each joined, flew the map, played Level1 and came back with every
player on the device they joined with. Three things that test fixed:

- the join press clicking the menu (above);
- **Pause only answered to player 1.** Player 1's `PlayerInput` runs on the shared
  `GameInput` asset itself and masks it to that player's scheme and devices, so `GameManager` now
  reads `System/Pause` off its own copy of the asset;
- **players came back from the map on the wrong pad.** A re-enabled `PlayerInput` pairs to the
  first gamepad nobody else holds, not to the one it joined on, so the right half of a split pad
  landed on another player's pad, and whole pads swap characters whenever join order differs from
  plug order. `PlayerControlSchemeKeeper` now puts back the joined devices as well as the scheme.

A pad that disconnects leaves its seat reading `PAD` with no number and comes back to the same
player when it reconnects. There is still no way to leave the lobby once joined.

### Splitting one pad between two players

Overcooked-style, added September 2026. Pressing **North** on a pad that one player is already
using whole hands that player the left half and joins a second player on the right half of the
**same device** — the same trick the two keyboard schemes have always used, since the Input System
is happy to pair one device to two users.

| | `GamepadLeft` | `GamepadRight` |
|---|---|---|
| Move | left stick | right stick |
| Grab | left shoulder | right shoulder |
| Dash | left trigger | right trigger |
| UseStation | left stick press | right stick press |

`Pause` and the whole stage-select map work from either half, so those bindings just gained the two
new groups rather than being duplicated.

`PlayerSystem.SplitPad` switches the sitting player's scheme with `SwitchCurrentControlScheme`
**before** joining the partner, and switches it back if that join is refused (roster full), so a
refused split can never leave a player holding half a pad with nobody on the other half. Splitting
a pad is one-way: there is no un-split, because nothing in the lobby can drop a player yet.

> **Verified** in Play mode against a virtual pad: South joined one player on the whole pad, North
> split it into `GamepadLeft` + `GamepadRight` on the same device, and each half then read its own
> stick and its own shoulder. **Not verified on real hardware** — trigger and stick-press feel, and
> what a real pad's North button is called on a PlayStation or Switch layout, still need a
> playtest.

`PlayerSystem` owns a persistent `PlayerInputManager`. Joined player objects, paired devices,
control schemes, and `playerIndex` values survive every menu and scene transition. Always use
`PlayerSystem.Instance.Manager` rather than finding a manager in the scene.

### Which body spawns

Bodies are handed out in **join order** from `PlayerSystem`'s **Character Prefabs** roster on
`Assets/Prefab/Manager/PlayerSystem.prefab`: player 1 gets element 0, player 2 element 1, and
so on, wrapping around when players outnumber entries. The roster is `[Annie, Bun Jovi,
Scannor, ZipZub]` (August 2026 model drop — the new-style Annie replaced the old one in place,
same prefab GUID; ZipZub joined September 2026), one body per player slot. Use that roster
field — not the manager's own *Player Prefab*, which Unity hides while Join Behavior is *Manual*.
The copy that actually boots is `Assets/Resources/Runtime/PlayerSystem.prefab`, a variant of the
Manager prefab with no roster override — edit the roster on the Manager prefab.

`PlayerSystem.JoinPlayer(scheme, device)` is the single join entry point — it swaps
`PlayerInputManager.playerPrefab` to the next roster body right before each
`manager.JoinPlayer` call. Lobby polling and `DebugAutoJoin` both go through it; anything else
that joins a player must too, or every player gets whichever body was assigned last.

`Ramp Agent Body.prefab` is still in `Assets/Prefab/Character/` but **nothing references
it** — dead weight, not a fourth shipping body.

Each character prefab is the same component stack cloned from Annie; the model lives on a
child named `Model` (a nested instance of that character's FBX), and the **Animator sits on
`Model`, not the prefab root** — the FBX clips bind bone paths relative to it.
`PlayerGrab`/`PlayerMovement` reach it through their serialized `animator` fields.

### Adding a body

Every body so far shares one Rigify `DEF-` skeleton, so a new one is a copy job, not a rig job:

1. FBX in `Assets/Model/Characters/<Name>/Model/`, textures in `<Name>/Textures/`. Importer:
   Scale Factor **5**, Generic, No Avatar, the same clip list and loop flags as the others (the
   artist's take names can drift — ZipZub's jog take is `AN_2-jog_loop`, renamed to `AN_2-jog`
   on the importer). Materials copied from an existing body's (URP Lit + `_BaseMap`) into
   `<Name>/Materials/` and remapped on the importer. If the armature node isn't named `root`, add
   its paths to `UpperBody.mask` too, or the throw layer moves nothing ([animator](animator.md#layers)).
   Swapping a body's FBX in place: `PrefabUtility.ReplacePrefabAssetOfPrefabInstance` with
   `ObjectMatchMode.ByName` keeps the `Animator` and every bone reference, but drops the `Model`
   name — rename it back.
2. Copy an existing controller to `Assets/Animation/<Name>/<Name>.controller` and swap the
   seven motions to the new FBX's clips — the graph stays identical.
3. Copy an existing character prefab, replace the `Model` child with the new FBX (identity
   transform, add an `Animator` with the new controller, no avatar, no root motion), then
   re-point `PlayerGrab.animator`, `PlayerMovement.animator` and `PlayerHandIK`'s eight arm and
   four spine bones at the new Model.
4. Add it to the roster. A value diff against Annie should differ only in the controller.

If the new skeleton's proportions differ from the table under [Hand IK](#hand-ik), the capsule,
`GrabAnchor` and IK values need a real look instead.

### Shared input asset

`Assets/InputAction/GameInput.inputactions` is the single action source:

- `Player`: Move, Dash, Grab, UseStation
- `System`: Pause
- `Map`: Move, Confirm, Back

Joining stays raw-device polling because of the two keyboard schemes. Gameplay, pause, and map
navigation never construct their own actions in code.

## Spawning

Each gameplay scene has a `PlayerSpawner` with up to four ordered spawn transforms. On scene
start it sorts active `PlayerInput` objects by `playerIndex`, reactivates them, and moves each to
the matching point. `MovePlayerToSpawn` also serves hazard respawn, and zeroes velocity before
teleporting. If an index has no point, the spawner falls back to point 0 and warns — author four
valid points even if you usually test with two players.

## Indicators

Two pieces of art say which body is yours. Both are nested prefab instances on every
character prefab, and both take their colour from one palette so they can never disagree
about who is 1P.

| | Pin | Ring |
|---|---|---|
| Prefab | `Assets/Prefab/UI/Player Indicator.prefab` | `Assets/Prefab/Character/Player Ring.prefab` |
| Script | `PlayerIndicator` | `PlayerRingIndicator` |
| What | world-space canvas "1P" tag over the head | eight flat segments on the floor |
| Lifetime | shrinks away `gameplayShowSeconds` (3s) into a round | up for the whole game |

**Pin.** Forced onto the `WorldUI` layer, so the overlay camera draws it over level geometry.
Its height comes from the `SkinnedMeshRenderer` bounds, **not the capsule** — every body shares
one capsule that stops at the skull, so Annie's hat and Bun Jovi's ears would poke through a
capsule-derived height. It copies the camera's rotation rather than aiming at the camera:
aiming tilts pins near the screen edge and the perspective skew reads as a stretched sprite.
The hide timer restarts on every `sceneLoaded` (the player object persists, so `Awake` fires
once for the whole run) and only counts down when a `GameManager` exists — in the lobby the
pin never hides.

**Ring.** One shared material, `Assets/Material/World/PlayerRing.mat` (URP Unlit, transparent),
tinted per player through a `MaterialPropertyBlock` — nothing is cloned and no material leaks.
`alpha` is 0.85 (0.35 until 29 Dec 2026): from Prototype's steep camera the ring is what finds a
player. The body mesh sits on the `Player` layer, which is what the [Soft Look](../look.md#the-soft-look-prototype)
outline draws; a new character needs that too. It spins at `spinSpeed` (45°/s) written as a **world** rotation, so it turns
steadily instead of swinging every time the body does, and it sits at the collider's
`bounds.min.y` plus `groundOffset` so it stays on the floor without z-fighting.

Each segment is 0.55 long against a 0.887 arc. The overlap is on purpose in reverse: the bars
used to be 1.0 and butted into a solid octagon, which made the spin invisible. **If you close
those gaps, the ring stops reading as moving.**

`PlayerIndicator.CurrentColor` is the single source of truth. The palette is serialized only on
the pin prefab; `PlayerRingIndicator` resolves the pin at `Awake` through the shared
`PlayerInput` and reads that property each frame. Nothing on the ring is wired by hand, so the
same prefab drops onto any body.

> Before September 2026 the ring was a loose `Indicator (1)` object hand-built out of cubes on
> Annie and Bun Jovi only — Scannor had none, and the two that existed had each other's
> materials baked in (Annie, player 1, wore `Player2Indicator.mat`). `Player1Indicator.mat` and
> `Player2Indicator.mat` are now unreferenced.

## Movement and dash

Movement is camera-relative and position-driven. `Update` reads the `Move` and `Dash` actions;
`FixedUpdate` smooths velocity, clamps it against walls, moves the transform, and turns toward
the travel direction.

`PlayerMovement` owns normal speed, rotation speed, carry rotation multiplier, smoothing, dash
distance, dash clip duration, and cooldown as serialized fields on the character prefab.

**Feel numbers** (27 Dec 2026, Fitra: not as satisfying as Overcooked). The body used to turn far slower
than it moved, so a reversal ran backwards for half a second, and it slid 1.3 m after letting go.

| Field | Was | Now | Measured in Play |
|---|---:|---:|---|
| `rotationSpeed` | 4 | 16 | facing within 20° of a 180° turn: 0.54 s → 0.13 s |
| `movementLerpSpeed` | 0.15 | 0.3 | near full speed: 0.30 s → 0.15 s; slide on stop: 1.34 m → 0.67 m |
| `grabRotationSpeedMultiplier` | 1 | 0.6 | turning with an item is a bit heavier: 180° in 0.23 s |

**Wall-slide sweep.** Transform motion has no continuous collision sweep, so both the player
rigidbody and any carried luggage body run `SweepTest` along the proposed delta. Static,
kinematic, or heavier collisions remove only the into-wall component from displacement and
velocity, so the player slides instead of sticking. Triggers and lighter dynamic props don't
block movement.

**Only near-vertical surfaces count as walls.** The sweep returns early when `hit.normal.y > 0.5`,
because a surface facing mostly upward is a floor, a ramp, or the lip of a low platform. The
check used to flatten the normal and compare it against ~0 instead, which was wrong: flattening
a near-flat hit like `(-0.09, 0.99, -0.09)` leaves a small horizontal component that normalises
to a *full-strength* wall normal and cancels the entire move. That is what stopped players dead
when stepping between rotating platforms, and only intermittently — a non-kinematic body with
`defaultContactOffset` 0.01 rests somewhere in a 0.005–0.05 penetration band that varies step to
step, and only part of that band produced the bad hit.

The `Ground` tag is an earlier, weaker workaround for the same problem and is now largely
redundant. It is checked on **`hit.collider`**, so it must be on the object that owns the
collider — tagging a parent does nothing. Level 2 has nine `Ground` overrides applied by hand,
three of them on rotating-platform *roots* where they never took effect.

**The held item moves and turns with the player.** While carrying, the controller records
`grabAnchor.position` and the body's rotation before its step, then moves the item with the anchor and
turns it around the anchor by as much as the body turned (27 Dec 2026). The joint corrects whatever
pitch and roll is left. Before, only the movement was passed on and the joint had to do the turn: a box
trailed up to 97° behind the body at the old turn speed, 144° at the new one, and took a second to
swing back.

**Except against a wall.** If the turned item would end up inside something that doesn't move
(`HasRoomToTurn`), that step only moves it and the joint does the turn, giving way as it always did.
Without that check, turning toward a wall pushed a box out the other side of it.

**Drawn between physics steps** (`PlayerSmoothing`, 25 Dec 2026). The body moves at 50 Hz, so at a
steady 60 fps every sixth drawn frame showed no movement at all: about ten hitches a second, measured.
`Rigidbody.interpolation` can't help, because writing `transform.position` (the player) and
`MovePosition` (the held item) both cancel it. The component draws the player and the item they hold
part-way between their last two steps, and puts the real poses back, with a `Physics.SyncTransforms`,
before the next one, so nothing in `FixedUpdate` sees a drawn pose. Without that sync the restored pose
would overwrite the held item's `MovePosition`. Items nobody holds use Unity's own `Interpolate`;
`Luggage` switches it as an item is picked up and let go.

**Nothing launches a player** (19 Oct 2026). Since movement teleports the transform, the
rigidbody's own velocity is only ever an outside shove, and nothing used to clear it: a bag
slamming into a player, or the bridge collider (below) being pushed out of a pile, flew them
across the hall. `DropOutsideShove` now runs first in every `FixedUpdate`: it zeroes the
horizontal velocity and caps the upward speed at 1 m/s. Falling is untouched, and physics can
still lift the body one step at a time, so ramps and low platforms still work.

**Dash** is one burst of `dashDistance` (3 m) on top of walking, spent over the slide clip
(`dashClipDuration`, 0.25 s) as a sine bump: it rises through the dip, peaks at the lunge and is gone
as the clip lands ([animator](animator.md#the-dash-clip)). The burst is added to the walking
velocity, not fed through its 0.15 lerp — until 3 Dec 2026 it was a 2× speed *target* for 0.15 s,
which the lerp never reached, so the dash added ~1 m and felt like nothing. It goes along the body's
**facing**, so it works from a standstill and bends with the turn. Measured in Play: 2.94 m from a
standstill, and a carried bag stays on the joint (offset moved 2 cm). The wall sweep clamps it like
walking. Duration and cooldown use scaled gameplay time, so pause freezes them.

**Foot dust is the `WalkSmoke` particle system** on each character's root: cloud meshes left in world
space, 0.4–2 per metre travelled, shrinking away over 0.4–0.8 s. It's driven by distance alone, so
standing still emits none, and starts, turns and dashes get no extra.

**Bubble VFX** is the older, code-driven trail in `PlayerMovement`. It's off on all four bodies
(`bubblePrefab` is empty); only the unused `Ramp Agent Body` has it set. It uses a per-player object pool. Each bubble moves, shrinks, and fades through a
`MaterialPropertyBlock`, then returns to the pool — no material is cloned, nothing is destroyed
per emission. `bubbleSpawnOffset` is per-prefab because bodies put their pivot in different
places (Annie's is at the feet).

Persisted players are inert outside a gameplay scene, detected through the active `GameManager`,
and reacquire the scene camera after each load.

## Grab, carry, and throw

Grab is bound to **E** (and `/` for the second keyboard player). One Grab action covers pickup,
hold-to-charge throw, and quick drop. Delivering needs no button: carry or throw the item into the
gate ([delivery](delivery-and-scoring.md)).

**Grab is also the station button** (16 Dec 2026). `ProcessStationInput` runs first. Near a
`Station`, E puts in the carried material or item, holding E works a stocked station, and E takes
an item off. Near an `InputStation`, E empty-handed takes a fresh material. When it acts it uses up
the press, so a station never starts a throw charge. The full table is in [stations](stations.md).
UseStation, on **F**, only pulls levers.

**Detection.** `Physics.OverlapSphereNonAlloc` searches the configured luggage layer around
`grabPoint` with one shared 32-collider buffer. A ray to the rigidbody centre rejects targets
hidden behind geometry, then the nearest valid `Luggage` wins; an item sitting on a station is
skipped (`IsOnStation`).

**Ownership.** Pickup force-drops any existing grabber, so exactly one player holds an item at a
time — that's the stealing mechanic. `lastGrabber` persists after release so a thrown delivery
still credits the thrower. `GetPlayerIndex()` reads the live `PlayerInput.playerIndex`.

**Where the item sits** (25 Dec 2026). `HoldPose` works it out from the item's size, so a new item
needs no setup: one narrower than the hands (Wrapper, Tag) sits between them, a wider one (Luggage,
Box) rests against the palms. Big ones are held higher than half their longest diagonal, so they can
always turn upright: at half their height, luggage knocked past 28° on the way off a station jammed a
corner on the floor and stayed crooked. It gives a carried
and a lifted spot, and `PlayerGrab` moves `GrabAnchor` and the joint's anchor between the two over
`liftTime` while a throw charges. `PlayerMovement` calls `StepLift` inside its own step, so the lift
goes through the same `MovePosition` as walking. Its numbers are constants, not prefab fields: they
fit the carry clip on the rig all four bodies share.

**Carry setup** (27 Dec 2026). A `ConfigurableJoint` turns the item upright over `grabAlignDuration`, back or
front first, whichever is nearer. Meanwhile it's held by its **middle**, as far out as it reaches at that
angle (`HoldOffset`), so it can't turn through the body. Once it has stayed straight for 0.2 s it's held by
its **near side**, which gives way at walls; held by the middle, walls pulled items through. A runtime bridge collider spans player
and luggage so the carrier can't walk through the held item, while collisions with the held item
itself are ignored until release. The bridge is part of the player's rigidbody, so it **switches
on only once nothing else is inside its box** (`IsBridgeBlocked`). Grabbing a bag from under
others used to switch it on inside the bags on top; pushing it out of them launched the player
about 32 m in a repro of that grab (the bags on top still get shoved off, which is fine). The
joint itself never pushes the player: it hangs off `GrabPoint`'s kinematic rigidbody. Joint limits, springs, dampers, maximum forces, projection, and
break thresholds are the `joint…` fields on `PlayerGrab`. `JointBreakHandler` performs a clean
forced drop if Unity breaks the joint (force 15000; at 10000 pushing luggage into a wall dropped it).

**Throw and drop.**

- Release before `throwMinHoldTime` → drop.
- Hold longer → the item is lifted in front of the face and thrown a set **distance**
  (`throwMinDistance`–`throwMaxDistance`, metres ahead of the player to its first landing on level
  floor). `ThrowVelocity` works the speed out from that, so **mass and size don't matter** (25 Dec
  2026). It used to be an impulse, and a 2 kg tag left 15× faster than a 30 kg suitcase.
  `throwMinRise`/`throwMaxRise` set how high the arc goes. Measured first landings, all four items:
  6.5–6.7 m at 0.3 s of hold, 19.6–19.9 m at 0.8 s, 49.3–49.6 m at full.
- What happens after the landing is plain physics, so items slide or tumble on by different amounts
  (0.8 s hold: Tag 0 m, Box 2 m, Wrapper 3 m, Luggage 7 m). The Wrapper's *Angular Damping* is 10
  because its round collider otherwise rolled more than 25 m further.
- A lifted item overlaps the player's capsule, so after a throw they collide again only 0.3 s later.
- Charge feedback — the arrow child, the looping buildup SFX, and the `isThrowing` throw
  pose — starts only once the press outlives `throwMinHoldTime`, so a quick tap reads as a
  plain drop with no wind-up (changed 2026-07-27; it used to start on press).
- The arrow lies flat on the floor just outside the player ring, Overcooked-style (19 Oct 2026;
  it used to float 2.4 m up and reach about 5 m out). It is the body's `Arrow` child: the
  `UI/Gameplay/YellowArrow` sprite plus an `Outline` child, the white sprite tinted navy, so it reads
  on the white walkway too. Both sprites import with their pivot at the tail and 1 unit long. The
  arrow grows forward from 1.4 to 1.8 units while charging (`ArrowMinScale`/`ArrowMaxScale`) and is
  1.5× wider than the sprite's own proportions (`ArrowWidthScale`, 19 Oct 2026, so it reads at a
  glance). Its tail stays at 1.15 units ahead (`ArrowMinZPos` = `ArrowMaxZPos`), 0.03 off the floor
  (`ArrowHeight`). The values are the same on all four bodies.

**UseStation** works a [lever](hazards.md#lever) with the same non-allocating buffer and
`grabRadius`, so that one field is the reach for grabbing and levers alike.

`OnDrawGizmosSelected` draws the grab radius and the clear/blocked rays — useful when tuning
layers and geometry.

## Hand IK

The pose is a clip: the controller's `Carry` state while holding, the wind-up while charging
([animator](animator.md#carrying-and-throwing)). `PlayerHandIK` only closes the last gap to the item.
Unity's `OnAnimatorIK` needs a Humanoid avatar and this rig is Generic with no avatar, so the
two-bone solve is written by hand.

It runs in `LateUpdate`, after the Animator, and writes the clavicle, upper arm, forearm and hand.
The Rigify twist bones (`DEF-upper_arm.R.001`, `DEF-forearm.R.001`) are children, so they inherit the
correction untouched. `PlayerGrab.GetWristTarget` says where each wrist goes, measured from the item
itself, so the hands stay on it when it sways.

**Running lean.** The jog leans back about 0.45 m, which pulls the hands off the item. While running
with one, `runLean` (18°) tips the `chest` bone (`DEF-spine.001`, not the hips) forward. 0 turns it off.

Measured on 25 Dec 2026, wrist to target: standing 0–0.06 m, running about 0.2 m (0.27 at worst),
lifted 0–0.1 m (0.22 at worst, running with a small item). The arm is only **0.84** long, which is why
the item is held close: at the old distance the grip was about 1.45 from the shoulder.

### All four bodies are one rig

Annie, Bun Jovi, Scannor and ZipZub share the **same skeleton at the same proportions** —
shoulder `2.358`, head bone `2.681`, feet `0.182`, identical on all four. Only the silhouette
differs: Annie's hat and hair reach `4.27`, Bun Jovi's ears `4.89`, Scannor's bare head `3.84`,
ZipZub's UFO head `3.44`. ZipZub's rig also carries 45 extra `A_*` bones under `DEF-head` — the
alien pilot in the UFO. Its clips animate them; nothing in code touches them.

Because of that, **every gameplay value on the four prefabs is identical, deliberately** — the
capsule included (`height 3.85`, `center y 1.925`, `radius 0.726`). A capsule sized to each
mesh would size it to hair and ears, giving Bun Jovi a collider `1.2` taller than Scannor's for
the same body, so one character would be stopped by gaps another walks through. `3.85` wraps
every body (Scannor's mesh is the tallest bare skull at `3.839`) and sits below the `4.11` top
the game originally shipped with, so it cannot collide with anything the old capsule cleared.
Hair, hat and ears intentionally poke above it.

> If you change a feel value — speed, grab radius, joint spring, capsule — **change it on all
> four prefabs.** (Ring and pin are the exception that proves the rule: they are nested
> prefabs now, so editing one asset covers every body.) They are meant to be interchangeable
> bodies, not balance variants. A diff of every serialized property across the four should
> differ only in the Animator's controller.

`maxReach` covers the moments of the run when the target is still too far: it is clamped onto
`maxReach × armLength`, so the arm reaches with the elbow bent. **Never let the raw solve chase an
untouchable target at full extension — it locks the elbow straight and swings the whole arm every
frame, which reads as a throw pose that never ends.** That was a real shipped bug, fixed 2026-07-26.
`elbowHint` on each arm steers which way the elbow folds.

## Animator
The graph — its two layers and mask, the dash clip, and the lobby-only rare idle — is in
[animator](animator.md).
