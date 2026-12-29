# Look and rendering

What every scene shares on screen, and the rendering rules that decide where flat UI can go.

## Post-processing and palette

Every scene except Prototype ([below](#the-soft-look-prototype)) uses `Settings/PostProcessing Profile`. Since Carstenz's 15 Oct 2026 "Color correction"
commit that is colour adjustments (exposure 0.24, contrast −20, saturation −19, filter), lift/gamma/gain
and colour curves. Tonemapping, vignette and bloom are **off**. The tone curve itself is
an AgX look-up table applied by the `AGX` `FullScreenPassRendererFeature` on `URP-HighFidelity-Renderer`
(the `com.meenphie.commons.profiles` package's `FullScreen LUT` graph, `Material/Effects/AGX LUT Template.mat`, LUT `AgX - Hue`) after post-processing.
The filter was blue `#E6EFFF` until the 8 Oct commit turned it pink; text colours measured before
these regrades (the menu banner's) are stale.

> **Renderer features run once per camera that uses the renderer.** Until 17 Oct 2026 the
> runtime `World UI Camera` (below) used the main renderer, so AgX graded every scene twice in Play,
> making it about 16% brighter and 15% more saturated than the Scene view. It now has its own
> feature-free renderer, so Play matches the Scene view. Any new overlay camera needs the same
> treatment.

| Scenes | Sun |
|---|---|
| Level1, ChooseStage | `(50, 330)`, `#FFF4D6`, 1.0 |
| MainMenu | `(40, 305)`, warmer, 1.45 |

The game's palette is Level1's: royal blue, lavender-white and near-black, with orange accents,
red seats and teal plants. **No pink** — it fights the grade (Fitra, 18 Oct 2026). That day
MainMenu's pink structure, which was nearly all the palette's pink swatch `#FFAFB1` (cell r0c4 of
`carry on color palate.png`), was recoloured on the prefabs:

| What | Material (`Material/World/`) |
|---|---|
| `PillarKaca` window frames | `Structure Black` — flat `#2D0A22`, the palette's near-black (Level1's frames and escalator steps) |
| `WallBelakang` back walls | `Structure White` — flat `#E7E7E7`, Level1's pillar tint |
| `Escalator` frames, `StandingBanner` (and the scene's `MenuBanner`), `Telephones` | `AIRPORT Menu` — `AIRPORT` sampling `Texture/World/Palette Menu.png`, the old palette with two swatches changed: r0c4 pink → white `#ECDCD7` (escalator panels, board frames, phone hoods) and r1c2 purple → `palate3`'s indigo-blue `#372688` (escalator rims, phone bodies) |

The aim is Level1's balance, which is about half blue with real black and white (its static
escalator: white panels, indigo-blue rims, black steps), not a blue-only scene. These meshes mix
several swatches, so they can't take a flat colour. Don't give them `palate3` itself either: it
changes other swatches too — teal r3c0 turns red on the boards' ad.
The stage-select map, natural since Carstenz's 8 Oct terrain, moved into the palette the same day
([stage-select map](scenes/stage-select-map.md)). Keep new art inside the palette.

## The Soft Look (Prototype)

Prototype is on trial with a look matched to Fitra's Blender render of its map (29 Dec 2026): soft
shadows, a cool lavender floor and warm lamps. Nothing in it reaches another scene.

| Piece | What it does |
|---|---|
| `Settings/PostProcessing Soft Look` | the grade: small exposure, contrast and saturation cuts, Neutral tonemapping |
| `Settings/URP-SoftLook-Renderer` | the main renderer with `AGX` on and SSAO off (it drew crawling dashes on the thin floor gaps whenever the camera drifted, and cost about half the frame). It is index 2 in every URP asset; keep it there |
| Main Camera ▸ Renderer | `URP-SoftLook-Renderer` |
| `Directional Light` | the sun, from the back left so walls and counters cast towards the camera |
| `Fill Light (Blue)` | no shadows. Puts the blue on everything that faces up |
| `Lamps` | three warm point lights: both gate rooms and the feed door |
| Lighting ▸ Environment | Gradient ambient: blue from above, near-neutral at the sides, warm purple from below |

To use it in another scene, give that scene all of these; the profile alone looks wrong without the
fill light and the renderer. Colours measured from a camera capture are only right when the capture
target is HDR, because an 8-bit target clips the whites before the grade.

## Outlines

**An outline is a material on the object, not a camera effect** (30 Dec 2026, Fitra). Characters, items and
stations carry `Material/Effects/ObjectOutline.mat` in their prefabs, so they have the line in every scene.
Its shader (`Shader/ObjectOutline`) draws the model again, slightly fatter, in one flat colour, and shows only
the back of it: what sticks out around the object is the line. Because it is real geometry, MSAA smooths it.

| On the material | What it does |
|---|---|
| `Colour` | the line's colour |
| `Width (m)` | thickness in metres; 0.055 is about 2 px at 1080p from Prototype's camera |
| `Push Back (m)` | how far behind the object the line sits. Lower draws lines around small steps inside a model, which shimmer; higher hides the line between two bags that touch |

**To outline something new:** add `ObjectOutline` as the last material of its Mesh Renderer. If the mesh already
uses several materials, Unity draws an extra one on the last part only: do what the characters do, a second
renderer (`Model Outline`) with the same mesh and bones and `ObjectOutline` in every slot.

- The material's render queue is 3010, just after the plastic wrap, so a wrapped item's line stays visible.
- Items get rounded corners from QuickOutline, which stores rounded normals in UV3 in Play. Everything else
  uses the model's own normals.
- The yellow highlight on an item you can grab is still **QuickOutline**. It draws later and covers the dark line.
- The old outline was a full-screen pass on the camera (`OutlinePostProcessing`). It guessed edges from the
  finished image after MSAA, so its lines shimmered when the camera drifted. Don't bring it back; an older tree
  merged in may still have it on the renderers.

## Fonts

| Asset | Used for |
|---|---|
| `TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF` | default UI text: the menu banner, team panel, ticket |
| `Font/LiberationSans SDF - Board Bright.mat` | banner text you act on — face colour 1.35 (HDR), because post-processing greys plain white |
| `Font/Knewave_Regular/Knewave-Regular SDF` | HUD numbers (timer, score) and the pause buttons |
| `Font/Knewave-Regular SDF - Navy Outline.mat` | white numbers with a navy edge — the stage-select star total |
| `Font/Londrina_Shadow/LondrinaShadow-Regular SDF` | the 3-2-1 countdown and Time's Up |

## The WorldUI layer

Player pins, node badges and other world-space overlays sit on layer `WorldUI`
(10). At runtime `WorldUIOverlayCamera` strips that layer from the main camera and stacks an
overlay camera that renders only it, with no post-processing and a cleared depth buffer: WorldUI
draws over all geometry and nothing occludes it. The overlay renders with
`Settings/URP-WorldUI-Renderer`, a copy of the main renderer with **no renderer features**, so the
`AGX` pass never touches WorldUI or runs twice. The script picks it by index (1), so
every URP asset (Performant, Balanced, High Fidelity) must keep that renderer at index 1. A
`Camera.Render` capture skips the overlay stack, so WorldUI is missing from those — sign off with
`ScreenCapture` in Play.

## Overlay vs world space

The lobby's team panel is a **Screen Space - Overlay** canvas, and that mode is not a style choice. A World
Space canvas is ordinary transparent geometry (`UI/Default`, queue 3000, **`ZWrite Off`**), so it never writes
depth. Anything drawn after it that tests depth ignores it: an [outlined](#outlines) object standing behind the
canvas (queue 3010) would draw its line over the artwork, and `AGX` grades it with the rest of the frame. Overlay
canvases are drawn after all of that. If something flat has to sit *over* the world rather than in it, use Overlay.

**`MenuCanvas` is World Space on purpose:** it hangs on the banner and takes the terminal's lighting and grade.
