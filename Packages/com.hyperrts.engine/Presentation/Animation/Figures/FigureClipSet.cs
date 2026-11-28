using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>Names of one bone clip for each posture.</summary>
[Serializable]
public struct PostureClips
{
    public string stand;
    public string crouch;
    public string prone;

    public readonly string For(Posture posture) => posture switch
    {
        Posture.Crouch => crouch,
        Posture.Prone => prone,
        _ => stand,
    };
}

/// <summary>The whole-body clips played once as a halted figure moves between postures.</summary>
[Serializable]
public struct PostureChangeClips
{
    public string standToCrouch;
    public string crouchToStand;

    [Tooltip("Played going prone from standing or crouching.")]
    public string toProne;

    [Tooltip("Played getting up from prone, standing or crouching.")]
    public string fromProne;
}

/// <summary>The whole-body clips of a crouched member holding cover.</summary>
[Serializable]
public struct CoverClips
{
    [Tooltip("Played once on taking cover.")]
    public string enter;

    [Tooltip("Loop in cover while its squad is under no fire; a figure picks one and picks again after a while.")]
    public List<string> idle;

    [Tooltip("Loops in cover while its squad is under fire, looking for the shooter.")]
    public string peek;

    [Tooltip("Played once on leaving cover.")]
    public string exit;
}

/// <summary>The whole-body clip a member plays while it does an action.</summary>
[Serializable]
public struct ActionClip
{
    public MemberAction action;

    [Tooltip("Name of the bone clip.")]
    public string clip;
}

/// <summary>
/// Which bone clip a squad figure plays for each posture, motion, action, cover, reaction and death. Every entry is required, so a
/// missing one fails the bake naming this set and the entry.
/// </summary>
[CreateAssetMenu(menuName = HyperRTSMenu.Animation + "Figure Clip Set", fileName = "FigureClipSet")]
[HelpURL(HyperRTSDocs.Presentation)]
public class FigureClipSet : ScriptableObject
{
    [Header("Legs")]
    [Tooltip("Clips the legs play standing still, by posture and how alert the squad is. A halted figure picks one from its list and picks again after the re-pick seconds or when the list changes.")]
    public PostureIdles idle;

    [Tooltip("Least and most seconds a halted figure keeps an idle clip before it picks again.")]
    public Vector2 idleRepick = new(8f, 16f);

    [Tooltip("Seconds a squad stays alert after it fires or takes fire.")]
    [Min(0f)]
    public float alertSeconds = 6f;

    [Tooltip("Clips the legs play moving slower than the squad's run speed, by posture.")]
    public PostureClips walk;

    [Tooltip("Clips the legs play at or above the run speed, by posture.")]
    public PostureClips run;

    [Header("Upper body")]
    [Tooltip("Clips the upper body plays over the legs after a shot, by posture. Each plays once per shot and sets how long the figure keeps firing.")]
    public PostureClips fire;

    [Header("Whole body")]
    [Tooltip("The clip for each member action except None.")]
    public List<ActionClip> actions = [];

    [Header("Played once")]
    [Tooltip("Clips played once when a living member takes a hit, by posture.")]
    public PostureClips hit;

    [Tooltip("Clip played once by a crouched member when fire on its squad grows.")]
    public string duck;

    public PostureChangeClips postureChanges;

    [Header("Cover")]
    public CoverClips cover;

    [Header("Deaths")]
    [Tooltip("Clips played once when a shot drops the figure, by posture.")]
    public PostureClips shotDeath;

    [Tooltip("Clips played once when a blast ahead of the figure drops it, by posture.")]
    public PostureClips blastFrontDeath;

    [Tooltip("Clips played once when a blast behind the figure drops it, by posture.")]
    public PostureClips blastBackDeath;

    [Tooltip("Clips played once when a blast on the figure's left drops it, by posture.")]
    public PostureClips blastLeftDeath;

    [Tooltip("Clips played once when a blast on the figure's right drops it, by posture.")]
    public PostureClips blastRightDeath;

    /// <summary>The death clips of one blast side.</summary>
    public PostureClips BlastDeath(BlastSide side) => side switch
    {
        BlastSide.Front => blastFrontDeath,
        BlastSide.Back => blastBackDeath,
        BlastSide.Left => blastLeftDeath,
        _ => blastRightDeath,
    };

    private static readonly Posture[] Postures = [Posture.Stand, Posture.Crouch, Posture.Prone];

