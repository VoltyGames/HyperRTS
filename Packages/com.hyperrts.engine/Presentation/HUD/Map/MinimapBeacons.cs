using HyperRTS.Presentation.Common;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Vision;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace HyperRTS.Presentation.HUD.Map;

/// <summary>The pulsing rings the minimap draws for hostile beacons, fog of war or not.</summary>
internal sealed class MinimapBeacons
{
    private readonly LiveQuery _beacons = new(entityManager => entityManager.CreateEntityQuery(
        ComponentType.ReadOnly<MinimapBeacon>(),
        ComponentType.ReadOnly<Owner>(),
        ComponentType.ReadOnly<Health>(),
        ComponentType.ReadOnly<LocalToWorld>(),
        ComponentType.Exclude<Offline>()));

    public void Gather(MatchView view, MinimapStyle style, float time, NativeList<MinimapMarker> markers)
    {
        var query = _beacons.In(view.EntityManager);
        using var owners = query.ToComponentDataArray<Owner>(Allocator.Temp);
        using var healths = query.ToComponentDataArray<Health>(Allocator.Temp);
        using var transforms = query.ToComponentDataArray<LocalToWorld>(Allocator.Temp);
        var phase = style.BeaconPeriod > 0f ? math.frac(time / style.BeaconPeriod) : 0f;
        var color = style.BeaconColor;
        color.a *= 1f - phase;
        for (var i = 0; i < owners.Length; i++)
        {
            var hostile = view.Relations.IsHostile(view.Local.Owner, owners[i].Value);
            if (hostile && healths[i].Current > 0f)
            {
                markers.Add(new MinimapMarker
                {
                    Point = MinimapMath.WorldToMinimap(transforms[i].Position.xz, view.Map.Min, view.Map.Size),
                    Color = color,
                    Radius = math.lerp(style.StructureRadius, style.BeaconRadius, phase),
                    RingWidth = style.BeaconWidth,
                });
            }
        }
    }
}
