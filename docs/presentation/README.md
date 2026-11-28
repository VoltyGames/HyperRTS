# Presentation

[Docs](../README.md) ▸ Presentation

Everything a player sees and touches. None of it loads on a headless server or changes the simulation, so two clients
may look slightly different. This page covers interaction, input, audio and quality, and indexes the presentation pages.

## Interaction

UI state that input, the HUD and overlays share, created once per presented world, in `Presentation/Interaction/`.
`DefaultWorld`, `LiveQuery` and `LiveSingleton<T>` (in `Presentation/Common/`) give MonoBehaviours the presented world,
a query that survives world swaps and a singleton read (`TryGet`) and write (`Set`). A scene object that systems need,
such as `Wind` or `FieldFireSettings`, writes a `SceneSingleton<T>` every frame and removes it when disabled; it lands
in each new match world on its own. A new HUD-to-input channel is a struct, one line in `ClientSingletonSystem` and its
readers.

| Singleton | Role |
| --- | --- |
| `PlacementState` | Building placement: prefab, ghost position, yaw, validity |
| `PendingCommand` | A targeted command waiting for a click, such as attack-move |
| `PointerState` | Whether the pointer is over UI, so world clicks are ignored |
| `HoveredEntity` | The commandable entity under the pointer |

## Input

