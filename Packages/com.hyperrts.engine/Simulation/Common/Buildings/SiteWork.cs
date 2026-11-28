using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;

namespace HyperRTS.Simulation.Common.Buildings;

/// <summary>What a squad's members do while they raise this building, from its spec. Kept apart from the progress, which placement and replays rewrite.</summary>
public struct SiteWork : IComponentData
{
    public MemberAction Action;
}
