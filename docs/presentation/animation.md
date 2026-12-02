# Animation

[Docs](../README.md) ▸ [Presentation](README.md) ▸ Animation

How models move on the client: baked bone and vertex animation, machines and the motion rig; infantry draw with
them as [squad figures](squad-figures.md). All of it is cosmetic and reads replicated state. For artists and game developers setting up a unit or building.

## Bone animation

`HyperRTS/LitTeam` with `_BONES` skins a mesh from a bone animation texture, so crowds of animated infantry draw as
instanced static meshes. The source is a `BoneAnimationSet` asset (editor-only, so rig models and clips never reach a
build):

- `rig`: a model with a Generic or Humanoid rig; `skeleton` names the node holding the skinned mesh.
- `clips`: name, AnimationClip, loop, `inPlace`, speed and `bothHands`. A Generic clip finds bones by path, so clip
  file and rig must name the same bones under the same parent. `inPlace` strips the root's ground travel and records
  it as `groundSpeed`.
- `rootBone` is the hips and must be the skeleton's first bone; `upperRoot` roots the upper body, which plays its own
  clip.
- `sockets`: each is a rig node where gear sits, such as a rifle's grip under the right hand, and bakes as a bone of
  its own after the skeleton's. A socket with a `support` (a node under it, where the other hand holds the gear) and
  a `supportHand` bone swings its gear about the socket in `bothHands` clips, so the support meets that hand.
- `parts`: meshes to export. A node with a `socket` is gear carried by that socket's bone, so weapons are swappable
  meshes modelled about their grip, in the rig's own axes. A `sling` socket bakes the same part a second time,
  `<Set>_<Part>_Slung`, where it rides while the hands hold a tool (a rifle on the back). A part that shoots names
  its `muzzle`, an empty under its node at the barrel's end with +Z along the barrel, which bakes as a bone of its
  own swinging with the part; its name must be unique in the set.
- `meshLods`: Mesh LOD levels Unity generates below each part mesh, so one renderer per part draws near and far
  without a LOD Group. They are index ranges over the same vertices, which the bone texture still finds.

