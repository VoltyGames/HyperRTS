# Combat modules

[Docs](../README.md) ▸ [Simulation](README.md) ▸ Combat, Destruction, Stats, Veterancy, Upgrades, Auras, Abilities, Status, Vision

Targeting, damage, buildings that break, stat modifiers and sight. How weapons fire is in [weapons](weapons.md),
squads and cover in [squads](squads.md). Code sits in `Simulation/Combat/` sub-folders, namespace
`HyperRTS.Simulation.Combat.<Folder>`: `Weapons`, `Projectiles`, `Targeting` and `Damage`. Death is in
[weapons](weapons.md#death-and-remains).

## Combat

An armed unit picks the nearest hostile its team can see, closes to range and fires. A target in fog or hidden by
stealth is never auto-acquired, so long-range weapons need a spotter; explicit attack orders still reach past sight.
Every hit goes through one damage queue, so armor, splash and kill credit apply to all of them. Two kills skip it on
purpose: a destroyed container's passengers die with the container's killer credited, and a collapse only totals
sections that hits already broke.

| Type | Role |
| --- | --- |
| `WeaponAuthoring` | The primary's `stats`, turreted, acquire range, leash, stance and `extraWeapons` |
| `WeaponStats` | One weapon: its hit, cooldown, projectile and trajectory, muzzles, aim, range, minimum range, `WeaponTargets` (Ground, Naval, Air, Projectile), needs deploy, firing arc, `guided`, ammo, salvo, spread. The primary and each extra weapon carry one |
| `WeaponMount` | One weapon at runtime. `WeaponMounts` wraps the buffer: its `Primary` comes first, then the extras. Server only |
| `DamageProfile` | What a hit deals: amount, `DamageType`, garrison factor, cover piercing, suppression, splash. Splash deals full damage inside `CoreRadius`, then falls off to `EdgeFactor` at `SplashRadius`. `DamageSettings` is its inspector block |
| `DeployableAuthoring` | Deploy and pack-up times for a unit that deploys to fire |
| `ArmorAuthoring` | Multiplier per `DamageType`, plus front, side and rear |
| `DamageEvent` | A queued hit, written through `EventWriter<DamageEvent>`. A negative amount heals. `Direct` and `Typed` build the hits that have no weapon: repair, crushing, falling floors, auras, status damage |
| `CombatStance` | Aggressive, Defensive, HoldPosition or Passive, with the acquire range and leash |
| `LastAttacker` | Who gets the kill credit |

The combat phase runs in nested groups from `SystemGroups.cs`, after the fog and sight systems:

| Group | Systems, in order |
| --- | --- |
| `TargetingSystemGroup` | `AttackOrderSystem`, `TargetAcquisitionSystem`, `EngagementSystem`, `FireMissionSystem`, `DeployFacingSystem` |
| `WeaponSystemGroup` | `AmmoRefillSystem`, `WeaponTargetSystem`, `WeaponPoseSystem`, `WeaponFireSystem` |
| `ImpactSystemGroup` | `ProjectileSystem`, `ImpactSurfaceSystem` |

So a target picked, a chase halted or a fire mission point aimed this frame is turned onto and fired at the same
frame. A system elsewhere orders against a group, not a system inside it (`StealthSystem` runs after the weapons,
`CraterSystem` after the impacts). `DamageSystem` applies all damage last in the combat phase, scaled by
`DamageFactors` (armor by type and side, then damage taken). Idle units look for targets every 4th frame.

**Engagement.** `Engager` runs one unit's `AttackTarget` each frame. `TargetLookup.KeepsAttacking` is the one rule
for letting go, shared with `AttackOrderSystem`: an ordered target must stay attackable, one the unit picked itself
a valid target, and the primary must not have run dry. A kept target is measured (`AttackRange`: the gap, the
primary's reach and the band of every weapon that joins), then a target the unit picked itself is released outside
its firing arc, past its leash or inside its minimum range. An ordered attack chases indefinitely.

**Extra weapons.** The primary sets how a unit engages; orders and the AI read only it. Extra weapons fire at the
unit's target when they can hit it, and the unit halts at the longest reach among them while the primary holds fire
until it is in its own range. An independent one picks its
own target, such as a missile that engages aircraft while the gun shoots tanks. An extra weapon may need research,
and may carry limited rounds. An aircraft goes home when all its limited weapons are empty. Each fires its own Fire
cue, filled in order from index 1 by `mountFire` on the sound and effect authoring; one without an entry is silent.
`WeaponTargetSystem` gives each weapon its target for the frame and `WeaponFireSystem` fires through
`Shooter.TryFire`. A weapon with `MinRange` never picks targets inside it and backs off when ordered to attack one.

**Line of fire.** Direct fire and rockets need a clear line from the shooter's eye to the target's top over the ground
and solid sight blocks (`SightBlockers`). Scans skip blocked targets; an ordered attack closes in until its line
clears. An instant hit waits for the whole line; a round only for the ground, as it hits a solid block in its way,
never bare ground. A round launched through dense smoke loses its lock and flies to the aim point.

**Reach.** `TargetLookup.Reach` is a weapon's range against one target. A passenger firing out of a container gains
`ContainerAuthoring.passengerRangeBonus`. Direct fire and rockets from above their target gain range per metre of
height (`SightRules`); ballistic fire does not. Range has three measures, each named once:

| Measure | Used by | Helper |
| --- | --- | --- |
| Edge to edge between footprints | Units against units | `TargetLookup.Gap`, `TargetLookup.Reaches` |
| Centre to point on the ground plane | Fire missions, their AI and preview, strikes | `Weapon.PointGap`, `Weapon.ReachesPoint` |
| Straight line in 3D, centre to projectile | Interceptors | `Weapon.ReachesInFlight` |

A system that builds a `TargetLookup` calls `TargetLookup.Require` in `OnCreate`, which holds it until the fog, sight
rules and sight blockers exist, and creates its `TargetQueries` there to pass to `Update`: the lookup travels into
jobs, which can't carry a query.

## Stats

Upgrades, veterancy, auras, status effects and difficulty all change stats through one `StatModifier` buffer and one
formula, and each source can be removed later:

```text
value = (base + Add) × (1 + ΣPercent)
```

A `StatModifier` names a `Stat` (MaxHealth, Damage, Range, Income and so on) and its `StatSource`. Authoring lists
`StatBonus`es, turned into modifiers by `StatBonus.ToModifiers`; auras and status effects keep `GrantedModifier`s and
copy them onto whoever they affect.

`StatBaseSystem` records each stat's base at spawn and `StatSystem` recomputes at the end of the frame when modifiers
change. Fields marked `[StatField(stat)]` go through one generic chunk job each; health (a `MaxHealth` change keeps
the health fraction) and weapon mounts have their own.

A `DamageTaken` modifier may name a `DamageType`. A hit is scaled by the untyped modifiers times those of its type,
each part floored at 0 so a resist never heals. `GuidedDamage` scales `guided` weapons only, on top of `Damage`. Other stats read only untyped modifiers, and a typed bonus on them
fails the bake.

## Veterancy

Units gain ranks from kills. `VeterancyAuthoring` sets thresholds and bonuses. A kill pays the victim's resource cost
times `MatchRules.ExperiencePerCost` to the last hostile attacker. Only `Experience.Rank` is a ghost field, for the
health bars and the selection panel; the points stay on the server.

## Upgrades

An upgrade is a research prefab with `UpgradeAuthoring`: stat bonuses per target type. Once researched it applies to
the owner's matching entities, including ones built later.

## Auras

`AuraAuthoring` makes an aura with a radius, target filter, stat bonuses and heal or damage per second. Every 0.25 s
each entity's `AuraPresence` lists the auras it is in. The same aura never stacks. Games read `AuraPresence` for their
own effects.

`countered` drops the aura from an entity that also stands inside a same-named aura of a hostile owner, whatever
either aura targets, so opposing fields cancel where they overlap. `coversMinimap` enables a replicated
`MinimapCover` (carrying the aura's owner) on the owner's and allies' entities in its radius, whatever `affects`
says, so hostile minimaps leave them off; a countered aura loses that cover where a hostile one overlaps.

## Abilities

`AbilityAuthoring` gives a unit a cooldown ability. It can target nothing, a point or an entity, and can require a
building. Built-in effects spawn a prefab or deal area damage or healing; for others a game reads this frame's
`AbilityActivation`. A self-targeted ability fires on every ready caster, an aimed one walks the nearest caster into
range. Player powers are `Ability` entries on the player entity.

`Ability` is the fixed definition and never replicates; clients bake it from the same prefab. The running cooldown is
the replicated `AbilityCooldown { Id, Remaining }` buffer, matched by id.

A smoke screen is an ability whose spawned prefab carries a dense porous `SightBlock` and a `Decay`: it blocks sight
and breaks guided rounds' lock until its lifetime ends.

## Status effects

A status effect is a prefab with `StatusEffectAuthoring`: a duration, a stack rule, stat bonuses (damage taken ones
may name a damage type) and damage over time, all per stack. Its type id is the hash of its name.

Game code applies one by writing a `StatusRequest` through `EventWriter<StatusRequest>`; an entity-targeted ability
applies its `statusEffect` on use. `StatusEffectSystem` runs just before `DamageSystem` on the server, so an effect
applies in the frame it is cast and damage over time lands in the frame it ticks, credited to whoever applied it.
Clients get only the type id and end time for the HUD.

## Vision

Each team sees what its units see. `FogOfWar` holds visible, explored and detected cells per team.

| Type | Role |
| --- | --- |
| `VisionRange` | Sight radius |
| `StealthAuthoring` | Hidden unless detected, and revealed for a while after firing. `inConcealment` hides it only in concealing cover |
| `DetectorAuthoring` | Detection radius. Detects nothing while `Offline`, so a radar goes blind on low power |
| `MinimapBeaconAuthoring` | While alive, finished and powered, hostile minimaps show it as a pulsing ring, through fog |
| `RememberedInFog` | Leaves a last-seen memory when it leaves sight. On buildings by default |
| `SightBlockAuthoring` | A box that blocks sight: solid below `height` (houses, walls, wrecks), porous below `porousTop` with a `density` per metre (tree crowns, smoke), and concealing still infantry when `conceals` is set. **Fit to model** fills the solid box |
| `CropCoverAuthoring` | Bakes the map's `CropCoverMap` from each crop's `sightDensity` |
| `GameEntityAuthoring.tall` | A `TallTarget`, as tall as a vehicle or building: seen over cover that hides infantry |
| `MatchAuthoring.sight` | `SightRules`: what high ground is worth to sight and direct-fire range, and the reveal distance |
| `ContainerAuthoring.eyeAboveRoof` | Passengers of a container with a sight block see from this far above its top |

- **Layers.** Vision updates 10 times a second. A target's `SightLayer` picks its plane: `FogOfWar.Visible` holds
  cells seen at 1 m, for infantry; `VisibleTall` those seen at 3 m, for a `TallTarget`; `VisibleAir` every cell
  inside a viewer's range, for a unit on the Air nav layer, since nothing on the ground hides an aircraft.
  `SightLayers` holds the rule, and `CanSee` and `IsHiddenFrom` take the layer.
- **Rebuild.** Each viewer keeps its sight in a `SightArea`, redrawn only when it moves cell, its eye, reach or team
  changes, or `SightBlockers.DirtyTiles` marks a change near it. `FogMergeJob` merges the areas.
- **High ground.** `HighGroundSystem` measures each cell's ground against the local mean when the map loads. A viewer
  on high ground sees further per metre of rise, up to a cap.
- **Blocks.** `SightBlockSystem` stamps enabled blocks onto the fog grid when they change. Remains turn theirs off as
  they are buried. Sight rays take density per metre from woods, crops and smoke the eye is below, so a viewer above
  the canopy sees over. Crushers flatten crop cover (`CropFlattenSystem`) in every world, so client fog matches.
- **Concealment.** `FogOfWar.Close` holds cells near a team's ground units. A `Concealment` (none, `Concealed`,
  `Stealthed`) goes with every check: stealth shows only to detectors, concealment also to close ground units. A cue
  carries its source's concealment and sight layer, so it reaches whoever could see the source.
- A viewer's own block, or its container's, hides nothing from it. Garrisons see from above the roof.
- Hidden enemies can't be selected or seen, but splash still hits them. A memory clears when its spot is seen again.
