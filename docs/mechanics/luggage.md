# Luggage (items)

**Scripts:** `Game/Luggage/{Luggage, ItemType, LuggageSpawner, LuggageSink, LuggageVisualEffects}.cs`,
`Game/World/LuggageDropScatter.cs`
**Prefabs:** `Prefab/Luggage/{Normal Luggage, Box, Spawner}`, and `Prefab/Environment/{LuggageDropPen,
Luggage Drop Scatter}`

An item is a dynamic rigidbody with a `Luggage` component. Despite the name, the component covers
every item: it owns the item's type, grabber attribution, pooling identity and cached physics
references. **Items never expire.** The pressure comes from the orders' timers.

Physics and audio values are serialized on the `Luggage` component of each item prefab.
Per-level spawn content comes from the active `LevelConfig`.

## Items (16 Dec 2026)

Two items, one model each. `Luggage.type` (`ItemType`: `Luggage` / `Box`) is the item's whole
identity. An order asks for a type, and any item of that type fills it
([delivery](delivery-and-scoring.md)).

| Prefab | `type` | Look | Size |
|---|---|---|---|
| `Normal Luggage` | Luggage | the case model in `NormalLuggage.mat` (its own yellow `Luggage.png` atlas) | 1.74 × 3.2 × 0.99 m at root scale 0.8 |
| `Box` | Box | the carton `Model/Object/Box_Object.fbx` in `Model/Level/AIRPORT.001.mat` | 2.49 × 1.60 × 1.95 m at root scale 2 |

**The box model** (26 Dec 2026) is a `Model` child at the FBX's own proportions, 0.76 of its size.
- Its **long side runs across the player** (local X). Items are carried with their forward ahead, so
  long side first the box hit a station 3.7 m out, past the 3.25 m a player can reach, and couldn't be
  put on it. An item deeper than about 2.1 m (Z) has the same problem.
- Its underside is 1 m below the pivot, like the case's, because station slots are set for that.

