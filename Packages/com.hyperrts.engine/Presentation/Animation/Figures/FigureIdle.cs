using HyperRTS.Presentation.Animation.Clips;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>How a halted squad stands, which picks the list its figures choose an idle clip from.</summary>
public enum IdleState : byte
{
    /// <summary>No fight lately.</summary>
    Relaxed,

    /// <summary>The squad fired or took fire within its set's alert seconds.</summary>
    Alert,

    /// <summary>Suppression at or over the pinned level.</summary>
    Pinned,
}

/// <summary>
/// The idle clip a halted figure picked from its list, and when it picks again. The pick and its start point come
/// from the figure's seed and a counter, so every client and a replay show the same figure and nothing is replicated.
/// </summary>
public struct FigureIdle
{
    public bool Started;

    /// <summary>The figure's seed the pick came from; a new seed picks again.</summary>
    public uint Seed;

    /// <summary>Picks made so far, which keeps each one different.</summary>
    public int Picks;

    /// <summary>The list picked from, an index into <see cref="FigureClips.Idles"/>; another list picks again.</summary>
    public int List;

    public int Pick;

    /// <summary>0 to 1: how far into the clip it starts.</summary>
    public float Phase;

    /// <summary>Clock time the pick runs out.</summary>
    public float Until;

    /// <summary>
    /// The clip picked from list <paramref name="list"/>, picking afresh when the list or <paramref name="seed"/>
    /// changed or the pick ran out at <paramref name="now"/>.
    /// </summary>
    public ClipRange Choose(ref FigureClips clips, int list, uint seed, float now)
    {
        if (!Started || list != List || seed != Seed || now >= Until)
        {
            Roll(ref clips, list, seed, now);
        }

        return clips.Idles[list][Pick];
    }

    private void Roll(ref FigureClips clips, int list, uint seed, float now)
    {
        var random = Random.CreateFromIndex(math.hash(new uint2(seed, (uint)Picks)));
        Started = true;
        Seed = seed;
        List = list;
        Picks++;
        Pick = random.NextInt(0, clips.Idles[list].Length);
        Phase = random.NextFloat();
        Until = now + random.NextFloat(clips.Repick.x, clips.Repick.y);
    }
}
