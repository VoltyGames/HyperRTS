using HyperRTS.Presentation.Animation.Bones;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// Takes the weapon copy of a corpse out of its figure's hand when its ragdoll starts. The copy then draws a pose
/// slot of the bind pose, which every dropped weapon shares, and moves as a rigid <see cref="FallingWeapon"/>.
/// </summary>
internal sealed class WeaponDrops(EntityManager entities)
{
    private int _restSlot = -1;

    public void Drop(Entity root, PoseSlots slots, float now)
    {
        var corpse = entities.GetComponentData<Corpse>(root);
        if (corpse.Weapon == Entity.Null || !TryTakeRestSlot(slots))
        {
            return;
        }

        var gear = corpse.WeaponGear;
        var skin = entities.GetBuffer<CorpseBone>(root)[gear.Bone].Handover;
        var falling = FallingWeapon.Create(corpse.World, skin, gear.Bounds, corpse.WeaponSeed, now);
        var place = falling.Place(now);
        entities.AddComponentData(corpse.Weapon, falling);
        entities.SetComponentData(corpse.Weapon, new PoseSlot { Value = _restSlot });
        entities.SetComponentData(corpse.Weapon, new RenderBounds { Value = gear.Bounds });
        entities.SetComponentData(corpse.Weapon, place);
        entities.SetComponentData(corpse.Weapon, new LocalToWorld { Value = place.ToMatrix() });
    }

    // One slot of identity skins, so a mesh draws as it is modelled.
    private bool TryTakeRestSlot(PoseSlots slots)
    {
        if (_restSlot >= 0 && slots.Taken[_restSlot])
        {
            return true;
        }

        if (!slots.TryTake(out _restSlot))
        {
            return false;
        }

        for (var bone = 0; bone < PoseSlots.MostBones; bone++)
        {
            slots.Write(_restSlot, bone, float4x4.identity);
        }

        return true;
    }
}
