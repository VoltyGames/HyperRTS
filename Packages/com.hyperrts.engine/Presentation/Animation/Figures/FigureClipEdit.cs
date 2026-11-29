namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The last clip change of a <see cref="SquadFigure"/>, which its parts take on their own entities.</summary>
public struct FigureClipEdit
{
    /// <summary>Raised on each clip change, which its parts take when it differs from the one they last took.</summary>
    public uint Count;

    /// <summary>What the last change did: switched the legs' or the upper body's clip, or only retimed them.</summary>
    public bool LowerPlayed;

    public bool UpperPlayed;
    public bool Retimed;

    /// <summary>Start and rate of the upper body's clip when it was last switched.</summary>
    public float UpperStart;

    public float UpperRate;

    /// <summary>Forgets the last frame's clip change before this frame's.</summary>
    public void Clear()
    {
        LowerPlayed = false;
        UpperPlayed = false;
        Retimed = false;
    }

    /// <summary>Records that the parts switch to the figure's new clips, as far as asked.</summary>
    public void MarkPlayed(bool lower, bool upper, float upperStart, float upperRate)
    {
        LowerPlayed = lower;
        UpperPlayed = upper;
        if (upper)
        {
            UpperStart = upperStart;
            UpperRate = upperRate;
        }

        Count++;
    }

    /// <summary>Records that the parts take the figure's new legs' start and rate without switching.</summary>
    public void MarkRetimed()
    {
        Retimed = true;
        Count++;
    }
}
