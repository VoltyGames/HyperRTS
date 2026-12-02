using HyperRTS.Simulation.Common.Infantry;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace HyperRTS.Simulation.Squads;

/// <summary>
/// Where each squad's living members stand at the start of the tick, read by every squad's walk while each squad
/// writes only its own members.
/// </summary>
internal struct SquadStanding(int squads, Allocator allocator)
{
    private NativeList<float2> _points = new(squads * 4, allocator);
    private NativeHashMap<Entity, int2> _runs = new(squads, allocator);

    public JobHandle Dispose(JobHandle dependency) =>
        JobHandle.CombineDependencies(_points.Dispose(dependency), _runs.Dispose(dependency));

    /// <summary>Records the living members of <paramref name="squad"/> standing round <paramref name="centre"/>.</summary>
    public void Add(Entity squad, float2 centre, in DynamicBuffer<SquadMember> members)
    {
        var start = _points.Length;
        foreach (var member in members)
        {
            if (member.Alive)
            {
                _points.Add(centre + member.Offset);
            }
        }

        _runs[squad] = new int2(start, _points.Length);
    }

    /// <summary>Whether <paramref name="squad"/> has members on the ground to stand clear of.</summary>
    public readonly bool Contains(Entity squad) => _runs.ContainsKey(squad);

    /// <summary>
    /// Moves <paramref name="point"/> straight away from each member of <paramref name="squad"/> within
    /// <paramref name="gap"/> of it, out to the gap.
    /// </summary>
    public readonly float2 PushClear(Entity squad, float2 point, float gap)
    {
        var run = _runs[squad];
        for (var i = run.x; i < run.y; i++)
        {
            var away = point - _points[i];
            var distance = math.length(away);
            if (distance < gap)
            {
                point = _points[i] + math.normalizesafe(away, new float2(1f, 0f)) * gap;
            }
        }

        return point;
    }
}
