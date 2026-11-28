using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>The weapon of a figure that falls as a ragdoll leaves its hand and lies on the ground. Physics doesn't step here.</summary>
public class SquadFigureWeaponDropTests : SquadFigureRagdollFixture
{
    private static readonly AABB WeaponBounds = new() { Center = new float3(0f, 0f, 0.3f), Extents = new float3(0.05f, 0.04f, 0.5f) };

    [Test]
    public void ArmedFigureFalls_ItsWeaponLandsFlatOnTheGroundBesideIt()
    {
        var corpse = KillOneArmed();
        var weapon = _em.GetComponentData<Corpse>(corpse).Weapon;
        var start = _em.GetComponentData<FallingWeapon>(weapon).Start;
        Assert.AreNotEqual(_em.GetComponentData<Corpse>(corpse).Slot, _em.GetComponentData<PoseSlot>(weapon).Value);

        Advance(3f);

        var falling = _em.GetComponentData<FallingWeapon>(weapon);
        var place = _em.GetComponentData<LocalTransform>(weapon);
        var center = place.Position + math.mul(place.Rotation, falling.Pivot * place.Scale);
        var ground = _em.GetComponentData<Corpse>(corpse).World.c3.y;
        Assert.IsFalse(_em.IsComponentEnabled<FallingWeapon>(weapon), "still once landed");
        Assert.AreEqual(ground + WeaponBounds.Extents.y * place.Scale, center.y, 1e-3f);
        Assert.AreEqual(1f, math.mul(place.Rotation, math.up()).y, 1e-3f, "lies flat");
        Assert.GreaterOrEqual(math.distance(center.xz, start.xz), 0.4f);
    }

    [Test]
    public void ArmedFigureFalls_ItsWeaponGoesWhenItsCorpseDoes()
    {
        var corpse = KillOneArmed();
        var weapon = _em.GetComponentData<Corpse>(corpse).Weapon;
        Advance(DieHold * 3f);
        Assert.IsTrue(_em.Exists(weapon), "in view past its hold");

        _camera.transform.rotation = Quaternion.LookRotation(Vector3.back);
        Update();
        Update();
        Assert.IsFalse(_em.Exists(weapon));
    }

    [Test]
    public void UnarmedFigureFalls_NothingDrops()
    {
        UseRagdolls();
        Update();
        SetLiving(3);
        Advance(1f);

        using var query = _em.CreateEntityQuery(typeof(FallingWeapon));
        Assert.AreEqual(1, Corpses().Length);
        Assert.AreEqual(0, query.CalculateEntityCount());
    }

    // The last figure dies holding a weapon part with its gear for no action.
    private Entity KillOneArmed()
    {
        AddParts(1);
        foreach (var renderer in _em.GetBuffer<FigureRenderer>(_squad).ToNativeArray(Allocator.Temp))
        {
            if (renderer.Part != renderer.Model)
            {
                _em.AddComponentData(renderer.Part, new GearShown { Action = MemberAction.None });
                var meshes = _em.AddBuffer<GearMesh>(renderer.Part);
                meshes.AddRange(new NativeArray<GearMesh>(5, Allocator.Temp));
                meshes[(int)MemberAction.None] = new GearMesh { Bone = 1, Bounds = WeaponBounds };
            }
        }

        UseRagdolls();
        Update();
        SetLiving(3);
        Advance(1f);
        using var corpses = Corpses();
        Assert.AreEqual(1, corpses.Length);
        return corpses[0];
    }
}
