using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Common.Infantry;
using NUnit.Framework;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>The clip tables, sets and ranges a fixture's figures play, and the assets it makes and frees.</summary>
public abstract class SquadFigureClipFixture
{
    /// <summary>Seconds every test clip plays for, which sets how long a figure keeps firing.</summary>
    public const float ClipSeconds = 1f;

    private const float ClipFps = 10f;

    protected readonly Dictionary<int, BlobAssetReference<FigureClips>> _clips = [];
    protected readonly List<Object> _made = [];

    [TearDown]
    public void DisposeClips()
    {
        foreach (var clips in _clips.Values)
        {
            clips.Dispose();
        }

        _clips.Clear();
        foreach (var made in _made)
        {
            Object.DestroyImmediate(made);
        }

        _made.Clear();
    }

    // The ranges the pipeline gives a figure whose table starts at the row offset; figures at one offset share them.
    protected BlobAssetReference<FigureClips> Clips(int offset)
    {
        if (!_clips.TryGetValue(offset, out var clips))
        {
            var table = Table(offset);
            var set = Set();
            _made.Add(table);
            _made.Add(set);
            clips = set.Build(table);
            _clips[offset] = clips;
        }

        return clips;
    }

    // Every clip the set names in this order, ten rows apart from the offset; the falls play once and the rest loop.
    public static BoneClipTable Table(int offset)
    {
        var table = ScriptableObject.CreateInstance<BoneClipTable>();
        var names = new[]
        {
            "Idle", "Walk", "Run", "Fire", "Die", "DieBlast_Front", "DieBlast_Back", "DieBlast_Left", "DieBlast_Right",
            "Dig", "CrouchIdle", "CrouchWalk", "CrouchFire", "ProneIdle", "ProneCrawl", "ProneFire", "ProneDie", "CrouchDie",
            "HitBack", "KneelHit", "ProneHit", "Duck", "KneelFromStand", "KneelToStand", "CrouchToProne", "ProneToCrouch",
            "CoverIdle", "CoverPeek", "IdleAlt", "IdleAim", "Cower", "CoverIdleAlt",
        };
        for (var i = 0; i < names.Length; i++)
        {
            table.clips.Add(new NamedClip
            {
                name = names[i], startRow = offset + i * 10, frameCount = 10, fps = 10f, loop = !names[i].Contains("Die"),
            });
        }

        return table;
    }

    // Crouched and prone figures run with their walking and crawling clips, and a crouched fall is its own clip.
    public static FigureClipSet Set()
    {
        var set = ScriptableObject.CreateInstance<FigureClipSet>();
        set.idle = new PostureIdles { stand = Idles("Idle"), crouch = Idles("CrouchIdle"), prone = Idles("ProneIdle") };
        set.walk = Postures("Walk", "CrouchWalk", "ProneCrawl");
        set.run = Postures("Run", "CrouchWalk", "ProneCrawl");
        set.fire = Postures("Fire", "CrouchFire", "ProneFire");
        foreach (var action in new[] { MemberAction.Dig, MemberAction.Stack, MemberAction.Carry, MemberAction.Lay })
        {
            set.actions.Add(new ActionClip { action = action, clip = "Dig" });
        }
        set.shotDeath = Postures("Die", "CrouchDie", "ProneDie");
        set.blastFrontDeath = Postures("DieBlast_Front", "CrouchDie", "ProneDie");
        set.blastBackDeath = Postures("DieBlast_Back", "CrouchDie", "ProneDie");
        set.blastLeftDeath = Postures("DieBlast_Left", "CrouchDie", "ProneDie");
        set.blastRightDeath = Postures("DieBlast_Right", "CrouchDie", "ProneDie");
        set.hit = Postures("HitBack", "KneelHit", "ProneHit");
        set.duck = "Duck";
        set.postureChanges = new PostureChangeClips
        {
            standToCrouch = "KneelFromStand", crouchToStand = "KneelToStand", toProne = "CrouchToProne", fromProne = "ProneToCrouch",
        };
        set.cover = new CoverClips { idle = ["CoverIdle"], peek = "CoverPeek" };
        return set;
    }

    // The same single clip in every state.
    private static IdleClips Idles(string clip) => new() { relaxed = [clip], alert = [clip], pinned = [clip] };

    private static PostureClips Postures(string stand, string crouch, string prone) =>
        new() { stand = stand, crouch = crouch, prone = prone };

    public static ClipRange Range(int startRow, bool loop) =>
        new() { StartRow = startRow, FrameCount = (int)(ClipSeconds * ClipFps), Fps = ClipFps, Loop = loop };
}