    /// <summary>
    /// The ranges of this set's clips in <paramref name="table"/>, owned by the caller. Fails naming this set and the
    /// entry when one is unset or the table lacks its clip.
    /// </summary>
    public BlobAssetReference<FigureClips> Build(BoneClipTable table)
    {
        var builder = new BlobBuilder(Allocator.Temp);
        try
        {
            ref var root = ref builder.ConstructRoot<FigureClips>();
            root.Repick = CheckedRepick();
            root.AlertTime = alertSeconds;
            var legRanges = builder.Allocate(ref root.Legs, Postures.Length * FigureClips.Motions);
            var fireRanges = builder.Allocate(ref root.Fire, Postures.Length);
            var fallRanges = builder.Allocate(ref root.Falls, Postures.Length * FigureClips.FallKinds);
            var hitRanges = builder.Allocate(ref root.Hits, Postures.Length);
            foreach (var posture in Postures)
            {
                var at = (int)posture;
                legRanges[at * FigureClips.Motions] = Find(table, "walk", posture, walk);
                legRanges[at * FigureClips.Motions + 1] = Find(table, "run", posture, run);
                fireRanges[at] = Find(table, "fire", posture, fire);
                fireRanges[at].Loop = false;
                hitRanges[at] = Once(Find(table, "hit", posture, hit));
                fallRanges[at * FigureClips.FallKinds] = Find(table, "shotDeath", posture, shotDeath);
                foreach (BlastSide side in Enum.GetValues<BlastSide>())
                {
                    fallRanges[at * FigureClips.FallKinds + 1 + (int)side] = Find(table, $"blast{side}Death", posture, BlastDeath(side));
                }
            }

            FillIdles(table, builder, ref root);
            FillActions(table, builder.Allocate(ref root.Actions, Enum.GetValues<MemberAction>().Length));
            FillOnce(table, ref root);
            Ragdoll.Build(builder, ref root.Ragdoll, table);
            return builder.CreateBlobAssetReference<FigureClips>(Allocator.Persistent);
        }
        finally
        {
            builder.Dispose();
        }
    }

    private void FillIdles(BoneClipTable table, BlobBuilder builder, ref FigureClips root)
    {
        var lists = builder.Allocate(ref root.Idles, FigureClips.PostureLists + 1);
        foreach (var posture in Postures)
        {
            foreach (IdleState state in Enum.GetValues<IdleState>())
            {
                var list = FigureClips.IdleList(posture, state);
                FillList(table, builder, ref lists[list], $"idle {posture} {state.ToString().ToLowerInvariant()}",
                    idle.For(posture).For(state));
            }
        }

        FillList(table, builder, ref lists[FigureClips.CoverList], "cover idle", cover.idle);
    }

    private void FillList(BoneClipTable table, BlobBuilder builder, ref BlobArray<ClipRange> list, string entry,
        List<string> names)
    {
        if (names == null || names.Count == 0)
        {
            throw new InvalidOperationException($"Figure clip set '{name}' names no clip for {entry}.");
        }

        var ranges = builder.Allocate(ref list, names.Count);
        for (var i = 0; i < names.Count; i++)
        {
            ranges[i] = Find(table, entry, names[i]);
        }
    }

    private float2 CheckedRepick() => idleRepick.x > 0f && idleRepick.y >= idleRepick.x
        ? new float2(idleRepick.x, idleRepick.y)
        : throw new InvalidOperationException($"Figure clip set '{name}' idleRepick must be above 0 and rise from least to most.");

    private void FillActions(BoneClipTable table, BlobBuilderArray<ClipRange> actionClips)
    {
        foreach (MemberAction action in Enum.GetValues<MemberAction>())
        {
            if (action == MemberAction.None)
            {
                continue;
            }

            var entry = actions.FindIndex(candidate => candidate.action == action);
            if (entry < 0)
            {
                throw new InvalidOperationException($"Figure clip set '{name}' has no action {action}.");
            }

            actionClips[(int)action] = Find(table, $"action {action}", actions[entry].clip);
        }
    }

    private void FillOnce(BoneClipTable table, ref FigureClips root)
    {
        root.Duck = Once(Find(table, "duck", duck));
        root.StandToCrouch = Once(Find(table, "postureChanges standToCrouch", postureChanges.standToCrouch));
        root.CrouchToStand = Once(Find(table, "postureChanges crouchToStand", postureChanges.crouchToStand));
        root.ToProne = Once(Find(table, "postureChanges toProne", postureChanges.toProne));
        root.FromProne = Once(Find(table, "postureChanges fromProne", postureChanges.fromProne));
        root.CoverEnter = Once(Find(table, "cover enter", cover.enter));
        root.CoverPeek = Find(table, "cover peek", cover.peek);
        root.CoverExit = Once(Find(table, "cover exit", cover.exit));
    }

    // A clip played once holds its last row rather than looping, whatever the table says.
    private static ClipRange Once(ClipRange range)
    {
        range.Loop = false;
        return range;
    }

    private ClipRange Find(BoneClipTable table, string entry, Posture posture, PostureClips clips) =>
        Find(table, $"{entry} {posture}", clips.For(posture));

    private ClipRange Find(BoneClipTable table, string entry, string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
        {
            throw new InvalidOperationException($"Figure clip set '{name}' names no clip for {entry}.");
        }

        return table.TryRange(clipName, out var range)
            ? range
            : throw new KeyNotFoundException($"Figure clip set '{name}' {entry}: bone clip table '{table.name}' has no clip '{clipName}'.");
    }
}
