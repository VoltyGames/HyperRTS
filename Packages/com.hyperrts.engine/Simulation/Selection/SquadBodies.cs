using HyperRTS.Simulation.Common.Geometry;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Simulation.Selection;

/// <summary>The living soldiers of a squad as upright segments on screen, so any of them picks or box-selects the squad.</summary>
public readonly struct SquadBodies(DynamicBuffer<SquadMember> members, float3 squad, float height)
{
    /// <summary>Pixels from the pointer to the nearest living soldier's body, or false when none is on screen.</summary>
    public bool TryNearestDistance(in PickPointer pointer, out float nearest)
    {
        nearest = float.MaxValue;
        foreach (var member in members)
        {
            if (!member.Alive)
            {
                continue;
            }

            var feet = member.Position(squad);
            if (!SelectionMath.WorldToScreenPoint(pointer.ViewProjection, feet, pointer.ScreenSize, out var low) ||
                !SelectionMath.WorldToScreenPoint(pointer.ViewProjection, feet + new float3(0f, height, 0f),
                    pointer.ScreenSize, out var high))
            {
                continue;
            }

            nearest = math.min(nearest, Planar.PointSegmentDistance(pointer.Position, low, high));
        }

        return nearest < float.MaxValue;
    }

    /// <summary>Whether the middle of any living soldier's body is inside the screen rectangle.</summary>
    public bool AnyInRect(float4x4 viewProjection, float2 screenSize, float2 min, float2 max)
    {
        foreach (var member in members)
        {
            if (!member.Alive)
            {
                continue;
            }

            var middle = member.Position(squad) + new float3(0f, height * 0.5f, 0f);
            if (SelectionMath.WorldToScreenPoint(viewProjection, middle, screenSize, out var screen) &&
                SelectionMath.RectContains(min, max, screen))
            {
                return true;
            }
        }

        return false;
    }

}
