using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Simulation.Tests;

/// <summary>What <see cref="SpawnTestKit"/> sets beyond its footprint.</summary>
public sealed class TestBuilding
{
    public bool Complete = true;
    public float BuildTime = 10f;
    public string Name = "Building";
    public int PopulationProvided;
    public float Power;
    public MemberAction BuildAction = MemberAction.Dig;
}
