# Stations

**Scripts:** `Game/Stations/{Station, InputStation, StationMaterial, WrappingMachine,
TagMachine}.cs`, `Game/UI/StationDisplay.cs`, the station part of
`Game/Player/PlayerGrab.cs`
**Prefabs:** `Prefab/Station/{Wrapping Machine, Wrapper Input Station, Wrapper, Tag Machine,
Tag Input Station, Tag}`. The four stations use the artist's models (25 Dec 2026, below). The two
materials you carry, `Wrapper` and `Tag`, use `Model/Object/StationObject_V1.fbx` (26 Dec 2026).

Three pieces, Overcooked-style (Fitra, 16 Dec 2026):

| Piece | Script | What it is |
|---|---|---|
| **Station** | `Station` | where something is done to an item. It holds one item at a time, and every use costs one material |
| **Input station** | `InputStation` | the supply box for one station's material, like Overcooked's ingredient crate. It never runs out |
| **Material** (the input station's object) | `StationMaterial` + `Luggage` | a real 3D object you carry to the station and put in. One material is one use |

## How it plays: all on Grab (E)

```text
at an input station, empty-handed  E        -> a fresh material appears in your hands
at a station, carrying its material E       -> the station is stocked for one use
at a station, carrying an item      E       -> the item goes on the slot (with or without material)
at a station with an item, stocked  hold E  -> progress fills over workTime (2 s); let go and it's kept
                                             -> done: Process() runs, the material is used up
at a station, item done             E       -> take the item off
at a station, item on, NOT stocked  E       -> take the item back off (it can't be worked)
```

- The item can go on before the material, but it can't be worked until the material is in. That
  is the "can put it on, can't use it" rule.
- One material, one use. It's consumed when a use finishes, not when it goes in, so a station
  stocked ahead of time stays stocked until someone works it.
- A station takes only its own material. Carrying the wrong one, or an item onto a full station,
  makes E fall through to the normal drop, so the thing lands at your feet.
- Progress is kept if you let go, and two players can work one station at once (2× speed).
  Walking out of reach ends the session too.
- An item on a station is kinematic and flagged `Luggage.IsOnStation`. Normal grabbing skips it,
  so the only way off is through the station (E).
- An item just taken off passes through its own machine for 0.6 s (`Station.LetThrough`). It used to catch
  on the pole or the monitor on its way out and come off tipped over.

## The structure

**`Station`** holds the rules: `TryAddMaterial`, `TryPlace`, `AddWork`, `Take`. It exposes
`HasItem`, `IsStocked`, `IsDone`, `CanWork`, `Progress01` and a `Changed` event. Serialized:
`requiredMaterial` (a material prefab), `itemSlot` (where the item sits) and `workTime` (2 s).

**Each real station subclasses it** and overrides:
- `Process(Luggage)`: what the station does to the item once a use finishes. The base class
  does nothing, so a plain `Station` works as a test rig.
- `CanAccept(Luggage)`, optionally: which items it takes. The base takes anything that isn't a
  material.

**The working animation is a clip that follows the progress** (29 Dec 2026). `Station.workAnimator` is an
optional `Animator` whose controller has one state, and that state's clip is one whole use. The station
sets the clip's time from `Progress01` instead of letting it play, so it stops when E is let go, carries
on from the same spot, and runs twice as fast with two players. The clip's length doesn't matter.
- An item on the slot follows `itemSlot` every frame, so a clip can move the item by animating the slot.
- To animate another station: make the clip and a one-state controller in `Animation/<Station>/`, add an
  `Animator` to the prefab root (culling *Always Animate*), and drag it into `Work Animator`. No code.
- End the clip in its starting pose, or the slot jumps back when the item is taken.

**Materials match by prefab, not by enum.** `InputStation.material` and `Station.requiredMaterial`
point at the same prefab. `Dispense` stamps each copy's `StationMaterial.Source` with that prefab,
and the station compares them. A new material therefore needs no code: make its prefab and drag it
into both. A material placed straight in the scene has no `Source` and fits no station; they only
come from input stations.

**A material prefab** needs a `Luggage` component (`StationMaterial` requires it), so it's carried,
thrown, steered by belts and outlined like any item. It also needs a `Rigidbody`, a collider and
the `Luggage` layer, so grabbing can find it. It **never fills an order**: `DeliveryGate` skips
anything with a `StationMaterial`, and one thrown into the gate just vanishes. Materials aren't
pooled. `Dispense` instantiates them and `DestroyLuggage` destroys them.

`Dispense` calls `Luggage.Initialize` at once. If it left that to `Luggage.Start` a frame later,
`Start` would clear the grabber list just after the player took it.

**`PlayerGrab.ProcessStationInput`** runs before normal grabbing, so a station press never starts
a throw charge. It finds the nearest `Station` or `InputStation` in reach with the same
`grabPoint` + `grabRadius` sweep as grabbing, so each needs a collider. Empty-handed, a station
holding an item wins over an input station. UseStation (F) still only pulls levers.

**`StationDisplay`** drives `Prefab/UI/Station Display`, the world-space sign nested in each machine
(29 Dec 2026). Input stations have none (Fitra). Each sign is an icon on a white circle:

- **Needs material:** the wrapper or tag icon, while the station has none.
- **Needs an item:** the box icon, while nothing is on the station. It shares a row (`Needs`) with the material
  icon: an empty station shows both, and each goes once its thing is there.
- **Working:** a red pie of the work left, which empties clockwise and stays put when E is released.

Everything is authored in the prefab; the script only shows, hides and fills. It copies the camera's
rotation. The sign sits over the **back** of the machine (+Z, its position is on the machine prefab), so the
machine stays in view, and it turns with the machine. Any higher and the order cards cover it.

**Validator:** each `Station` needs a `requiredMaterial` that some `InputStation` in the scene hands
out (error) and an `itemSlot` (warning). Each `InputStation` needs a material.

Checked in Play (16 Dec 2026, Prototype, real E key events on P1, throwaway Play-mode rig): all
eight steps above pass. Progress read 0.50 one second into the hold, so `workTime` 2 s is right.

## The models (25 Dec 2026)

`Model/Environment/Station/Updated_Station.fbx` holds all four. Its one material, `AIRPORT.001`, is
remapped to `Model/Level/AIRPORT.001.mat`, the one Level1 uses.

| Part in the FBX | Prefab | Scale |
|---|---|---|
| `Wrap Station` + child `Wrap Station Turntable` | `Wrapping Machine` | 0.6 |
| `Gate Tag Station` | `Tag Machine` | 0.6 |
| `Input Wrap Station` | `Wrapper Input Station` | 0.4 |
| `Input Tag Station` | `Tag Input Station` | 0.4 |

- Each prefab has a `Model` child that carries the scale, the re-centring offset (the parts are
  exported about 90 m off their pivots) and a 90° turn, so the **button panel faces the prefab's
  front (−Z)**. The mesh under it keeps the FBX's own rotation and scale.
- The meshes carry the [outline](../look.md#outlines) as their second material; give a new station the same. They
  are on the `Station` layer (11), which nothing uses any more. The roots and colliders stay on `Default`.
- 0.6 is Level1's scale. The input stations are smaller so that the rolls and tag cards on them are
  about the size of the ones you carry, and so they fit beside the gates.
- **Colliders** are two boxes on the prefab root: the square body, and whatever stands on it (poles,
  monitor, rolls, cards). The tag machine's covers only the monitor, because the item sits on the
  scanner. The button panel has none, so players slide along the front.
- The turntable's two prongs are 1.12 m apart and a luggage is 0.99 m deep: `Slot` stands it between
  them. A box hides them.
- The monitor and the tag cards read **A / B**, painted on the mesh, while the gates are numbered 1 / 2.

## Wrapping machine (16 Dec 2026)

The first station, drawn from Fitra's sketch: a base, a turntable and a film pole on one side.
`Animation/Wrapping Machine/Wrapping.anim` turns the turntable and the `Slot` two full turns per use, so
the item spins with it. The box's corners pass 0.27 m from the pole; a wider item would clip it.

| Prefab | What it is |
|---|---|
| `Wrapping Machine` | `WrappingMachine` on the root, 4.24 m square with the turntable at y 1.94. `Slot` sits at (0.42, 2.95, −0.33), 1 m above it, which seats a box or a standing luggage. |
| `Wrapper Input Station` | `InputStation`, 2.83 m square, three rolls on top. Hands out `Wrapper` |
| `Wrapper` | the material: the `Wrap Roll` model, root scale 1.8 so it's easy to spot and grab on a belt (29 Dec 2026), with `Luggage` + `StationMaterial`, a capsule collider on the `Luggage` layer, 5 kg, and the luggage's outline settings |

`WrappingMachine` overrides `Process` to call `Luggage.SetWrapped(true)`. Its `CanAccept` refuses an
item that is already wrapped, so E with a wrapped item at the machine just drops it. Luggage and
box both wrap.

**The wrapped look** is a `Wrap Shell` child on `Normal Luggage`, hidden until `SetWrapped(true)`;
`Initialize` hides it again when the pool rents the item out.
- Both use the `Wrap Layer 100%` mesh from `Model/Object/WrapLayer.fbx` in `Material/Luggage/PlasticWrap.mat`
  (27 Dec 2026). The `Box` variant overrides its scale and turns it, so the bands run round the long side.
- The FBX was exported from Fitra's `Wrap Layer.blend`, which lies beside it. Use the FBX: Unity can only
  import a `.blend` on a machine that has Blender. It also holds 25, 50 and 75 % stages, unused so far.
- The shell doesn't change how an item is held: `Luggage.LocalBounds` is measured without it, or a wrapped
  box would be too deep to reach the tag machine.

Checked in Play with the real E key, box then luggage: take wrapper → stock → grab item → place →
hold E (0.50 at 1 s, done at 2 s, wrapped, shell on, material used up) → take → E again with the
wrapped item is refused. 14 of 14 steps pass.

**Orders ask for it** when the level's `orderWrapChance` is above 0
([delivery](delivery-and-scoring.md#order-rules-levelconfig)). The validator then wants a wrapping machine
and an input station with its wrapper in the scene.

## Tag machine (22 Dec 2026)

A desk with a monitor on the left and a scanner plate on the right, where the item sits. It sticks a
**VIP tag** on an item. Some orders want one, whatever the gate
([delivery](delivery-and-scoring.md#order-rules-levelconfig)). Tags used to name a gate; since
29 Dec 2026 they are all the same (Fitra), so a level needs one tag box however many gates it has.

| Prefab | What it is |
|---|---|
| `Tag Machine` | `TagMachine` on the root, 4.24 m square. `Slot` sits at (1.1, 2.95, 0), a little right of the scanner's middle so the box clears the monitor. |
| `Tag Input Station` | a plain `InputStation`, 2.83 m square, two stacks of tag cards |
| `Tag` | the material: the `Gate Tag B` model, root scale 1.8 (2.2 m long, 29 Dec 2026), lying **back face up** with "VIP" on it (its front has a "B" modelled in), `StationMaterial` + `Luggage`, a box collider on the `Luggage` layer, 2 kg |

`Process` calls `Luggage.SetTagged(true)`. `CanAccept` refuses an item that's already tagged.

**The tagged look:** `Tag Front` and `Tag Back` on `Normal Luggage`, two copies of
`Prefab/Luggage/Hanging Tag.prefab` (29 Dec 2026), hidden until `SetTagged`. One hangs on each side, so a tag
shows whichever way the item faces. It's the same tag model as the `Tag` material, on a strap. The `Box`
variant overrides their place and scale. On a wrapped item each moves out by `Luggage.wrappedTagOffset`, so it
hangs outside the plastic. `Initialize` clears it when the pool rents the
item out.

**The desk has no "TAG" text on its front.** It was tried and removed: a world-space canvas drew
over the player standing in front of it.

**Validator:** when the level's `orderTagChance` is above 0, the scene needs a tag machine and an
input station that hands out its tag. The wrapping machine has the same check.

**Placing one:** `Stations` is a scale-1 root, because a bag has to fit on the machine. Check the
`PlayerSpawner` points first. Where Prototype's stations stand is in [levels](../scenes/levels.md).

Checked in Play (29 Dec 2026, through the station's own methods, not the E key): stock → place → work →
tagged, and the tagged item is refused a second time.

## History

The old machines (`MachineStation`, `Wrapper`, the refill wrap/paint stations, crank and the
curtained arch prefabs) were deleted on 16 Dec 2026 to restart from zero. `f349f28` has them and
their full doc. The arch model `Model/Environment/Essential/WashingWrapperModel01.fbx` is still there
if a station wants it.
