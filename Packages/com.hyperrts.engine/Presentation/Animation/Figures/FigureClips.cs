using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>Where a blast came from relative to a figure's facing.</summary>
public enum BlastSide : byte
{
    Front,
    Back,
    Left,
    Right,
}

/// <summary>
/// The clip ranges a <see cref="FigureClipSet"/> resolves to in one bone clip table, and the table's ragdoll, shared
/// by every figure that plays that set on that table. Its methods aren't <c>readonly</c>: a copy of a blob array points nowhere.
/// </summary>
public struct FigureClips
{
    /// <summary>Entries per posture in <see cref="Legs"/>: walk and run.</summary>
    public const int Motions = 2;

    /// <summary>The <see cref="IdleState"/>s, which each posture has a list for.</summary>
    public const int IdleStates = 3;

    /// <summary>Idle lists in <see cref="Idles"/> before the cover list: each posture's <see cref="IdleState"/>s.</summary>
    public const int PostureLists = 3 * IdleStates;

    /// <summary>The index in <see cref="Idles"/> of the cover idle list, which follows the posture lists.</summary>
    public const int CoverList = PostureLists;

    /// <summary>Entries per posture in <see cref="Falls"/>: the shot fall, then one per <see cref="BlastSide"/>.</summary>
    public const int FallKinds = 5;

    /// <summary>By posture then walk, run.</summary>
    public BlobArray<ClipRange> Legs;

    /// <summary>The clips a halted figure picks from: by posture then <see cref="IdleState"/>, then the cover list last.</summary>
    public BlobArray<BlobArray<ClipRange>> Idles;

    /// <summary>Least and most seconds a halted figure keeps an idle pick.</summary>
    public float2 Repick;

    /// <summary>Seconds a squad stays alert after it fires or takes fire.</summary>
    public float AlertTime;

    /// <summary>Rise in suppression that makes a crouched member duck.</summary>
    public float DuckRise;

    /// <summary>Seconds after a duck before the member ducks again.</summary>
    public float DuckRest;

    /// <summary>By posture; each plays once per shot.</summary>
    public BlobArray<ClipRange> Fire;

    /// <summary>By <see cref="MemberAction"/>; the entry of None has no frames.</summary>
    public BlobArray<ClipRange> Actions;

    /// <summary>By posture then the shot fall and the four blast falls.</summary>
    public BlobArray<ClipRange> Falls;

    /// <summary>By posture; each plays once when a living member takes a hit.</summary>
    public BlobArray<ClipRange> Hits;

    public ClipRange Duck;
    public ClipRange StandToCrouch;
    public ClipRange CrouchToStand;
    public ClipRange ToProne;
    public ClipRange FromProne;
    public ClipRange CoverPeek;

    /// <summary>The table's bones and ragdoll, which a dying figure becomes after its handover.</summary>
    public Ragdoll Ragdoll;

    /// <summary>The index in <see cref="Idles"/> of the list a halted figure of <paramref name="posture"/> picks from in <paramref name="state"/>.</summary>
    public static int IdleList(Posture posture, IdleState state) => (int)posture * IdleStates + (int)state;

    /// <summary>What the legs play moving in <paramref name="posture"/>: walk, or run from <see cref="FigureState.Run"/>.</summary>
    public ClipRange Stride(Posture posture, FigureState moving) =>
        Legs[(int)posture * Motions + (moving == FigureState.Run ? 1 : 0)];

    /// <summary>What the upper body plays: the fire clip of the posture while firing, else what the legs play.</summary>
    public ClipRange Upper(Posture posture, in ClipRange legs, bool firing) => firing ? Fire[(int)posture] : legs;

    /// <summary>Seconds a figure of <paramref name="posture"/> keeps firing after a shot: its fire clip's length.</summary>
    public float FireHold(Posture posture)
    {
        var clip = Fire[(int)posture];
        return clip.FrameCount / clip.Fps;
    }

    public ClipRange Hit(Posture posture) => Hits[(int)posture];

    /// <summary>The clip played once going from <paramref name="from"/> to another posture, <paramref name="to"/>.</summary>
    public ClipRange PostureChange(Posture from, Posture to)
    {
        if (to == Posture.Prone)
        {
            return ToProne;
        }

        if (from == Posture.Prone)
        {
            return FromProne;
        }

        return to == Posture.Crouch ? StandToCrouch : CrouchToStand;
    }

    /// <summary>The whole-body clip for what a member does where it stands.</summary>
    public ClipRange Action(MemberAction action) => Actions[(int)action];

    /// <summary>
    /// The fall of a member of <paramref name="posture"/> dropped by <paramref name="cause"/>; for a blast, by its
    /// world <paramref name="direction"/> to a figure at <paramref name="figureToWorld"/>.
    /// </summary>
    public ClipRange Fall(Posture posture, DeathCause cause, float3 direction, in float4x4 figureToWorld)
    {
        var kind = 0;
        if (cause == DeathCause.Blast)
        {
            kind = 1 + (int)Side(math.rotate(math.inverse(figureToWorld), direction));
        }

        return Falls[(int)posture * FallKinds + kind];
    }

    private static BlastSide Side(float3 local)
    {
        if (math.abs(local.z) >= math.abs(local.x))
        {
            return local.z >= 0f ? BlastSide.Front : BlastSide.Back;
        }

        return local.x >= 0f ? BlastSide.Right : BlastSide.Left;
    }
}
