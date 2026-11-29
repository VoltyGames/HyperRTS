using HyperRTS.Simulation.Buildings.Placement;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Navigation.Areas;
using HyperRTS.Simulation.Navigation.Reach;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Simulation.Buildings.Construction;

/// <summary>
/// The line pieces of one wall seen through the job's lookups: the owner's pieces joined edge to edge to a site,
/// built or not, so a resumed wall is built to its ends.
/// </summary>
public struct WallLine(
    NativeArray<Entity> lines,
    ComponentLookup<LinePlacement> placements,
    ComponentLookup<Owner> owners,
    ComponentLookup<Health> healths,
    ComponentLookup<ConstructionProgress> progress,
    TargetReach reach)
{
    /// <summary>The unfinished piece nearest <paramref name="from"/> of the wall <paramref name="site"/> belongs to.</summary>
    public Entity NearestUnfinished(Entity site, float3 from)
    {
        if (!placements.HasComponent(site))
        {
            return Entity.Null;
        }

        var owner = owners[site].Value;
        var wall = new NativeList<Entity>(Allocator.Temp);
        var boxes = new NativeList<NavBox>(Allocator.Temp);
        foreach (var piece in lines)
        {
            if (piece == site || owners[piece].Value != owner || !Health.IsAlive(healths, piece))
            {
                continue;
            }

            wall.Add(piece);
            boxes.Add(reach.Footprint(piece));
        }

        return Nearest(site, from, wall, boxes);
    }

    private Entity Nearest(Entity site, float3 from, NativeList<Entity> wall, NativeList<NavBox> boxes)
    {
        var joined = new NativeArray<bool>(wall.Length, Allocator.Temp);
        var reached = new NativeList<NavBox>(Allocator.Temp) { reach.Footprint(site) };
        var best = Entity.Null;
        var bestDistance = float.MaxValue;
        for (var r = 0; r < reached.Length; r++)
        {
            var box = reached[r];
            for (var i = 0; i < wall.Length; i++)
            {
                if (joined[i] || !IsJoined(box, boxes[i]))
                {
                    continue;
                }

                joined[i] = true;
                reached.Add(boxes[i]);
                var distance = math.distancesq(from.xz, boxes[i].Center);
                if (IsUnfinished(wall[i]) && distance < bestDistance)
                {
                    best = wall[i];
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    private static bool IsJoined(in NavBox a, in NavBox b)
    {
        var reach = math.length(a.Half) + math.length(b.Half) + BuildingSpot.FlushTolerance;
        return math.distancesq(a.Center, b.Center) <= reach * reach
               && a.Gap(b) <= BuildingSpot.FlushTolerance;
    }

    private bool IsUnfinished(Entity piece) =>
        progress.IsComponentEnabled(piece) && progress[piece].Value < 1f;
}
