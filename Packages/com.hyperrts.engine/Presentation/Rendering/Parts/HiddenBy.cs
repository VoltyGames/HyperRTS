using System;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Destruction;
using Unity.Entities;

namespace HyperRTS.Presentation.Rendering.Parts;

/// <summary>Why a mesh isn't drawn; a mesh draws only while it has no reason.</summary>
[Flags]
public enum HideReason : ushort
{
    Fog = 1 << 0,
    Inside = 1 << 1,

    /// <summary>Not the damage or resource stage on screen.</summary>
    Stage = 1 << 2,

    /// <summary>The intact model of a broken or holed section.</summary>
    Section = 1 << 3,

    /// <summary>A squad figure out of play.</summary>
    Figure = 1 << 4,

    /// <summary>A finished building's construction site dressing.</summary>
    Site = 1 << 5,

    /// <summary>A model variant other than the one picked for this entity.</summary>
    Variant = 1 << 6,

    /// <summary>A garrison part whose passengers aren't aboard.</summary>
    Garrison = 1 << 7,

    /// <summary>A figure's gear for an action it isn't doing.</summary>
    Gear = 1 << 8,

    /// <summary>A machine part stretched flat (an empty truck's cargo), which would still draw as a card.</summary>
    Flattened = 1 << 9,
}

/// <summary>
/// Every <see cref="HideReason"/> set on a mesh or gameplay root. A root's own reasons record what its parts
/// were given, so <see cref="RenderSwitch"/> walks them only on a flip.
/// </summary>
public struct HiddenBy : IComponentData
{
    public HideReason Reasons;

    public readonly bool Has(HideReason reason) => (Reasons & reason) != 0;

    public void Set(HideReason reason, bool hide) => Reasons = hide ? Reasons | reason : Reasons & ~reason;
}
