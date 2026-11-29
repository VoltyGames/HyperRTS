using HyperRTS.Simulation.Common.Infantry;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Simulation.Squads.Cover;

/// <summary>
/// The <see cref="CoverSpot"/>s of one prop in world space, and the ones a squad standing on a given side of it
/// should take: the free spots whose front arc, as <see cref="CoverRules"/> sets it, faces away from the squad,
/// so it stays behind the work and faces over it.
/// </summary>
public readonly struct CoverWork(Entity prop, DynamicBuffer<CoverSpot> spots, LocalTransform transform, CoverSpots index,
    CoverRules rules)
{
    public float3 Position(int spot) => transform.TransformPoint(spots[spot].Position);

    public float2 Facing(int spot) =>
        math.normalizesafe(math.rotate(transform.Rotation, new float3(spots[spot].Facing.x, 0f, spots[spot].Facing.y)).xz);

    /// <summary>Fills <paramref name="chosen"/> with the numbers of the spots, in the prop's buffer, for a squad at <paramref name="squad"/>.</summary>
    public void Choose(float2 squad, NativeList<int> chosen)
    {
        chosen.Clear();
        var anyFree = false;
        for (var i = 0; i < spots.Length && !anyFree; i++)
        {
            anyFree = IsFree(i);
        }

        for (var i = 0; i < spots.Length; i++)
        {
            if ((!anyFree || IsFree(i)) && rules.Faces(Facing(i), math.normalizesafe(Position(i).xz - squad)))
            {
                chosen.Add(i);
            }
        }

        if (chosen.IsEmpty)
        {
            for (var i = 0; i < spots.Length; i++)
            {
                chosen.Add(i);
            }
        }
    }

    /// <summary>Where the squad should halt, the middle of its chosen spots, and the way it faces there.</summary>
    public void Plan(float2 squad, out float3 position, out float2 facing)
    {
        var chosen = new NativeList<int>(spots.Length, Allocator.Temp);
        Choose(squad, chosen);
        var sum = float3.zero;
        var heading = float2.zero;
        foreach (var spot in chosen)
        {
            sum += Position(spot);
            heading += Facing(spot);
        }

        position = sum / chosen.Length;
        facing = math.normalizesafe(heading);
    }

    private bool IsFree(int spot)
    {
        if (!index.IsCreated || !index.TryFind(prop, (byte)spot, out var found))
        {
            return true;
        }

        return index.Reservations[found].IsFree;
    }
}
