# Squad figures

[Docs](../README.md) ▸ [Presentation](README.md) ▸ Squad figures

How a squad draws as bone-animated soldiers ([bone animation](animation.md#bone-animation)): their clips, looks,
action gear and deaths. For game developers setting up infantry.

## Figures

`SquadFiguresAuthoring` on a squad unit draws it as hand-placed bone-animated figures: children of its `Model`, each
with `BoneAnimatedAuthoring` renderers sharing one `BoneClipTable`. Figure i shows `SquadMember` i, so counts must match
(`SquadFiguresRule`).

Each figure has a `FigureClipSet` that picks clips from the table by name: legs and fire per posture, a whole-body clip
per `MemberAction` and deaths per posture. Every entry is required: an unset one or a missing name fails the bake and
nothing falls back. `SquadFigureSystem` plays them; a clip with a `groundSpeed` plays at the figure's speed over that,
so feet don't slide. The squad records each figure's clips, and every figure part (`FigurePart`, added at bake) picks
up a change itself, so only chunks with a changed part are written. `SquadFigurePlacementSystem` stands each figure on the ground under its own feet (`NavGround.Footing`), so a squad on a slope neither sinks nor floats, and turns a figure to its weapon's `WeaponPose` yaw while it fires (a
launcher or an extra weapon aims on its own; a hull-fixed rifle turns the squad), else to its cover heading, else to
the squad's facing.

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

A dead member's figure plays its fall (the shot fall, or the blast fall for the side the blast came from) and hides
after `dieHold`. When the bone set has a ragdoll, `CorpseSystem` decides at the handover, `handoverTime` into the fall:
a figure within `cameraDistance` of the camera, with a pose slot free, becomes a `Corpse`; the rest keep their fall.
A frame makes and hands over at most `DetailBudget.CorpsesPerFrameAt` corpses, nearest the camera first, so a blast
that kills hundreds spreads its cost over frames.

- A corpse draws through its own copies of the figure's renderers (`VisualPrefab.Copy`), listed in its
  `LinkedEntityGroup` at the figure's world place, in its look, so it outlives the squad ghost. The squad's figure
  hides.
- The handover reads the pose the fall draws now from the readable bone texture (`BoneTexture`, `Ragdoll.Skins`, the
  shader's sums) into the slot, so nothing pops. One capsule body per ragdoll body starts there in
  [physics world 1](README.md#physics), where it lands on the terrain, buildings and vehicles, moving as the clip did
  over its last row, joined by `PhysicsJoint.CreateRagdoll` with the baked limits. A blast death adds `blastSpeed`
  away from the blast and `blastLift` up.
- `CorpsePoseSystem` writes each bone into the slot as its body moved since the handover (bones without a body ride
  on `boneBodies`) and keeps the copies' render bounds round the bodies. Once every body is under `restSpeed` for
  `restTime`, or after `settleTime`, the bodies go and the slot keeps the last pose. The corpse and its slot go at the
  figure's hide time.
- The client never sees the last member die: the ghost goes the tick it does, often with every member in one blast. Each
  squad keeps a cleanup `SquadEnd` and a `ShownFigure` per figure (place, posture, fall). Every squad's death plays a
  death cue, sound or not (`CueWriter`), so when the ghost goes and a seen death cue naming its `SpawnNumber` (kept on
  `SquadEnd`) comes within `CueWait`, its figures still on show wait to fall as corpses copied from the prefab: falling
  ones carry on, living ones fall as if shot, then hand over as above. One the frame's budget leaves waits, and past
  `FallWait` it hides with its squad. A ghost that goes into fog has no death cue and leaves nothing.

The tuning (`RagdollTuning`) sits on the `BoneAnimationSet` beside its ragdoll bodies and bakes through the clip table
into `FigureClips.Ragdoll`. Headless and server worlds run none of this, and a `-nographics` client keeps no slots.
