using System;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>A fallen figure on show, on its squad or as a corpse, which may go once its hold ends.</summary>
internal struct FallenFigure : IComparable<FallenFigure>
{
    /// <summary>The squad whose figure it is, at index <see cref="Figure"/>; null for a corpse.</summary>
    public Entity Squad;

    public int Figure;
    public Entity Corpse;
    public float3 Position;
    public float HeldUntil;

    /// <summary>Clock time it hides at; infinite while it may stay.</summary>
    public float HideAt;

    public int FallenCap;

    public readonly bool Staying => float.IsPositiveInfinity(HideAt);

    // The first to have fallen go first.
    public readonly int CompareTo(FallenFigure other) => HeldUntil.CompareTo(other.HeldUntil);
}
