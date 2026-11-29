using System.Collections.Generic;
using System.Linq;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Cues;
using NUnit.Framework;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>Where a squad's fire cue plays: at the muzzle of each living figure firing the cue's weapon.</summary>
public class SquadFigureMuzzleTests : SquadFigureRagdollFixture
{
    private FigureMuzzles _muzzles;

    [SetUp]
    public void GiveMuzzles()
    {
        UseRagdolls();
        var figures = _em.GetBuffer<SquadFigure>(_squad);
        for (var i = 0; i < figures.Length; i++)
        {
            figures.ElementAt(i).HasMuzzle = true;
            figures.ElementAt(i).MuzzleBone = 1;
        }

        _muzzles = new FigureMuzzles(_em);
        Update();
        Update();
    }

    [Test]
    public void SquadFires_EachLivingFigureOfThePoseHasItsOwnMuzzle()
    {
        var all = Find(Fire(0), out var figures);
        Assert.IsTrue(figures);
        Assert.AreEqual(4, all.Count);
        Assert.AreEqual(4, all.Select(muzzle => muzzle.Position).Distinct().Count());
        foreach (var muzzle in all)
        {
            Assert.AreEqual(1f, math.length(muzzle.Direction), 1e-4f);
        }

        SetLiving(2);
        Update();
        Assert.AreEqual(2, Find(Fire(0), out _).Count, "the fallen don't fire");
    }

    [Test]
    public void OtherPoseOrOtherSource_PlaysNoFigureMuzzle()
    {
        Assert.IsEmpty(Find(Fire(1), out var figures));
        Assert.IsTrue(figures, "a squad's cue never falls back to the squad's place");

        var unknown = Fire(0);
        unknown.SourceNumber = SquadNumber + 5;
        Assert.IsFalse(_muzzles.Find(unknown, (float)_time, []), "a source that isn't a squad of figures plays where it is");
    }

    private static CueEvent Fire(byte pose) => new()
    {
        TypeId = SquadType, SourceNumber = SquadNumber, Slot = CueSlot.Fire, Variant = pose,
    };

    private List<FigureMuzzles.Muzzle> Find(CueEvent cue, out bool figures)
    {
        var found = new List<FigureMuzzles.Muzzle>();
        _muzzles.Begin();
        figures = _muzzles.Find(cue, (float)_time, found);
        return found;
    }
}