**A model under an item needs Read/Write on** in its import settings: QuickOutline bakes its normals
at runtime. The model also needs the dark [outline](../look.md#outlines) as its last material.

**`Box` is a variant of `Normal Luggage`.** It overrides only the model (the root's own renderer is
removed), root scale, `BoxCollider`, `Wrap Shell`, the two tags and `type`. Physics, VFX, audio, outline and grab behaviour all come
from the base, so it grabs, throws, rides belts and pools exactly like the case. Edit the base for
anything both items share. The hit smoke uses `Local` scaling, so the bigger root doesn't enlarge
the puffs.

**Reset on 16 Dec 2026.** Fitra had everything about luggage *types* removed, to restart from two
plain items. These were deleted:
- colour: `LuggageColor`, the Red/Green/Yellow/Blue variants, their materials, `LuggageTintable.png`
- wrapping: `IsWrapped`, the `Wrap Shell` child, `LuggageWrap.mat`
- paint: `PaintedLuggage`
- the leftovers kept from September: Sticky/Fragile/Wrapped Luggage, `Luggage.prefab`, `Luggage Timer`,
  `LuggageFragile.png`/`LuggageSlimy.png`
- the in-station flag: `IsInStation` / `SetInStation` ([stations](stations.md))

The models in `Model/` were all kept. More item types will come back later. `f349f28` is the last
commit with the old ones.

**Wrapping is back as a state, not a type** (16 Dec 2026). `Luggage.IsWrapped` / `SetWrapped`
shows the item's `Wrap Shell` child, a layer of plastic film. The
`WrappingMachine` sets it, and `Initialize` clears it ([stations](stations.md#wrapping-machine-16-dec-2026)).

**So is a VIP tag** (22 Dec 2026, one kind since 29 Dec). `Luggage.IsTagged` / `SetTagged` shows the
`Tag Front` and `Tag Back` children (`tagVisuals`), and `Initialize` clears it ([stations](stations.md#tag-machine-22-dec-2026)).

**Station materials are items too.** An input station's material carries a `Luggage` component, so
it's carried and thrown the same way, plus a `StationMaterial` that keeps it out of orders
([stations](stations.md)). `Luggage.IsOnStation` marks an item sitting in a station's slot.

**No hit sound or smoke on a belt** (29 Dec 2026, Fitra). Belts nudge and bump items all the time, so
`Luggage.IsConveyorHit` skips both while a belt is carrying the item, and when it lands on one.
A throw onto the floor, a wall or a player still thuds.

## Spawn pacing

`LuggageSpawner` reads `LevelContext.CurrentConfig` and drops **one bag every `spawnInterval`
seconds** — the belt runs flat, and there are no waves. `Prefab/Luggage/Spawner.prefab` is a bare
spawner. It drops each bag at its own transform, so put it about 4.8 m above the deck, behind the
door, where the drop is out of sight.

**Every bag drops standing, at a random heading** (any angle), and up to `lateralSpread` metres
either side of the spawner along its right axis (0 by default; Level1's feed uses 0.5 m on its
2.96 m deck). Belts keep both (see [conveyors](conveyors.md#movement-model)), so bags reach
the end jumbled and fall into a pile instead of a row. Leave room for a bag turned corner-on:
it reaches 1 m from its centre.

**The first bag drops on "GO", not one interval later.** Both loops spawn and *then* wait. Time runs
through the opening shot and the countdown, so in a level the spawner first waits on
`GameManager.IsWaitingToStart` (29 Dec 2026). The menu's fallback loop has no round and starts at once.

**A new item is instantiated at the spawner, not moved there after.** It used to wake at the world's
origin, where it puffed its smoke and sometimes stayed. In Prototype that is the middle of the loop.

**Each drop tops up the scarcest item — not a random draw, and not a plain cycle.** The spawner
counts the items it still has in play per `luggagePrefabs` entry and spawns whichever has fewest;
ties go in list order from a cursor, so a filling belt runs luggage, box, luggage, box, … Every
item is always on the floor, so an order can never become unfillable because an item refused to
show up. Losing is on the players, not the dice. Pacing values are documented in
[levels](../scenes/levels.md).

It was a strict round robin until September 2026, and that soft-locks a pile. At the cap a bag only
spawns after a delivery, so the pile drifts toward the items nobody wants until it holds none of
what the orders need — then nothing can be delivered, so nothing spawns. Simulated over 40
deliveries, the round robin locked 3% of rounds at a cap of 28 and 27% at 18; scarcest-first never
did at any cap.

**`maxActiveLuggage` is the size of the pile.** Bags never expire and nothing drains a pile but
deliveries, so at the cap the belt pauses and restarts when a bag is delivered. Held, thrown and
bounced bags all count. **The spawner never destroys a live bag to make room.**

A belt that loops instead of feeding a pile (Level2, the menu) needs a `LuggageSink` across it, or
it fills and the spawner stalls. There the cap is only a safety valve: set it above the belt's
natural in-flight count or it throttles normal flow. Place such a sink so it actually *straddles
the lane*: bags ride at about y = 1.2, so a trigger whose box starts above that lets nearly
everything pass underneath, and one narrower than the belt gauge only clips the occasional bag.

## The pile

Level1's belt has no sink. It comes out of the west wall and dumps into
`Prefab/Environment/LuggageDropPen.prefab`, a 10 × 9.4 m pen open toward the room:

| Child | What it is |
|---|---|
| `Floor Zone` | a `FloorTile` in `Floor_BlueCarpet`, collider off. Navy because the heap has to read: red, green and yellow all stand out on it, while cream tiles swallowed the yellow bags |
| `Left/Right Barrier` | `StandingBarrier` at 0.547 of its scale, so knee height |
| `Left/Right Collider` | a 2 m invisible box behind each barrier. The barrier's mesh collider is exact, so bags slid under the rope |
| `Back Left/Right Collider` + cone | closes the gap beside the belt at the back, where a sideways-thrown bag used to escape |
| `Drop Scatter` | `LuggageDropScatter`, below |

All of it is on `Default`, which `PlayerGrab.grabBlockLayer` (`Wall`) ignores, so players reach
over the barriers.

**Why the scatter exists.** A belt carries its bags standing on their narrow end — 3.2 m tall,
1 m deep — and until 19 Oct 2026 it also centred them and faced them all along the belt. Off the end of a 0.7 m deck they slide into the pen still standing, in one
line, and each new bag shoves the row along: the pen fills as a single-file train that corks the
belt's exit while the pen is still mostly empty. `LuggageDropScatter` throws each bag as it comes off
the belt: forward, off to one side, and tipped onto its face. A standing bag only
has to lean ~17° forward to fall, but ~28° sideways. Flat bags are a metre tall, so later drops
land on them and the pen stacks.

**Its timing is the whole trick.** The belt steers a bag — pulling it upright —
until a ray down from the bag's centre misses the deck, and that undoes any push given earlier.
But the drop is short, so a late push leaves too little fall to tip over in. The scatter therefore
throws from `OnTriggerStay` the moment the bag's *centre* crosses the zone's near face, 0.2 m past
where the deck really ends. The straight belt model stops 0.13 m short of the piece's nominal end.
An `OnTriggerEnter` version fired on the bag's front edge, while its centre was still over the
deck, and worked about half the time. Get the line wrong the other way and the throw is wasted:
while the centre is still over the deck, the belt's upright control overwrites the bag's spin every
step and eats the sideways push, so the bag drops off upright.

**One throw per trip, and only at the belt's end** (19 Oct 2026). A bag is thrown once as its
centre crosses the line, and is due another only after riding back in (a player may put it back on
the belt). Bags lying down are never touched. Before this, any bag still standing anywhere in the
zone was thrown again every 0.4 s. In the new Level1 that re-threw bags that had landed upright on
the heap about once a second (25 times in the first 25 s of a round). Bags kept hopping on the pile,
and Fitra read it as a bug. The zone is now only a strip past the belt's end, so nothing on the
heap is touched. A bag that lands standing stays standing.

**The pen holds about ten.** Level1's cap is 12: about ten lie in a heap and the last one or two
wait on the belt, inside the room and grabbable, until someone takes a bag. At 18 the backlog
compacted on the belt into a queue of touching bags, which entered the pen as a block that no
throw could break up.

**The new Level1 has no pen, just `Prefab/Environment/Luggage Drop Scatter` at the feed's end**
(19 Oct 2026). Without it the floor pile corked the belt's exit, and up to 7 of the 12 bags sat on
the belt behind it. The prefab is the scatter zone alone: pivot on the throw line, 1.5 deep (0.9 m
in Level1), forward 2, sideways 4. Level1's throw line is at z −13.40, just past where the deck's
surface ends (−13.47); measure that with a ray down onto the belt model, not from its renderer
bounds.

When nobody takes bags, the floor heap fills to about 8–11 bags and the rest wait upright
on the belt's end until someone takes one, as the old pen did. In Play tests with 4 bags pulled out
every 25 s, at most 2 waited, and no bag was ever re-thrown. Two things tried on the same day and
dropped:

- **An `Unstick` hop.** A bag stopped on the deck's last stretch for 0.6 s was hopped up (6 m/s) and
  on (3 m/s). It cleared the belt, but Fitra found the forced hops buggy-looking, so the script was
  deleted.
- **An upward toss on the throw.** At up to 3 m/s it spread the heap out to 7.4 m, but bags waited
  just as often.

## Menu luggage

`Luggage.isTutorialLuggage` turns a bag into scenery: no trail or impact smoke plays. The bag is
otherwise a normal physics bag that belts push and players can grab. (The name predates the
redesign; the menu is its only user now.)

A scene with no `LevelContext` — `MainMenu` is the only one today — has no config to read, so the
spawner falls back to its own serialized fields instead of erroring out: `fallbackLuggagePrefabs`
on a flat `fallbackSpawnInterval`, every bag flagged scenery, capped at `fallbackMaxActive`
riding at once (the menu belt is a closed loop, so one snagged bag would otherwise let the count
climb forever). MainMenu's list is `Normal Luggage` only.

`LuggageVisualEffects` applies the silencing in `Update`, not `Awake` — the spawner assigns the
flag after `Awake` has already run. It also clears `playOnAwake` on the three `HitSmoke`
systems, which otherwise puff once every time a pooled bag is re-enabled.

## Pooling

The spawner pools by `sourcePrefab`. `RentLuggage` restores transform and activation;
`Initialize` resets every mutable field. `ReturnLuggage` is an instance method and returns
`false` when an object has no pool key, which lets `Luggage.DestroyLuggage` log and destroy it
safely rather than leaking.

A bag that never came from a pool has no `sourcePrefab`, so `ReturnLuggage` refuses it and
`DestroyLuggage` destroys it. That is the normal end for scene-placed luggage and is **not**
warned about — only a bag that *did* carry a pool key and still failed to return logs a warning.

`LuggageSink` recycles anything that falls out of the play area. Put one under every water or
void volume.

Gameplay triggers resolve bags through `Luggage.TryGetFromCollider` — the component is the
identity. Physics layers narrow queries; tags are never the source of truth.

## Collision audio

Collision speed selects one of three ground or window/glass clips, throttled by a cooldown
serialized on the luggage prefab. IDs come from `Sfx.LuggageCollision`, which builds the tiered
ID in one place; `AudioManager` warns once when an ID isn't registered.

**Two floors, not one.** `minimumCollisionAudioSpeed` (1.5 m/s) still picks the tier, but speed
alone counted a *glancing* contact as a hard hit — a bag sliding along a wall or shuffling
against another bag keeps its full relative velocity while barely pushing on anything, so the
clatter never stopped. `minimumCollisionImpulse` (60) is the second gate and the one that
actually quiets things: it is the force that landed, not how fast the surfaces were passing.
Luggage is 30 kg under −15 gravity, so 60 ≈ a 2 m/s head-on hit and a settling nudge is nearer
3. Neither floor stamps the cooldown, so a rejected
tap can never mute a real impact a moment later.

**Untouched items are quiet.** An item no player has picked up since it spawned plays its hits at
`untouchedHitVolume` (0.3), so the belt's pile stays behind the players' own throws. The menu
belt's bags are never picked up, so they are quiet too. The hit rows on the AudioManager prefab
vary pitch 0.9–1.1, and the ground ones sit at volume 0.6 (26 Dec 2026).

**Conveyors are silent.** A bag rattles against the deck the whole way down a belt, so every
seam and bounce fired a clip and a running level turned into constant clatter. `PlayCollisionAudio`
drops any collision whose collider resolves to a `Conveyor` through `GetComponentInParent`. The
test runs **before** the cooldown, so a muted belt hit never eats the cooldown a real impact
needs, and it only silences the belt — bag-on-bag, bag-on-player, and the sliding-door `Panel`
colliders on `FullsetConveyor` all still play while riding it.

The one thing it also silences is a bag slammed into the *side* of a belt: the deck
`MeshCollider` is generated from the whole model, rails included, so nothing distinguishes a
side rail from the deck by collider. If that ever matters, gate on an upward contact normal
instead of muting the collider outright.
