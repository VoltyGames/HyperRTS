using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>What a living figure is doing beside its movement, which picks its pose.</summary>
internal readonly struct FigureActivity(bool firing, MemberAction action)
{
    public readonly bool Firing = firing;
    public readonly MemberAction Action = action;
}
