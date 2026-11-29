using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>One figure of a <see cref="SquadFigures"/> squad, showing the member at the same index.</summary>
[InternalBufferCapacity(4)]
public struct SquadFigure : IBufferElementData
{
    /// <summary>Per second rate at which a figure closes on its member's offset.</summary>
    private const float FollowRate = 12f;

    /// <summary>Per second rate at which a figure turns to its cover heading, its aim or back.</summary>
    private const float TurnRate = 8f;

    /// <summary>Share the stride rate must change by before it is rewritten, so a steady walk writes nothing.</summary>
    private const float RateStep = 0.03f;

    /// <summary>The model shown now: the one for the weapon its member fires.</summary>
    public Entity Model;

    /// <summary>The clip ranges of the shown model, shared by every figure that plays the same set on the same table.</summary>
    public BlobAssetReference<FigureClips> Clips;

    /// <summary>The model shown for <see cref="FigureVariant.Reason"/> while it is not shown, and the base one while it is; null for none.</summary>
    public FigureVariant Other;

    /// <summary>True while <see cref="Figure"/> is the model <see cref="FigureVariant.Reason"/> asks for.</summary>
    public bool ShowsOther;

    /// <summary>0 to 1: how far into each looping clip this figure starts, so loops don't play in step.</summary>
    public float Phase;

    public FigureState State;

    public Posture Posture;

    /// <summary>True while the upper body plays its fire clip.</summary>
    public bool Firing;

    /// <summary>The action both halves of the body play the clip of, and its gear shows for; None for none.</summary>
    public MemberAction Action;

    public FigureOneShot OneShot;

    public FigureIdle Idle;

    /// <summary>The clip the legs play now, and when it started on the clock, which the upper body follows when it plays the same.</summary>
    public ClipRange Lower;

    public float LowerStart;

    /// <summary>Times the legs' clip speed it plays at, so strides match the ground the figure covers; the upper body follows it while it plays the same clip.</summary>
    public float LowerRate;

    /// <summary>Clock time <see cref="State"/> last changed.</summary>
    public float StateSince;

    /// <summary>The clip the upper body plays now.</summary>
    public ClipRange Upper;

    /// <summary>The last clip change, which its parts take on their own entities.</summary>
    public FigureClipEdit Edit;

    /// <summary>What it has measured of its own movement and weapon fire.</summary>
    public FigureMotion Motion;

    /// <summary>Clock time a fallen figure hides at, once the corpse system lets it go; infinite until then.</summary>
    public float HideAt;

    /// <summary>True once a dying figure's handover time has passed, whether it became a ragdoll or keeps its fall clip.</summary>
    public bool HandedOver;

    /// <summary>Where the figure stands in metres from the squad on world axes, eased toward its member's offset.</summary>
    public float2 Offset;

    /// <summary>Baked height of the shown model above its parent.</summary>
    public float Height;

    /// <summary>Whether the shown model fires, so <see cref="MuzzleBone"/> is set.</summary>
    public bool HasMuzzle;

    /// <summary>The bone of the shown model's clip table at its weapon's muzzle, its +Z along the barrel.</summary>
    public int MuzzleBone;

    public FigureLook Look;

    /// <summary>Baked rotation in its parent's frame, the squad's facing.</summary>
    public quaternion Baked;

    /// <summary>The way the figure faces in the world, eased, so a squad that turns at once doesn't turn its figures at once.</summary>
    public quaternion Facing;

    /// <summary>True while the figure stands or moves on show: placed and neither fallen nor hidden.</summary>
    public readonly bool IsShown => State is FigureState.Idle or FigureState.Walk or FigureState.Run;

    public readonly bool HasOtherModel => Other.Model.Root != Entity.Null;

    /// <summary>Whether the model <paramref name="member"/> calls for now, given whether the squad is <paramref name="emplaced"/>, is not the one shown.</summary>
    public readonly bool NeedsOtherModel(in SquadMember member, bool emplaced)
    {
        if (!HasOtherModel)
        {
            return false;
        }

        var wantsOther = Other.Reason == VariantReason.Emplaced ? member.Crews(emplaced) : member.Weapon != member.BaseWeapon;
        return ShowsOther != wantsOther;
    }

