using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// The whole-body clip a halted figure plays once over its pose (a hit, a duck, a posture change, taking or leaving
/// cover), and what it last saw of its member and squad to start one.
/// </summary>
public struct FigureOneShot
{
    /// <summary>Rise in the squad's suppression that makes a crouched member duck.</summary>
    private const float DuckRise = 0.005f;

    /// <summary>Seconds after a duck before the figure ducks again, so one under steady fire keeps fighting.</summary>
    private const float DuckRest = 6f;

    public ClipRange Clip;

    /// <summary>Clock time the clip ends.</summary>
    public float Until;

    public float Health;
    public CoverKind Cover;
    public float Suppression;

    /// <summary>Clock time from which it may duck again.</summary>
    public float DucksFrom;

    public readonly bool Plays(float now) => now < Until;

    /// <summary>
    /// Records what <paramref name="member"/> and its squad's <paramref name="suppression"/> are now and, when the
    /// figure may <paramref name="react"/>, starts the clip for what changed since; it shows
    /// <paramref name="shown"/>. A clip already playing finishes first, and a figure that may not react stops it.
    /// </summary>
    public void Watch(ref FigureClips clips, in SquadMember member, Posture shown, float suppression, bool react,
        float now)
    {
        var clip = react && !Plays(now) ? Change(ref clips, member, shown, suppression, now) : default;
        Health = member.Health;
        Cover = member.Cover;
        Suppression = suppression;
        if (!react)
        {
            Until = 0f;
            return;
        }

        if (clip.FrameCount > 0)
        {
            Clip = clip;
            Until = now + clip.FrameCount / clip.Fps;
        }
    }

    // A hit comes first, then cover, then the posture, then a duck; none leaves the range empty.
    private ClipRange Change(ref FigureClips clips, in SquadMember member, Posture shown, float suppression, float now)
    {
        if (member.Health < Health)
        {
            return clips.Hit(member.Posture);
        }

        var crouched = member.Posture == Posture.Crouch;
        if (Cover == CoverKind.None && member.Cover != CoverKind.None && crouched)
        {
            return clips.CoverEnter;
        }

        if (Cover != CoverKind.None && member.Cover == CoverKind.None && shown == Posture.Crouch)
        {
            return clips.CoverExit;
        }

        if (member.Posture != shown)
        {
            return clips.PostureChange(shown, member.Posture);
        }

        if (!crouched || suppression <= Suppression + DuckRise || now < DucksFrom)
        {
            return default;
        }

        DucksFrom = now + DuckRest;
        return clips.Duck;
    }
}
