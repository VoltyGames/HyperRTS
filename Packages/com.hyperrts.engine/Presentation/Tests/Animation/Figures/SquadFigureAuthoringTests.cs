using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>Resolving each figure's clips from its set and its own table when the squad is baked, and checking its body and gear.</summary>
public class SquadFigureAuthoringTests
{
    private GameObject _root;
    private SquadFiguresAuthoring _squad;
    private FigureClipSet _set;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("Squad");
        _squad = _root.AddComponent<SquadFiguresAuthoring>();
        _set = SquadFigureFixture.Set();
        _set.name = "Test Set";
    }

    [TearDown]
    public void TearDown()
    {
        foreach (var figure in _root.GetComponentsInChildren<BoneAnimatedAuthoring>())
        {
            Object.DestroyImmediate(figure.clips);
        }

        Object.DestroyImmediate(_set);
        Object.DestroyImmediate(_root);
    }

    [Test]
    public void BuildClips_ResolvesTheSetFromEachFiguresOwnTable()
    {
        var first = AddFigure(0);
        var second = AddFigure(100);

        var near = _squad.BuildClips(0, first, _set);
        var far = _squad.BuildClips(1, second, _set);

        Assert.AreEqual(SquadFigureFixture.Range(20, true), near.Value.Stride(Posture.Stand, FigureState.Run));
        Assert.AreEqual(SquadFigureFixture.Range(120, true), far.Value.Stride(Posture.Stand, FigureState.Run));
        Assert.AreEqual(SquadFigureFixture.Range(260, false), far.Value.Fall(Posture.Prone, DeathCause.Shot, default, default));
        Assert.IsFalse(far.Value.Fire[(int)Posture.Stand].Loop, "a fire clip plays once per shot");
        near.Dispose();
        far.Dispose();

        second.GetComponentInChildren<BoneAnimatedAuthoring>().clips.clips.RemoveAt(4);
        var failure = Assert.Throws<KeyNotFoundException>(() => _squad.BuildClips(1, second, _set));
        StringAssert.Contains("Test Set", failure.Message);
        StringAssert.Contains("shotDeath Stand", failure.Message);
    }

    [Test]
    public void BuildClips_FailsOnAnUnsetEntryInsteadOfFallingBackToStanding()
    {
        var figure = AddFigure(0);

        _set.walk.crouch = "";
        var failure = Assert.Throws<InvalidOperationException>(() => _squad.BuildClips(0, figure, _set));
        StringAssert.Contains("walk Crouch", failure.Message);

        _set.walk.crouch = "CrouchWalk";
        _set.actions.Clear();
        Assert.Throws<InvalidOperationException>(() => _squad.BuildClips(0, figure, _set));

        Assert.Throws<InvalidOperationException>(() => _squad.BuildClips(0, figure, null));
    }

    [Test]
    public void BuildClips_FailsOnAnEmptyIdleListNamingTheSetAndEntry()
    {
        var figure = AddFigure(0);

        _set.idle.crouch.alert.Clear();
        var failure = Assert.Throws<InvalidOperationException>(() => _squad.BuildClips(0, figure, _set));
        StringAssert.Contains("Test Set", failure.Message);
        StringAssert.Contains("idle Crouch alert", failure.Message);

        _set.idle.crouch.alert.Add("CrouchIdle");
        _set.cover.idle.Clear();
        failure = Assert.Throws<InvalidOperationException>(() => _squad.BuildClips(0, figure, _set));
        StringAssert.Contains("cover idle", failure.Message);
    }

    [Test]
    public void Check_FailsOnABodyOrGearWithoutMeshesNamingItsFigure()
    {
        var figure = AddFigure(0);
        var body = figure.Find("Body").gameObject.AddComponent<FigureBodyAuthoring>();

        var failure = Assert.Throws<InvalidOperationException>(body.Check);
        StringAssert.Contains("Figure 0/Body", failure.Message);
        StringAssert.Contains("no meshes", failure.Message);

        var gear = figure.Find("Weapon").gameObject.AddComponent<FigureGearAuthoring>();
        gear.gear.Add(new ActionMesh { action = MemberAction.Lay });
        failure = Assert.Throws<InvalidOperationException>(gear.Check);
        StringAssert.Contains("Figure 0/Weapon", failure.Message);
        StringAssert.Contains("no mesh for action Lay", failure.Message);
    }

    // A figure with a body and a weapon sharing one table.
    private Transform AddFigure(int offset)
    {
        var table = SquadFigureFixture.Table(offset);
        var figure = new GameObject($"Figure {offset}");
        figure.transform.SetParent(_root.transform);
        foreach (var part in new[] { "Body", "Weapon" })
        {
            var child = new GameObject(part);
            child.transform.SetParent(figure.transform);
            child.AddComponent<BoneAnimatedAuthoring>().clips = table;
        }

        return figure.transform;
    }
}
