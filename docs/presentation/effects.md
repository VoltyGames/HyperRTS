# Effects

[Docs](../README.md) ▸ [Presentation](README.md) ▸ Effects

Visual effects: the rig prefab, VFX Graph conventions, the generated graphs, pools and loop lights. For artists and
developers making an effect. Building a graph step by step is in [editor](../editor/README.md#effect-graphs).

## Effects

An `EffectRig` is a prefab whose root holds child `VisualEffect` graphs, authored +Y up and +Z forward. Impacts turn +Y
to the ground normal. A rig may list variant rigs, played at random. The validator names a broken rig: a graph without
an asset, one that plays on its own (an Initial Event Name) or one without `Density`.

A graph must expose `Density`, which takes the effect detail share, and handle a `Burst` event. `EffectGraph` sends it
with the pose as attributes: `position`, `direction`, `axisZ` and `scale`. A graph drops events until it has run once,
so bursts in the frame the pool spawned it wait. `PlaceAtBurst.hlsl` (Place At Burst) serves graph authors as a Custom
HLSL block.

A graph that exposes `Speed` streams, for loops and trails. `GraphStreamPool` keeps copies of the rig's stream graphs,
and each frame the stream sets `From`, `To`, `Up`, `Forward`, `Scale`, `Speed` and `Density`, and sends `Play`. When a
stream is dropped, the copy gets `Stop` and returns to the pool once its particles are gone, so stopping fades rather
than cuts.

### Authoring

| Authoring | Plays |
| --- | --- |
| `EntityEffectsAuthoring` | A rig per cue slot. Fire plays at a `muzzle` socket; a `tracer` rig streaks from the muzzle to where an instant-hit round lands |
| `ImpactAuthoring` | A rig per surface material where a weapon's shots land, and the marks they leave on open ground |
| `HitMaterialAuthoring` | Sets what an entity is made of, for hits on it |
| `LoopEffectsAuthoring` | Rigs that stream while shown, such as exhaust or smoke |
| `EffectTrailAuthoring` | A rig along a projectile's path |
| `MotionDustAuthoring`, `RotorWashAuthoring` | Dust by ground material and speed, or under a low rotorcraft |

### Tracers

An instant-hit weapon with `tracerEvery` above 0 (set on its `WeaponStats`) marks every Nth shot as a tracer. The simulation raises a
`Tracer` cue for it, from the muzzle along the shot, its `Radius` the length to where the round landed or the target
stood. Only a weapon with a tracer rig on its entity raises one, so other weapons add no cues.

`EffectPlaybackSystem` hands the cue to `TracerFlights`, which streams the rig's stream graphs (a recipe layer with a
rate, as for a trail) from the muzzle to the end at the rig's `tracerSpeed`, one stream per tracer, and stops it on
arrival. A tracer is presentation only: it carries no state and never changes the hit. A streak is the layer's own
length, which with the rate per metre makes a short bright dash that moves with the stream.

Rigs play through [cues](../simulation/support.md#cues), on the client, only for cues it can see.

## Generated graphs

`EffectGraphBuilder` (Editor/Effects) generates a graph from the `<Graph>.effect.asset` recipe beside it. A recipe is a
list of layers, each one system of a kind (`glow`, `puff`, `sixway`, `ring`, `debris`, `spark`, `strip`, `distort`,
`source`) with plain fields for bursts or rates, ranges, shape, forces, curves over life, textures and meshes. Every
layer gets placement, `Density` and fog of war. Edit the recipe, never the graph.

Quads face the camera, so smoke stays round as the camera turns: `EffectLayer.OrientMode` picks the VFX Orient mode
from the kind and the layer's `orient`. Sparks turn along their velocity, an `Upright` layer turns only about
world up, a `Flat` layer lies on the ground facing up, as a blast's ring does, and the rest face the camera plane.
A flat `puff` is drawn as a URP
decal projected down onto the ground (`EffectLayer.Projected`), so it follows the terrain and takes its light; it
needs the renderer's Decal feature. Other flat kinds stay quads. A new kind needs its mode there;
`EffectGraphBuilderTests` fails until it has one.

`distort` layers refract the opaque texture through `HyperRTS/EffectDistort`, which needs the camera's opaque and depth
textures. `sixway` and `ring` layers are lit through `HyperRTS/EffectSixWay` and draw their sheet as baked: soft edges
and a column's faded source belong in the sheet, not the layer.

The placement and motion blocks (`Graph*.hlsl` under `Presentation/Effects/Shaders`) are Custom HLSL blocks. VFX Graph
reads which attributes a block writes from assignments to `attributes.<name>` in the block's own file, so a block
assigns every attribute it changes itself: one that hands `attributes.position` to a shared helper as an `inout`
argument compiles, but its writes are dropped and every particle stays at the world origin.

All reflection into VFX Graph's editor model sits in `GraphModel`. `EffectGraphBuilder.Problem` names a missing or stale
graph, and `EffectGraphBuilder.ShaderErrors` compiles a built graph's shaders so tests catch errors before first draw.

## Pools and playback

`EffectPool` keeps one instance per prefab and replays it for every event, never instantiating per shot.

A rig with `shake` above 0 shakes the camera when it bursts: the pool collects a `CameraJolt` (the burst point, the
shake and the rig's own `shakeReach` and `shakeSeconds`, 0 for the camera's) in its `Jolts`, which the
[camera](README.md#input) reads in the next frame. A rig's `maxDistance` must cover its `shakeReach`, or the rig never plays for a far camera.
The pool plays what its callers
hand it, and every caller checks the local player's sight first: cue rigs by the cue, damage stages, spawn effects and
section breaks by the ground they burst on. Give it to the bursts a player should feel, such as vehicle deaths, shells
and collapses, never to small arms.

| Effect detail | Particles | Extra |
| --- | --- | --- |
| Low | 35 % | Loop range halved, no ambient life |
| Medium | 70 % | Smoke shadows |
| High | 100 % | Smoke shadows, light flashes and fire lights |

Two parts on a rig's root join loops to the scene's light: `LoopLight` (a flickering point light, given to the nearest
loops on High) and `SmokeShadow` (a smoke column, drawn into the sun's cookie from Medium up, see
[atmosphere](environment.md#atmosphere)).
