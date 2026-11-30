using HyperRTS.Simulation.Common.Players;
using Unity.Entities;
using Unity.Netcode;

namespace HyperRTS.Simulation.Vision;

/// <summary>
/// Enabled while an aura keeps this entity off the minimap of players hostile to <see cref="SourceOwner"/>; the main
/// view is unchanged. Replicated, since each client draws its own minimap.
/// </summary>
[GhostEnabledBit]
public struct MinimapCover : IComponentData, IEnableableComponent
{
    [GhostField] public byte SourceOwner;

    public readonly bool HidesFrom(in OwnerRelations relations, byte viewer) =>
        relations.IsHostile(viewer, SourceOwner);
}

/// <summary>
/// Shows this entity to hostile players on the minimap as a pulsing ring, through fog of war, while it is alive,
/// finished and powered.
/// </summary>
public struct MinimapBeacon : IComponentData { }
