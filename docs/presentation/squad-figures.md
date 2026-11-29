# Squad figures

[Docs](../README.md) ▸ [Presentation](README.md) ▸ Squad figures

How a squad draws as bone-animated soldiers ([bone animation](animation.md#bone-animation)): their clips, looks,
action gear and deaths. For game developers setting up infantry.

## Figures

`SquadFiguresAuthoring` on a squad unit draws it as hand-placed bone-animated figures: children of its `Model`, each
with `BoneAnimatedAuthoring` renderers sharing one `BoneClipTable`. Figure i shows `SquadMember` i, so counts must match
(`SquadFiguresRule`, which also checks the clip names and the figure parts).

Each figure has a `FigureClipSet` that picks clips from the table by name: legs and fire per posture, a whole-body clip
per `MemberAction`, the cover clips, the clips played once, and deaths per posture. Every entry is required: an unset
one or a missing name fails the bake and nothing falls back. `SquadFigureSystem` plays them; a clip with a
`groundSpeed` plays at the figure's speed over that, so feet don't slide. A shot while the fire clip still plays lets
it run on, and one after it ends plays it again.

A squad's fire cue plays its flash at every shown figure firing that weapon pose, at the muzzle bone its weapon
renderer names (`BoneAnimatedAuthoring.muzzle`) in the figure's current pose, along the barrel. A figure squad plays
no flash at the squad itself; its fire sound plays once there.

A figure's speed is measured from its movement and averaged over a short time, but one that has stayed under the walk
stop speed for `HaltAfter` takes speed 0 and idles at once.

A halted figure idles from a list. `idle` holds three lists per posture, by the squad's state: relaxed, alert (a shot
fired or fire taken within the set's `alertSeconds`, read from the figures' own shots and `Suppression`, since the
squad's target isn't replicated) and pinned (suppression at or over `SquadRules.PinnedAt`); `cover.idle` is a list
too. Every list needs a clip. A figure picks one clip from its list, starts it at its own point in the clip and picks
again after `idleRepick` seconds (a range) or when its list changes, so a squad stops idling in unison. The pick and
its start come from the figure's `FigureLook.Seed` (its squad's spawn number and index) and a counter (`FigureIdle`),
so every client and a replay agree and nothing is replicated.

A halted figure that isn't working plays a whole-body clip once (`FigureOneShot`) when its replicated state changes:
a hit on a living member (`hit`, by posture), a posture change (`postureChanges`) and, while crouched, a rise in its
squad's `Suppression` past `duckRise` (`duck`), then not again for `duckRest` seconds, so a squad under steady fire keeps fighting. Moving
cuts it short, since the clips play in place. A crouched member in cover loops a `cover.idle` pick, or `cover.peek`
while its squad has suppression, and fires with the crouch clips. The squad records each figure's clips, and every
figure part (`FigurePart`, added at bake) picks up a change itself, so only chunks with a changed part are written.

`SquadFigurePlacementSystem` stands each figure on the ground under its own feet (`NavGround.Footing`), so a squad on
a slope neither sinks nor floats. It turns a figure to its weapon's `WeaponPose` yaw while it fires (a launcher or an
extra weapon aims on its own; a hull-fixed rifle turns the squad), else to its cover heading, else to the squad's
facing.

## Action gear

While a figure plays an action, `FigureGearAuthoring` on one of its renderers swaps what that
renderer draws: it lists a mesh per action (`None` for no action) and draws nothing for an action it doesn't list.
A tool renderer lists only the work actions, so it draws nothing while idle; the weapon renderer lists its hand mesh
for `None` and its slung mesh for the rest. The baker puts every mesh in the render mesh array, and a part redraws
only when its figure's action changes, which always comes with a clip change, so a squad that keeps doing the same
thing costs nothing more. A hidden tool carries `HideReason.Gear`. Corpses copy the gear of the action the figure
died doing. A gear renderer can't also be a `FigureBodyAuthoring`, and a missing mesh fails the bake naming the
figure and action (`SquadFiguresRule`).

## Variety

