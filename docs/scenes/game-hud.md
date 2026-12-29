# Game HUD

**Prefab:** `Assets/Prefab/UI/GameHUD.prefab`, nested inside `GameManager.prefab` · **Script:** `Game/UI/GameHUD.cs`

`GameHUD` is presentation only. Every panel, text, image, and button reference is wired once
inside the prefab; it subscribes to the scene `GameManager` and stores no level rules.

| `GameManager` event | HUD response |
|---|---|
| `ScoreChanged` | update score text |
| `TimeChanged` | update `m:ss` timer |
| `CountdownChanged` | dim and show 3–2–1 |
| (opening shot) | nothing on screen: the order cards and the world UI (station signs, gate numbers, player pins) wait for the countdown |
| `RoundStarted` | reveal and animate timer and score (the order cards follow the gate, [below](#order-cards)) |
| `PauseChanged` | show pause panel, select Resume |
| `RoundEnded(GameResult)` | play the result sequence |

The result sequence runs on unscaled time, because the round ends with `Time.timeScale = 0`.
See [the stage end card](#the-stage-end-card) below.

## Timer and score plaques
Both in-round readouts are the same widget built twice, from `Assets/UI/Gameplay/`:

```text
Timer  (bottom-left, anchoredPosition 100,40)     Score  (bottom-right, −40,40)
├── Image  MoneyBar, 228 × 110                    ├── Image  MoneyBar, 228 × 110
├── Icon   TimeIcon, 118.7 × 124                  ├── Icon   MoneyIcon, 117.6 × 124
│   └── Fill   red radial, 56 × 56                └── Text   score, 150 × 60 at x +30
└── Text Timer  m:ss, 150 × 60 at x +30
```

The icon is anchored to the bar's **left edge with pivot `0.5`**, so half of it hangs outside the
plaque — that overlap is the look, and it is why the icon is 124 tall against a 110 bar. The text
sits at `x +30` to clear the icon's inner half; at the plaque's 228 width a 150-wide text box is
the widest that still fits inside the bar.

> **The timer's x is 100, not 40.** Its icon hangs 59 px left of the container, so at the score
> plaque's mirrored inset of 40 the stopwatch would run off the bottom-left corner of the screen.
> 100 puts the icon's left edge at ~41, which is what actually mirrors the score side.

`GameHUD.gameTimerFill` drives `Timer/Icon/Fill` from `OnTimeChanged`, as
`timeRemaining / LevelConfig.gameTime`. It is a plain drain in one authored colour with **no
warning/danger thresholds**, using the built-in `Knob` sprite, `Filled` / `Radial360`, origin Top,
counter-clockwise.

Buttons call the `SceneLoader` API. `Next` (labelled CONTINUE) always returns to stage select
(18 Oct 2026, Fitra's call), where the map shows what the round unlocked. `nextLevel` still
drives that unlock and the map's routes, but no button loads it.

## Order cards

**Scripts:** `Game/UI/OrderPanel.cs` (the row), `Game/UI/OrderCard.cs` (one card) ·
**Prefab:** `Prefab/UI/Order Card.prefab`, placed eight times under `GameHUD/Orders` ·
**Art:** `UI/Gameplay/LuggageList/` (frames), `UI/Gameplay/ItemStationIcon/` (icons). Real art since
27 Dec 2026; restyle the prefab, not the eight copies.

```text
Orders               top-left: anchor + pivot (0, 1) at (24, 12), 1840 × 230, HorizontalLayoutGroup, spacing 0
└── Order Card 1–8   the slot: authored inactive, 210 tall, only a LayoutElement width that OrderCard drives
    └── Monitor      moves freely in the slot. 169 wide plain, 221 with ingredients; VerticalLayoutGroup
        ├── Background   Monitor_Body, Sliced, stretched, ignores layout
        ├── Pole         Monitor_Pole, Sliced, runs 60 past the top of the screen so a drop never bares its end
        ├── Content      Item Frame (Item Icon) + Ingredients (grid, 2 rows: Tag, Wrapper)
        ├── Timer Track  TimebarFrame, Sliced ── Fill Area ── Fill (green; OrderCard drains its right anchor)
        └── Gate Tab     Gate Tab.prefab, shared with the gate signs: "GATE" + the number, hangs 34 off the monitor's left edge
```

- **The card is as wide as its content.** With no ingredients the `Ingredients` object is off and the
  monitor closes up around the item. The monitor image sits on its own `Background` child because an
  `Image` on the layout object reports its slice borders as a preferred width and holds the card
  open. The slot's `LayoutElement` has flexible width 0, or cards stretch to fill the row.
- **The monitor texture is two sprites.** Its pole is in the middle, where a 9-slice stretches, so
  `Monitor_Body` is sliced and `Monitor_Pole` is drawn over it. The pole's foot left in the body
  hides behind the pole up to about 380 wide.
- **Which icon.** The big one is the item as the gate wants it: `OrderCard.itemIcons` holds plain,
  tagged, wrapped and both, per `ItemType`. A new item type needs an entry there.
  `TaggedLuggage_Icon(1)` is the tagged **box**, despite its name.
- **Which ingredients.** Tag shows when that order wants a VIP tag (`Order.NeedsTag`), wrapper when it
  wants the item wrapped (`Order.NeedsWrap`), so all kinds mix in one row.
- The gate tab always shows, even with one gate.

**Motion** (27 Dec 2026), all in `OrderCard`, tuned on the prefab under *Motion* and *Running Out*:

| When | What it does |
|---|---|
| order arrives | the monitor drops from above the screen, overshoots about 23 and settles (0.45 s) while its slot opens |
| order filled | goes straight back up (0.25 s) |
| order runs out | a sideways shake, then it's pulled back up |
| under 25% time left | the bar turns red and the monitor sways ±1.5° from its pole |
| any card leaves | its slot closes and the cards after it slide over |

A layout group overwrites its children's positions, so the group places the *slot* and the monitor moves
inside it. The gap between cards is part of the slot (`gapAfter`), so it closes too. Cards run on scaled
time: pause and the round's end freeze them.

`OrderPanel` finds every `DeliveryGate` in `Start`. On any gate's `OrdersChanged` it tells the cards of gone
orders to leave and gives each new order a free card at the **right end**, whichever gate it's for
(29 Dec 2026). So the row reads oldest to newest, and when one leaves, those to its right slide left. Eight cards with
ingredients just fit across 1920. One gate at the default `maxOrders` of 5 fits; two gates need a max of 4.
It warns if there are more orders than cards. In a scene with no gate (the menu) it stays empty.

## The stage end card
**Art:** `Assets/UI/StageEnd/`. Authored under `GameHUD/Stage End`.

The card replaced the old `Visa` panel in September 2026. `Visa` and its delivery-count rows are
gone, and `Assets/UI/OldAsset/Visa.png` with them; the card reads **score**, not deliveries.

```text
Stage End                       1000 × 686 at (0, 20)      the object that slides in
├── Level Completed             TMP, top-left of the root
├── Window                      PopupWindow, Sliced (×2 ppu), 1000 × 514 at (0, 42)
│   ├── Departure Icon / Departure Title / Flight Label / Flight Code
│   ├── Level Image             LevelImageFrame, 434 × 328 at (−214, −53)
│   │   └── Preview             LevelConfig.previewImage; blank white when unset
│   ├── Stage Tag               LevelInfoBar, rotated −8°, holds displayName
│   ├── Score Label + Stars     GridLayoutGroup, 3 × (110 × 150)
│   │   └── Star N/Empty/Filled gold star, switched on per earned tier
│   ├── Score Row / Time Row    TimeScoreBar, 434 × 54, each with a CanvasGroup
│   └── Players                 inactive leftover of the cut player rows — delete it
├── Approved                    stamp, rotated −12°, over the card's bottom-right corner
└── Next                        button under the card, "CONTINUE", calls ContinueToStageSelect
```

**No player rows** (20 Oct 2026, Fitra: "no need to show that kind of information"). The score is
the team's only, so the card's bottom block of four player rows was cut. The window is 194 shorter,
the content and CONTINUE / stamp moved to match. `PopupWindow.png` is a plain rounded rectangle, so
it now has an 80 px border and the Image is **Sliced** at `pixelsPerUnitMultiplier` 2. That keeps
the old ~36-unit corners at any height. Resize the window freely; don't go back to Simple, which
squashes the corners.

`Next` reuses `TimeScoreBar` so it reads as part of the card rather than as the old blue
`Button.png`. Because the sprite is 844 × 110 and the button is 300 × 72, the Image is **Sliced**
— `TimeScoreBar.png` carries a 30 px border for exactly this, which is a shade over its 26 px
corner radius. The score and time rows stay `Simple`; they scale close enough to uniform that
their corners never distorted. The bar is dark navy, so a ColorTint highlight can only ever
darken it: idle sits at 0.72 grey and highlighted/selected return to full white. The label is the
card's gold `(0.949, 0.761, 0.290)`.

Level-derived text (`displayName`, `flightCode`, `previewImage`, round length, star thresholds)
is filled in `SyncCurrentState` at `Start`. Only the score is filled from `GameResult` when the
round ends.

**The round's UI goes first** (29 Dec 2026): `PlayResultsSequence` hides the timer, score and order cards,
and `WorldUIOverlayCamera.Hide` stops drawing everything on the `WorldUI` layer (station signs and bars,
player pins, gate numbers). Time's Up shrinks away before the card comes in, so only the card is left.

The sequence: Time's Up scale-in, then out → card slides down from `+Screen.height` → Score Row → Time Row
(each fades in on its `CanvasGroup`) → earned stars one at a time with `Sfx.Star` → `Sfx.Stamp` and
the Approved stamp if at least one star → Next, selected for gamepad.

Star tiers are **three**, matching `LevelConfig.CalculateStars`. Each `Star N` is an
`EmptyStar(DarkVer)` with an inactive `StarCompleted` child; earning the tier switches the child
on, so the swap stays a scene decision rather than two sprite fields on the script.

To redesign the HUD, edit or variant `GameHUD.prefab`. Don't push its child references back onto
`GameManager` or wire each level scene separately.