**Bake** from the set's Inspector context menu or the `bone bake [set]`
[command](../editor/README.md#commands). It writes `Generated/` beside the set: a bone texture, a `BoneClipTable` and a
plain mesh per part, and reloads the meshes and texture so open scenes draw the new bake. A skinned part whose bind
pose differs from the skeleton's fails the bake. Upper-body bones are written relative to the root bone of their
frame, so the shader sets the upper body's clip on the hips of the legs' clip, and firing over a walk keeps the torso
on the walking hips. The texture has a row per clip frame and one more after them: its first texel per bone holds the
bone's rest joint in mesh space, which a fade blends about.

A squad figure's idle is a list of clips per posture and alertness, from which each halted figure picks and starts
at its own point ([squad figures](squad-figures.md#figures)), so a table may hold several idle clips for one set.

A clip switch fades from the pose shown at the switch over the material's `_BoneFadeTime`, blending each bone's
rotation (normalized quaternion lerp) and its rest joint's position apart, so limbs keep their length; skinning
matrices must be rigid. The material turns on `_BONES`. `BoneAnimatedAuthoring` on a renderer bakes the start clip, render bounds and a
`PoseSlot` of -1. Game code plays a clip with `PlayingClip.Switch` using `SystemAPI.Time.ElapsedTime`, so pause and
replay speed apply. Bone and rigid clip renderers carry Entities Graphics' `PerVertexMotionVectors_Tag`, so LitTeam's
motion vector pass draws them every frame and poses each vertex at `_LastClipTime` as well as `_ClipTime`: upscalers
and TAA see the animation move, not only the unit.

A renderer whose `PoseSlot` is 0 or above draws a live pose instead of its clips: every bone's skinning matrix,
absolute in object space, from that slot of the global `_PoseSlots` buffer (DOTS instanced draws only). The material
default is -1 too, since slot 0 is a real slot. `PoseSlotSystem` keeps the `PoseSlots` singleton, uploads the slots
written each frame and caps how many may be taken by the effect level (`DetailBudget.RagdollsAt`: none on Low, 24 on
Medium, 48 on High). A slot holds up to `PoseSlots.MostBones` bones.

## Rigid vertex animation

`_VAT_RIGID` moves whole pieces instead of vertices (a sectioned building breaking). Its textures hold a column per
piece and a row per frame: `_Pos` the piece's pivot and `_Rot` its rotation, row 0 at rest. A vertex moves as
`pos[row] + rotate(rot[row], p - pos[0])`, its column in UV1.

A `RigidAnimationSet` bakes them from two models: the model, with the set's `pieces` listing its meshes that carry
the column, and its motion model `VAT/<Model>_Motion.fbx`. The motion model has an empty per piece with an integer `column` FBX property, keyed on every
frame of one take, and an empty per clip with `clip`, `startRow`, `frameCount` and `fps`. `VATImportRules` imports it
unreduced and keeps its pieces and clips inside it (`RigidMotion`), and gives the model beside it full-float UV1.
**Bake** in the set's Inspector context menu or `rigid bake` samples the take into half-float EXRs (the set's
`positions` and `rotations`, else `T_<Set>_Pos.exr` and `_Rot.exr` beside it) and writes the `VATClipTable`'s width,
clips and bounds, which reach as far as the listed meshes move. Sampling the curves needs no scene; a channel
without a curve keeps its node's pose. It fails, naming the column, when no vertex of the pieces reads one, since
every piece would move as the first.

`VATAnimatedAuthoring` beside the renderer bakes the start clip and bounds. There is no fade between clips.

## Machines

`MachineAuthoring` on a root and `MachinePartAuthoring` on each moving child animate pumpjacks, turbines, antennas,
cranes, launchers and doors. A part with no machine above it fails the bake. A part's motion is one of:

| Motion | Meaning |
| --- | --- |
| `Spin`, `Swing`, `Slide` | Rotate, rock or move to and fro along an axis |
| `Link` | A rod between two transforms |
| `Downwind` | Face the scene's `Wind` |
| `Raise`, `Extend`, `Stretch` | Turn, move or scale over a span of the machine's speed; packing up reverses it |
| `Point` | Keep an `aim` transform's bearing |

A machine's `runs` says when its clock turns: `Always`, `Powered`, `Producing`, `Firing`, `Deployed`, `Releasing`,
`Dropping`, `Building`, `Gathering`, `Unloading`, `Loaded` or `Charged`. The clock eases over `rampSeconds`. `Deployed` and
`Loaded` skip the ease and take the speed outright: the unit's deploy progress, or its harvester's cargo over capacity
(draining across the unload), so Raise, Extend and Stretch parts appear one by one as a truck fills, each over its own
span. Cargo modelled full size and flattened at rest (a y scale of 0.001, opened to 1000) grows from the bed; a `Stretch`
part under 1 cm thick on any axis is hidden (`HideReason.Flattened`), or its squashed faces would draw as a card.
`Building` runs while the builder's `BuildWork` flag is on and for `keepRunningSeconds` after; `Gathering` runs while the
harvester fills at a node and `Unloading` while it stands at the drop-off. `Charged` runs while one of its entity's
abilities is ready and for `keepRunningSeconds` after it fires, so a silo door stands open over a charged missile for
everyone to see. These read replicated state (`BuildWork`, `HarvestState`, `Harvester.CargoAmount`, `AbilityCooldown`), so clients show them. A `Building` machine needs `BuilderAuthoring` above it and
the harvester kinds need `HarvesterAuthoring`, or the bake fails.

A machine's `MachineClock.Moving` is true on frames its ramp changed. `LoopSoundSystem` plays the `Machine` loop of its
entity's `EntityLoopsAuthoring` while any of its machines moves, so a machine stalled partway, such as a harvester at
half load, is silent.

A door is a machine of its own. `Releasing` runs after the producer above it releases a unit, so enemies see it too: set
`rampSeconds` to the open time and `keepRunningSeconds` to that plus the time it stays open. Use `Raise` for a hinged
door, `Extend` for a sliding one and `Stretch` for a roll-up curtain. `Dropping` is for a cargo ramp or bomb bay under
an aircraft with `FlightAuthoring`. A `Releasing` machine without `ProducerAuthoring` above it, or a `Dropping` one
without `FlightAuthoring`, fails the bake.

## Cloth

A flag, pennant or banner modelled into a mesh waves on the GPU with LitTeam's `_CLOTH` toggle, so it needs no machine
or entity. The material names, in the mesh's object space, a point on the hoist edge (`_ClothHoist`), the run from the
hoist to the fly end (`_ClothAlong`) and the way it ripples (`_ClothSide`). Nothing at or behind the hoist moves, so a
pole, bracket or rod on the same material stays still; the ripple grows toward the fly end, runs faster and wider with
the scene's wind strength, plays on the clip clock (so it pauses with the game) and starts its phase from the object's
position. It deforms before the build reveal. A mesh with its own flag cloth and owner flag is a `FlagMount` instead
([flags](rendering.md#flags)).

## Motion rig

`MotionRigAuthoring` on a unit or building root moves the model's parts on the client; each part is one mesh whose
origin is its pivot. Its slots list turrets, barrels
and launchers that ease onto a `WeaponPose` index, wheels, rotors, and a tilt root (the hull) that follows the ground, or the deck it stands on.
An aircraft's tilt root leans instead: nose down at cruise speed and as it speeds up, nose up as it brakes, and
banked into its turns.
Traverse and elevation limits are weapon data; the rig only smooths the simulated pose.

A trailer slot swings a towed part, pivoted on its hitch, after the hull as a real trailer does: its angle to the
hull opens as the hull turns and closes as it rolls, held short of a jackknife. It is looks only; the unit still
moves and collides as one rigid hull.

**Fill from model** finds parts by art names: `Hull`, `Turret`, `Barrel`, `Launcher`, `Wheel_L01`, `Sprocket_L`,
`Idler_L`, `Rotor_Main`, `Trailer` (its axle length measured from the `Wheel_` parts under it). Numbered `Turret_01` aims weapon 0, `_02` weapon 1. It keeps slots already listed.
`MotionRigRule` checks every slot names a child and a weapon the unit has.

Road wheels (`Wheel_` parts, `followsGround`) lift to the terrain under them. Tracks bend with them through a
`TrackMeshAuthoring` on each track part, which must sit unrotated and unscaled against the rig.

The same component scrolls the tread. Each track sums the metres its side of the hull travels (`MotionRigTrack.Scroll`):
the distance rolled, plus the turn times the track part's x in rig space, so a pivoting hull runs its two sides opposite
ways. The sum wraps at 1000 m and reaches `LitTeam` as `_TrackTravel`, written only on frames the hull moved, and apart from the lift. A track
mesh's UV channel 0 must follow this belt convention: V runs along the belt in metres, one V unit per metre of belt,
increasing from front to back along the ground run, the way that run moves relative to the hull when the unit drives
forward; U runs across the belt. The shader subtracts the travel from V before the base map's tiling, so the tread
moves back as the hull goes forward, and the base, normal and mask maps scroll together. The 1000 m wrap shows as one
jump in the tread unless the tiled V length divides it.

The rig works out its pose on its own entity; each part, linked to its rig at bake (`MotionRigLink`), then poses
itself from it, so every job writes only the entities it runs on.
