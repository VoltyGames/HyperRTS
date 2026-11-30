# Destruction

Building sections and toppling scenery; presentation is in [client](../presentation/destruction.md). `DamageSystem` routes hits into sections through `SectionDamage` and fells `Topple` pieces away from their `LethalHit`.

| Type | Role |
| --- | --- |
| `DestructibleAuthoring` | Scenery with health and remains. Only explicit attack orders target it |
| `SectionsAuthoring` | A building made of sections that break on their own |
| `SectionMaterial` | What a section is made of, with a damage multiplier per `DamageType` |
| `ToppleAuthoring` | Scenery that falls away from the hit that killed it |
| `StretchPartsAuthoring` | A prop the map builder stretches. Only the middle span scales |

## Sections

`SectionsAuthoring` splits a building into up to 64 `Section`s (walls, roofs, floors). Each is a box with a share of
the health, a `SectionMaterial`, a floor, the sections it rests on, and flags for anchored (stands on the ground) and
exterior. The building's health is the sum of its sections'.

- **Filling the list.** **Fill from parts** lists sections from `<Name>_Intact` children and their `<Name>_Broken`
  siblings and guesses the rest. For a building from the structure tool
  ([tools](../../../docs/art/generators.md#structure-builds)), **Fill from model** reads the sections its model's import
  keeps (`ModelSections`, from the intact and holed meshes' FBX properties): materials,
  floors, supports, rests (what its debris lies on, as `supports`), facing, holes and parts (nodes with `section` but no `order`), and gives a mount to the section whose parts hold its
  muzzle, turret or barrel. It measures each box from the intact mesh and takes the `In`, `Out` and `Collapse` break clips from the
  [rigid](../presentation/animation.md#rigid-vertex-animation) clip table. Map material names in `materialNames`. A refill keeps existing shares and decks. `SectionsRule` checks pairs, materials, clips, parts, mounts and grounding.
- **Overlay.** The Scene view's **Sections** overlay (`SectionsOverlay`) draws a selected or open sectioned
  building's boxes and names, anchored ones green, with lines to holders.
- **Parts and weapons.** A section lists `parts` (a turret, a door) and `weapons` (mount indexes, 0 the
  main weapon, 1 and up the `extraWeapons`). While the section is broken or holed, its parts hide through
  `HideReason.Section` like its intact model and show on repair. Its mounts are silent while it is broken
  (`WeaponMount.Silenced`) and fire again after repair.
- **Hits.** A direct hit lands in full on the first section its line enters, and its splash on the others in reach.
  The section's material multiplies the damage after the building's armor. A section at 0 breaks.
- **Collapse.** `SectionCollapseSystem` floods supports up from the anchored sections after each break. Whatever no
  longer reaches the ground falls level by level. A section needing all its supports (`needsAllSupports`, such as a
  bridge span) falls with either one.
- **Floors.** `FallenFloorSystem` hurts and ejects a fallen floor's passengers and closes its slots until rebuilt.
- **Garrisons.** A `Shelter` takes its protection from the standing share of its exterior sections' health.
- **Paths and rubble.** Standing sections on the ground stamp `NavObstaclePart`s. `SectionSettleSystem` opens broken
  ones and leaves crushable rubble where an outer wall fell.
- **Repair.** A heal rebuilds the latest broken section that can stand first.
- **Repairable.** Ticking `repairable` lets any owner's builders repair a neutral building such as a bridge, needing
  no owner or finished site. Its health never drops below 1, so it stays as a wreck.
- **Decks.** A section with `deck` carries a `NavAreaPart`: it stamps its deck while standing and opens the cells to
  what lies below while broken. A deck building closes no `NavObstaclePart`.
- **Clients** receive only `SectionedBuilding.Broken` (a ghost field, or in the scenery change of non-ghost scenery,
  see [networking](../networking.md)), and `SectionViewSystem` shows the models.
