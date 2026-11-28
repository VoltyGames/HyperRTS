using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>Clips a halted figure plays once (hits, ducks, posture changes, taking and leaving cover) and the cover loops.</summary>
public class SquadFigureOneShotTests : SquadFigureFixture
{
    private const int Clip = 10;

    [TestCase(Posture.Stand, 180)]
    [TestCase(Posture.Crouch, 190)]
    [TestCase(Posture.Prone, 200)]
    public void LivingMemberHit_PlaysItsPosturesHitThenGoesBack(Posture posture, int hitRow)
    {
        Member(0, posture: posture);
        Update();
        var idle = Lower(0);

        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Health -= 5f;
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(hitRow, false)));
        Assert.IsTrue(Plays(Upper(0), Range(hitRow, false)), "the whole body reacts");

        Advance(Clip / 10f);
        Assert.AreEqual(idle.Value.xy, Lower(0).Value.xy);
    }

    [TestCase(Posture.Stand, Posture.Crouch, 220)]
    [TestCase(Posture.Crouch, Posture.Stand, 230)]
    [TestCase(Posture.Stand, Posture.Prone, 240)]
    [TestCase(Posture.Prone, Posture.Crouch, 250)]
    public void PostureChange_PlaysItsClipBeforeTheNewPosture(Posture from, Posture to, int changeRow)
    {
        Member(0, posture: from);
        Update();

        Member(0, posture: to);
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(changeRow, false)));

        Advance(Clip / 10f);
        Assert.IsFalse(Plays(Lower(0), Range(changeRow, false)));
    }

    [Test]
    public void PostureChangeWhileMoving_SkipsTheClip()
    {
        Update();
        MoveFor(1f, 0.5f);

        Member(0, posture: Posture.Crouch);
        Move(1f);

        Assert.IsTrue(Plays(Lower(0), Range(110, true)));
    }

    [Test]
    public void CrouchedMemberInCover_EntersIdlesDucksPeeksAndExits()
    {
        Member(0, posture: Posture.Crouch);
        Update();

        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Cover = CoverKind.Heavy;
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(260, false)), "takes cover");

        Advance(Clip / 10f);
        Assert.IsTrue(Plays(Lower(0), Range(270, true)), "idles in cover");

        _em.SetComponentData(_squad, new Suppression { Value = 0.3f });
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(210, false)), "ducks as fire lands");

        Advance(Clip / 10f);
        Assert.IsTrue(Plays(Lower(0), Range(280, true)), "peeks while under fire");

        _em.GetBuffer<SquadMember>(_squad).ElementAt(0).Cover = CoverKind.None;
        Update();
        Assert.IsTrue(Plays(Lower(0), Range(290, false)), "leaves cover");
    }
}
