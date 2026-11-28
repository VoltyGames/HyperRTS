using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>What a living figure is doing beside its movement, which picks its pose.</summary>
internal readonly struct FigureActivity(bool firing, MemberAction action, bool covered, bool underFire, IdleState idle)
{
    public readonly bool Firing = firing;
    public readonly MemberAction Action = action;

    /// <summary>Crouched in cover, where it plays the cover clips while it doesn't fire.</summary>
    public readonly bool Covered = covered;

    /// <summary>Its squad has suppression, so in cover it peeks for the shooter.</summary>
    public readonly bool UnderFire = underFire;

    /// <summary>Which idle list a halted figure picks from.</summary>
    public readonly IdleState Idle = idle;
}