`SquadFigureLookSystem` gives each figure a `FigureLook` once, seeded from the squad's `SpawnNumber`
and the figure's index, so every client and a replay agree: a uniform scale about the feet, a fabric tint
([team colour](rendering.md#team-colour)) and dust, within the ranges on `SquadFiguresAuthoring`. The body renderer's
`FigureBodyAuthoring` lists the meshes it may draw; figures sharing a list draw different ones while it allows. The
baker puts them all in the render mesh array, so a pick only rewrites `MaterialMeshInfo`. An empty list fails the bake.

A figure may name one other model: an `upgradedRoot`, swapped in when the member's `Weapon` differs from its
`BaseWeapon`, or an `emplacedRoot`, shown while the squad is `Emplaced` and the member takes a crew place. Naming both
is an error. `deployedModel` is a child (a gun on its tripod) shown while the squad deploys (see
[combat](../simulation/squads.md#squads-and-members)).

## Deaths and ragdolls

A dead member's figure plays its fall (the shot fall, or the blast fall for the side the blast came from) and stays
down for at least `dieHold`. Past it, a fallen figure or corpse goes at once when it is out of the camera's view, and
while more than `DetailBudget.FallenAt` the effects quality allows lie on show, the first fallen fade out over
`SquadFigures.FadeTime` (`FallenFigures`, through the fog's `RevealFade` dither). When the bone set has a ragdoll,
`CorpseSystem` decides at the handover, `handoverTime` into the fall: a figure within `cameraDistance` of the camera, with a pose slot free, becomes a `Corpse`; the rest keep their fall.
A frame makes and hands over at most `DetailBudget.CorpsesPerFrameAt` corpses, nearest the camera first, so a blast
that kills hundreds spreads its cost over frames.

- A corpse draws through its own copies of the figure's renderers (`VisualPrefab.Copy`), listed in its
  `LinkedEntityGroup` at the figure's world place, in its look, so it outlives the squad ghost. The squad's figure
  hides.
- The handover reads the pose the fall draws now from the readable bone texture (`BoneTexture`, `Ragdoll.Skins`, the
  shader's sums, fade included) into the slot, so nothing pops. One capsule body per ragdoll body starts there in
  [physics world 1](README.md#physics), where it lands on the terrain, buildings and vehicles, moving as the clip did
  over its last row, joined by `PhysicsJoint.CreateRagdoll` with the baked limits. A blast death adds `blastSpeed`
  away from the blast and `blastLift` up.
- `CorpsePoseSystem` writes each bone into the slot as its body moved since the handover (bones without a body ride
  on `boneBodies`) and keeps the copies' render bounds round the bodies. Once every body is under `restSpeed` for
  `restTime`, or after `settleTime`, the bodies go and the slot keeps the last pose. The corpse and its slot go as a
  fallen figure does.
- The weapon leaves the hand with the ragdoll. The corpse's weapon is the copy of the gear part that draws in the
  hand while the figure does no action, whose `GearMesh` entry for the death action names its main bone and bind
  bounds (read from the mesh at bake). At the handover `WeaponDrops` gives that copy one shared pose slot of identity
  skins, so it draws as modelled, and a `FallingWeapon` moves it as one rigid piece (`FallingWeaponSystem`, no
  physics): from the carrying bone's pose, a short toss to one side and a spin under gravity, to the corpse's ground
  height, lying turned only about the vertical. It then stays still. Its toss, spin and heading come from
  `FigureLook.Seed`, so every client agrees. It hides, fades and goes with its corpse, and a figure with no weapon,
  one hidden by its action, or no ragdoll drops nothing.
- The client never sees the last member die: the ghost goes the tick it does, often with every member in one blast. Each
  squad keeps a cleanup `SquadEnd` and a `ShownFigure` per figure (place, posture, fall). Every squad's death plays a
  death cue, sound or not (`CueWriter`), so when the ghost goes and a seen death cue naming its `SpawnNumber` (kept on
  `SquadEnd`) comes within `CueWait`, its figures still on show wait to fall as corpses copied from the prefab: falling
  ones carry on, living ones fall as if shot, then hand over as above. One the frame's budget leaves waits, and past
  `FallWait` it hides with its squad. A ghost that goes into fog has no death cue and leaves nothing.

The tuning (`RagdollTuning`) sits on the `BoneAnimationSet` beside its ragdoll bodies and bakes through the clip table
into `FigureClips.Ragdoll`. Headless and server worlds run none of this, and a `-nographics` client keeps no slots.