`MatchInputActions` holds the Selection, Commands and Camera action maps ([bindings](../getting-started.md#play)),
shared through `InputActionsProvider` (`Suspend` and `Resume`). Each input system enables its own map while it runs.
`PlacementInputSystem` handles [facing](../simulation/economy.md#facing) and
[line placement](../simulation/economy.md#line-placement).

`CameraController` orbits a ground focus. Its height is above the terrain at the focus, which eases along the
`TerrainHeight`; each scroll notch changes the height by `zoom.fraction` of it, and the pitch runs linearly from
`zoom.pitchAtMin` to `zoom.pitchAtMax`. The camera never sits closer than `terrainClearance` to the ground beneath it.
Delete and Page Down turn it at `turnSpeed`, a middle-button drag yaws it, and Home returns to `defaultYaw` and
`defaultHeight` over the same focus. A match opens on `startFocus`, then on the local player's buildings once found.
`CameraController.View` is the one pose rule, which map view captures share. `CinematicCamera` plays a scripted
`ICameraPath` over the player's view for cutscenes and recordings: added to the camera, it places it in `LateUpdate`
while its `Path` is set, keeps the controller's shake and the terrain clearance, and runs before the sound listener so
sound follows the shot. Trees stay drawn rather than fading.

Effect rigs with a `shake` jolt the camera ([effects](effects.md#pools-and-playback)). `CameraShake` sums the jolts
of the bursts within `shake.reach` of the focus (or the rig's own reach), weaker with distance and with height (full at `zoom.min`), into a
smooth wobble of a few sines under an envelope that dies in `shake.duration` (or the rig's own seconds). It turns the camera at most
`shake.maxAngle` and moves it at most `shake.maxOffset` at `zoom.min`, more in step with height so the picture moves
as far at any zoom, however many bursts stack. The offset goes on top of the pose,
so the focus and edge scrolling never see it and the next frame starts from the steady pose. `shake.enabled` turns it off, a player setting.

At close heights the camera also dithers away tree pixels (Bark, and Foliage with Tree Wind) within
`treeFade.cameraRadius` of the camera, within `treeFade.lineRadius` of the line from it to the focus and on
`treeFade.beyondFocus` past it, so squads behind and under trees show. The fade is full at or below
`treeFade.fullBelowHeight`, gone at or above `treeFade.noneAboveHeight`, and shadows are never faded. It reaches the
shaders as the globals `_HyperRTSFadeCamera`, `_HyperRTSFadeFocus`, `_HyperRTSFadeReach` and `_HyperRTSFadeAmount`, and
only a camera at the controller's position fades, so scene views and capture cameras do not.

A command press on ground, or a pending Move or AttackMove confirmed on ground, issues on release: dragging past
`FacingDragState.ThresholdPixels` first makes it a faced move along the drag. A press on an entity issues at once.
While the drag is held, `FacingDragState` carries it and `FacingPreview` draws a line across the formation's front
with a chevron pointing the way and brackets round each slot, from the same `FormationSlots` the order uses; the
drag turns it but never stretches it.

Clicks over the HUD, while placing, or while a command is pending never reach selection. Escape undoes the topmost
client mode through `InteractionState.Cancel`: placement, then a pending command, then the card page. A front end that
handles Escape itself sets `FrontEndOwnsCancel` and calls `MatchView.CancelInteraction()` first.

## Presentation

`MatchView` is a once-per-frame read model for MonoBehaviours: local player, relations and colours.

| Page | Covers |
| --- | --- |
| [HUD and overlays](hud.md) | HUD panels, command card, cursors, ground markers and health bars |
| [Animation](animation.md) | Bone and vertex animation, machines, motion rig |
| [Squad figures](squad-figures.md) | Infantry drawn as bone-animated soldiers: clips, looks, action gear, deaths |
| [Rendering](rendering.md) | Team colour, visibility, fog of war, shader conventions |
| [Destruction](destruction.md) | Damage stages, falling trees, wrecks, debris, building sections |
| [Environment](environment.md) | Atmosphere, fog, wind, water, field fires, ambient life |
| [Light transport](light-transport.md) | What bounces light in Surface Cache GI, and why units and the terrain stay out |
| [Ground](ground.md) | Trample maps, ruts and craters, stains, building decals and footprints |
| [Vegetation](vegetation.md) | Row crops and the shared scatter host |
| [Effects](effects.md) | Effect rigs, generated VFX graphs, pools, loop lights |

## Physics

Unity Physics moves things that are only looked at, never gameplay, in `Presentation/Physics/`. `PhysicsGroup` steps
physics world 1 (`PhysicsGroup.WorldIndex`) in presented worlds; a body joins it with that `PhysicsWorldIndex` and
`PhysicsGroup.BodyFilter`. `PhysicsStartSystem` steps the main physics world once, which a custom group needs, then
switches it off, and on a `-nographics` client switches `PhysicsGroup` off too. Its only dynamic bodies are the
ragdolls of dying squad figures (see [squad figures](squad-figures.md#deaths-and-ragdolls)).

What they land on carries `PhysicsGroup.GroundFilter`, which meets bodies only:

- `TerrainColliderSystem` keeps the active terrain as heightfield tiles of `TileQuads` quads. A swapped terrain
  rebuilds them all; heights read back to the CPU (`TerrainCallbacks.heightmapChanged`, as on a crater sync) rebuild
  only the tiles they touch, so a ragdoll lies in the crater it fell in.
- `BoxColliderSystem` gives each building (`BuildingTag`) a static box and each vehicle (`Locomotion`) a kinematic box,
  sized by its `PickBox`, on its own entity with a `ColliderSource`. Each fixed step sets a vehicle box's velocity to
  reach its unit by the end of the step, so a body on a moving hull rides it; a unit that jumps further than
  `JumpDistance` takes its box along. Gameplay entities gain no physics components.

## Audio

`SoundPlaybackSystem` plays cue sounds from a pool of 32 sources, `LoopSoundSystem` entity loops from 24, and
`AnnouncerSystem` speaks alerts in 2D. `SoundListener` sits between the camera's ground focus and the camera, a
`lift` share of the way up, so panning follows the screen and a zoomed-out view hears the field from farther away.

A 3D `SoundCue` is shaped by distance from its `minDistance` and `maxDistance` alone (`DistanceCurves`): full volume
inside the minimum, then the inverse-distance fade of open air, tapered to silence at the maximum, while a low-pass
filter closes so far sounds lose their crack before their body. `spread` widens a sound so nearby shots don't pan
hard to one side, and Doppler stays off because pooled sources jump between positions. A cue's `distantClips` play
instead of its clips from `distantFrom` out, for a far boom that is not just a quieter near shot.

A cue plays at most `maxInstances` copies at once, and one with a `cooldown` waits that many seconds after a play
before it plays again, which keeps a repeated notice from stacking up.

When every source is busy, a sound takes the voice of a less important cue (higher `priority` number), or of an equally
important one heard more quietly at the listener. Sounds heard below about -40 dB never take a voice.

## Quality

The game fills one `PresentationQuality` and calls `PresentationQuality.Apply`, again on each scene load. It covers
effect and ground detail, grass and crop density, water caustics and render scale. `CloseDetail` (0 to 1) scales a
`GrassPlant` by its `PlantKind`: `Close` plants draw while it is above 0, `Clutter` plants grow at that share of their
density, `Ground` plants ignore it.

Shadows and other pipeline features come from the game's quality levels, each with its own URP asset, so set the
quality level before `Apply`, which writes render scale onto that level's asset. `Apply` throws naming the first knob
out of range before it writes anything. Systems read their knobs from `PresentationQuality.Current`, which resets to
full detail on play.
