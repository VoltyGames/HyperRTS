using HyperRTS.Presentation.Animation.Clips;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>What a <see cref="SquadFigure"/> has measured of its own movement and weapon fire.</summary>
public struct FigureMotion
{
    /// <summary>Slowest and fastest a stride plays against its clip, so a stray speed neither freezes nor blurs the legs.</summary>
    private const float SlowestRate = 0.5f;

    private const float FastestRate = 1.6f;

    /// <summary>Horizontal speed in m/s averaged over <see cref="SquadFigures.SpeedTime"/>.</summary>
    public float Speed;

    /// <summary>Seconds its measured speed has stayed under the walk stop speed.</summary>
    public float StoodStill;

    public float3 LastPosition;
    public ChangeTimer Shots;

    /// <summary>True on the frame its weapon fired, which restarts the fire clip once it has played out.</summary>
    public bool Shot;

    /// <summary>False until the first update records the position, so a spawn does not run.</summary>
    public bool Primed;

    /// <summary>Times its own speed that <paramref name="clip"/> plays so its feet keep to the ground at the figure's speed.</summary>
    public readonly float RateFor(in ClipRange clip)
    {
        if (clip.GroundSpeed <= 0f)
        {
            return 1f;
        }

        return math.clamp(Speed / clip.GroundSpeed, SlowestRate, FastestRate);
    }

    /// <summary>Records this frame's position and shot count.</summary>
    public void Observe(float3 position, byte shots, float deltaTime)
    {
        if (!Primed)
        {
            Primed = true;
            LastPosition = position;
        }

        var measured = deltaTime > 0f ? math.distance(position.xz, LastPosition.xz) / deltaTime : 0f;
        Speed = math.lerp(Speed, measured, 1f - math.exp(-deltaTime / SquadFigures.SpeedTime));
        StoodStill = measured < SquadFigures.WalkSpeed * SquadFigures.StopShare ? StoodStill + deltaTime : 0f;
        if (StoodStill > SquadFigures.HaltAfter)
        {
            Speed = 0f;
        }

        Shot = Shots.Update(shots, deltaTime);
        LastPosition = position;
    }
}
