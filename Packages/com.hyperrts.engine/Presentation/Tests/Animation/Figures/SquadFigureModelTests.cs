using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Combat.Deploy;
using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;


namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>Figures that swap to an upgraded or emplaced model, the deployed weapon model with its crew places, and action gear.</summary>
public class SquadFigureModelTests : SquadFigureFixture
{
    [Test]
    public void MemberFiringItsUpgrade_ShowsTheUpgradedFigure()
    {
        var upgraded = AddUpgradedModel(1);
        Update();
        Assert.IsTrue(Drawn(1));
        Assert.IsFalse(DrawnModel(upgraded), "the upgraded figure waits hidden");

        Member(1, weapon: 1);
        Update();
        Assert.IsFalse(Drawn(1));
        Assert.IsTrue(DrawnModel(upgraded));
        Assert.IsTrue(Plays(_em.GetComponentData<LowerClip>(upgraded).Clip, Range(1000, true)), "it plays its own table");

        Member(1, weapon: 0);
        Update();
        Assert.IsTrue(Drawn(1));
        Assert.IsFalse(DrawnModel(upgraded));
    }

    [Test]
    public void EmplacedFigure_ShowsOnlyWhileTheSquadIsSetUpAndSwapsBackOnPackUp()
    {
        var bare = AddEmplacedModel(0);
        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).TakesCrewPlace = true;
        _em.AddComponentData(_squad, new Deployable { State = DeployState.Packed });
        Update();
        Assert.IsTrue(Drawn(0));
        Assert.IsFalse(DrawnModel(bare), "packed, the carried figure shows");

        _em.SetComponentData(_squad, new Deployable { State = DeployState.Deploying });
        Advance(1f);
        Assert.IsFalse(Drawn(0));
        Assert.IsTrue(DrawnModel(bare));

        _em.SetComponentData(_squad, new Deployable { State = DeployState.Packing });
        Advance(1f);
        Assert.IsTrue(Drawn(0));
        Assert.IsFalse(DrawnModel(bare));
    }

    [Test]
    public void DeployedWeapon_ShowsItsModelOnlyWhileSetUp()
    {
        var gun = AddDeployedModel();
        _em.AddComponentData(_squad, new Deployable { State = DeployState.Packed });
        Update();
        Assert.IsFalse(DrawnModel(gun), "packed, the gun is stowed");

        _em.SetComponentData(_squad, new Deployable { State = DeployState.Deploying });
        Advance(1f);
        Assert.IsTrue(DrawnModel(gun));

        _em.SetComponentData(_squad, new Deployable { State = DeployState.Packing });
        Advance(1f);
        Assert.IsFalse(DrawnModel(gun));
    }

    [Test]
    public void WorkingFigure_ShowsItsToolAndSlingsItsWeapon_OnlyWhileTheActionPlays()
    {
        const int held = 1, slung = 2, shovel = 3;
        var weapon = _figures[0];
        Gear(weapon, (MemberAction.None, held), (MemberAction.Dig, slung));
        var tool = ModelPart();
        _em.SetComponentData(tool, new Parent { Value = weapon });
        Drive(tool, _squad, weapon, 0);
        Gear(tool, (MemberAction.Dig, shovel));
        Update();
        Assert.IsFalse(DrawnModel(tool), "no tool without an action");
        Assert.AreEqual(held, Mesh(weapon));

        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Action = MemberAction.Dig;
        Update();
        Assert.IsTrue(DrawnModel(tool));
        Assert.AreEqual(shovel, Mesh(tool));
        Assert.AreEqual(slung, Mesh(weapon), "the weapon rides on its sling");
        Assert.IsTrue(Drawn(0));

        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Action = MemberAction.None;
        Update();
        Assert.IsFalse(DrawnModel(tool));
        Assert.AreEqual(held, Mesh(weapon), "the weapon is back in hand");
        Assert.IsTrue(Drawn(0));
    }

    private int Mesh(Entity part) => _em.GetComponentData<MaterialMeshInfo>(part).Mesh;

    // The meshes a part draws by action, the rest drawing nothing, set to no action as its baking does.
    private void Gear(Entity part, params (MemberAction Action, int Mesh)[] meshes)
    {
        var gear = new GearMesh[Enum.GetValues<MemberAction>().Length];
        Array.Fill(gear, new GearMesh { Hidden = true });
        foreach (var (action, mesh) in meshes)
        {
            gear[(int)action] = new GearMesh { Mesh = mesh };
        }

        _em.AddBuffer<GearMesh>(part).AddRange(new NativeArray<GearMesh>(gear, Allocator.Temp));
        _em.AddComponentData(part, new GearShown { Action = MemberAction.None });
        var drawn = _em.GetComponentData<MaterialMeshInfo>(part);
        var hidden = _em.GetComponentData<HiddenBy>(part);
        gear[(int)MemberAction.None].Draw(ref drawn, ref hidden);
        _em.SetComponentData(part, drawn);
        _em.SetComponentData(part, hidden);
        _em.SetComponentEnabled<MaterialMeshInfo>(part, hidden.Reasons == 0);
    }
}