    /// <summary>Shows the other model; it is placed and posed afresh, as a figure not yet shown.</summary>
    public void SwapModel()
    {
        var shown = new FigureModel
        {
            Root = Model, Clips = Clips, Height = Height, HasMuzzle = HasMuzzle, MuzzleBone = MuzzleBone,
        };
        Model = Other.Model.Root;
        Clips = Other.Model.Clips;
        Height = Other.Model.Height;
        HasMuzzle = Other.Model.HasMuzzle;
        MuzzleBone = Other.Model.MuzzleBone;
        Other.Model = shown;
        ShowsOther = !ShowsOther;
        State = FigureState.Unset;
        OneShot.Until = 0f;
        Idle = default;
        Lower = default;
        Upper = default;
        LowerRate = 1f;
    }

    /// <summary>
    /// Moves the legs' clip to the rate for the speed now, keeping its phase, and returns true when it changed
    /// by more than <see cref="RateStep"/>.
    /// </summary>
    public bool Retune(float now)
    {
        var wanted = Motion.RateFor(Lower);
        if (Lower.FrameCount == 0 || math.abs(wanted / LowerRate - 1f) <= RateStep)
        {
            return false;
        }

        LowerStart = now - (now - LowerStart) * LowerRate / wanted;
        LowerRate = wanted;
        return true;
    }

    /// <summary>Eases <see cref="Offset"/> toward <paramref name="target"/>, or jumps there on the first update.</summary>
    public void Follow(float2 target, float deltaTime)
    {
        Offset = Motion.Primed ? math.lerp(Offset, target, 1f - math.exp(-FollowRate * deltaTime)) : target;
    }

    /// <summary>
    /// Eases <see cref="Facing"/> toward its weapon's <paramref name="aim"/> (radians off the squad's heading) while it
    /// fires, else the way <paramref name="member"/> faces in cover, else the baked turn from its parent's world
    /// rotation <paramref name="parentRotation"/>; jumps there on the first update.
    /// </summary>
    public void Turn(quaternion parentRotation, in SquadMember member, float aim, float deltaTime)
    {
        var target = math.mul(parentRotation, Baked);
        if (Firing)
        {
            target = math.mul(math.mul(parentRotation, quaternion.RotateY(aim)), Baked);
        }
        else if (member.Cover != CoverKind.None)
        {
            var facing = member.CoverFacing;
            target = math.mul(quaternion.LookRotationSafe(new float3(facing.x, 0f, facing.y), math.up()), Baked);
        }

        Facing = Motion.Primed ? math.slerp(Facing, target, 1f - math.exp(-TurnRate * deltaTime)) : target;
    }

    /// <summary>Whether this figure's weapon fired this frame or its squad has <paramref name="suppression"/>, which keeps the squad alert.</summary>
    public readonly bool Fights(float suppression) => Motion.Shot || suppression > 0f;

    /// <summary>
    /// The state this figure moves to: a dead member's figure dies and stays down until the corpse system hides it, a
    /// living one's shows <paramref name="living"/>.
    /// </summary>
    public readonly FigureState Next(bool alive, FigureState living)
    {
        if (alive)
        {
            return living;
        }

        // A figure already gone when first placed, as on a damaged spawn, skips its fall.
        if (State is FigureState.Unset or FigureState.Hidden)
        {
            return FigureState.Hidden;
        }

        return FigureState.Die;
    }

    /// <summary>Whether this dying figure reaches its handover from the fall clip at <paramref name="now"/>.</summary>
    public readonly bool ReachesHandover(float now)
    {
        if (State != FigureState.Die || HandedOver)
        {
            return false;
        }

        return now >= StateSince + Clips.Value.Ragdoll.Tuning.handoverTime;
    }

    /// <summary>When <paramref name="clip"/> started for this figure if it began at <paramref name="now"/> at <paramref name="phase"/> of a loop, played at <paramref name="rate"/>.</summary>
    public readonly float StartTime(in ClipRange clip, float now, float rate, float phase)
    {
        var length = clip.FrameCount / (clip.Fps * rate);
        return clip.Loop ? now - phase * length : now;
    }
}
