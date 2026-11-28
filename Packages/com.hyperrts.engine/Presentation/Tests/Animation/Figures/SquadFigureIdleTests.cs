using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Combat.Weapons;
using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>The idle clips a halted figure picks from its list for its posture and its squad's state.</summary>
public class SquadFigureIdleTests : SquadFigureFixture
{
    private const int Relaxed = 0;
    private const int Alt = 280;
    private const int Aim = 290;
    private const int Cower = 300;
    private const int CoverAlt = 310;
    private const float Alert = 4f;

    // The standing lists hold two relaxed clips, one alert and one pinned.
    [SetUp]
    public void GiveLists()
    {
        var set = Set();
        set.idle.stand = new IdleClips { relaxed = ["Idle", "IdleAlt"], alert = ["IdleAim"], pinned = ["Cower"] };
        set.cover.idle = ["CoverIdle", "CoverIdleAlt"];
        set.alertSeconds = Alert;
        set.idleRepick = new Vector2(5f, 6f);
        var table = Table(0);
        _made.Add(set);
        _made.Add(table);
        var clips = set.Build(table);
        _clips[-1] = clips;
        var figures = _em.GetBuffer<SquadFigure>(_squad);
        for (var i = 0; i < figures.Length; i++)
        {
            figures.ElementAt(i).Clips = clips;
            figures.ElementAt(i).Look.Seed = math.hash(new int2(SquadNumber, i));
        }
    }

    private void Seed(int index, uint seed) => _em.GetBuffer<SquadFigure>(_squad).ElementAt(index).Look.Seed = seed;

    [Test]
    public void SameSeed_PicksTheSameClipAtTheSamePointThroughEveryRepick()
    {
        Seed(0, 7u);
        Seed(1, 7u);
        Update();
        Assert.AreEqual(Lower(0).Value, Lower(1).Value);

        for (var i = 0; i < 6; i++)
        {
            Advance(6f);
            Assert.AreEqual(Lower(0).Value.xy, Lower(1).Value.xy, "the same clip after repick " + i);
            Assert.AreEqual(Lower(0).Value.w, Lower(1).Value.w, "from the same start");
        }
    }

    [Test]
    public void NeighbouringFigures_DifferInClipOrStartPoint()
    {
        Update();

        for (var i = 0; i + 1 < 4; i++)
        {
            Assert.AreNotEqual(Lower(i).Value, Lower(i + 1).Value, $"figures {i} and {i + 1}");
        }
    }

    [Test]
    public void Pick_RunsOutAfterTheRepickSecondsAndTakesTheOtherClip()
    {
        Seed(0, 3u);
        var rows = new HashSet<int>();
        for (var i = 0; i < 700; i++)
        {
            Update();
            rows.Add((int)Lower(0).Value.x);
        }

        CollectionAssert.AreEquivalent(new[] { Relaxed, Alt }, rows);
    }

    [Test]
    public void StateChange_PicksAgainFromTheNewList()
    {
        Update();
        Assert.Contains((int)Lower(0).Value.x, new[] { Relaxed, Alt });

        _em.SetComponentData(_squad, new Suppression { Value = 0.1f });
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(Aim, true)), "alert once fire lands");

        _em.SetComponentData(_squad, new Suppression { Value = 0.9f });
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(Cower, true)), "pinned");
    }

    [Test]
    public void AShot_KeepsTheSquadAlertForTheAlertSecondsOnly()
    {
        Update();
        _em.GetBuffer<WeaponPose>(_squad).ElementAt(0).CountShot();
        Update();
        Assert.IsTrue(Plays(Lower(1), Range(Aim, true)));

        Advance(Alert + 1f);
        Assert.Contains((int)Lower(1).Value.x, new[] { Relaxed, Alt });
    }

    [Test]
    public void CoverIdle_PicksFromItsList()
    {
        Member(0, posture: Posture.Crouch);
        Update();
        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Cover = CoverKind.Heavy;
        Update();
        Advance(1f);

        Assert.Contains((int)Lower(0).Value.x, new[] { 260, CoverAlt });
    }
}
