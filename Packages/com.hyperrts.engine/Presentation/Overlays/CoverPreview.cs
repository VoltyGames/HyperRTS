using System;
using HyperRTS.Presentation.Common;
using HyperRTS.Presentation.Interaction;
using HyperRTS.Presentation.Rendering;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Selection;
using HyperRTS.Simulation.Squads.Cover;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace HyperRTS.Presentation.Overlays;

/// <summary>
/// With squads selected and the pointer over open ground, rings on the cover spots a move there would use (green
/// heavy, yellow light), or a red ring when it would find none. Uses the search of <c>SquadCoverSystem</c>. Over cover
/// work that a right-click would take, it rings the spots the squads would be sent to.
/// </summary>
public sealed class CoverPreview(Mesh ring) : IDisposable
{
    private const float SpotRadius = 0.45f;
    private const float NoneRadius = 0.9f;
    private const float Lift = 0.08f;

    private readonly LiveQuery _squads = new(entityManager => entityManager.CreateEntityQuery(
        ComponentType.ReadOnly<Selected>(),
        ComponentType.ReadOnly<SquadMember>(),
        ComponentType.ReadOnly<Owner>(),
        ComponentType.ReadOnly<LocalTransform>()));

    private readonly LiveSingleton<CoverSpots> _spots = new();
    private readonly LiveSingleton<CoverRules> _rules = new();
    private readonly LiveSingleton<SquadRules> _squadRules = new();
    private readonly LiveSingleton<HoveredEntity> _hovered = new();
    private readonly LiveSingleton<CursorIntent> _intent = new();
    private readonly InstanceBuffer<OverlayInstance> _rings = new InstanceBuffer<OverlayInstance>(ring);
    private NativeList<int> _near = new NativeList<int>(32, Allocator.Persistent);

    public void Gather(MatchView view, OverlayStyle style)
    {
        var entityManager = view.EntityManager;
        if (view.Placement.Active || !_hovered.TryGet(entityManager, out var hovered))
        {
            return;
        }

        _spots.Complete(entityManager);
        if (!_spots.TryGet(entityManager, out var spots) || !spots.IsCreated || !_rules.TryGet(entityManager, out var rules)
            || !_squadRules.TryGet(entityManager, out var squads)
            || !TryFindSquadCenter(view, out var center))
        {
            return;
        }

        if (hovered.Value != Entity.Null)
        {
            GatherWork(entityManager, hovered.Value, spots, rules, center, style);
            return;
        }

        if (!hovered.HasGround)
        {
            return;
        }

        GatherGround(hovered.Ground, spots, rules, squads, center, style);
    }

    private void GatherGround(float3 ground, in CoverSpots spots, in CoverRules rules, in SquadRules squads,
        float2 center, OverlayStyle style)
    {
        var heading = math.normalizesafe(ground.xz - center);
        _near.Clear();
        spots.FindNear(ground.xz, rules.Reach(squads.MaxSpread), _near);
        var found = false;
        foreach (var index in _near)
        {
            var spot = spots.Spots[index];
            if (rules.Faces(spot.Facing, heading))
            {
                found = true;
                Add(spot.Position, SpotRadius, SpotColor(spot.Kind, style));
            }
        }

        if (!found)
        {
            Add(ground, NoneRadius, style.noCover);
        }
    }

    /// <summary>The spots a right-click on the hovered work would send the squads to, when that click is a take-cover order.</summary>
    private void GatherWork(EntityManager entityManager, Entity work, in CoverSpots spots, in CoverRules rules,
        float2 center, OverlayStyle style)
    {
        if (!_intent.TryGet(entityManager, out var intent) || intent.Kind != CursorKind.Garrison
            || !entityManager.HasBuffer<CoverSpot>(work))
        {
            return;
        }

        var buffer = entityManager.GetBuffer<CoverSpot>(work, true);
        var cover = new CoverWork(work, buffer, entityManager.GetComponentData<LocalTransform>(work), spots, rules);
        _near.Clear();
        cover.Choose(center, _near);
        foreach (var index in _near)
        {
            Add(cover.Position(index), SpotRadius, SpotColor(buffer[index].Kind, style));
        }
    }

    private static Color SpotColor(CoverKind kind, OverlayStyle style) =>
        kind == CoverKind.Heavy ? style.heavyCover : style.lightCover;

    public void Draw(OverlayMaterials materials, int layer) => _rings.Draw(materials.OnTop, layer);

    public void Dispose()
    {
        _rings.Dispose();
        _near.Dispose();
    }

    /// <summary>The middle of the local player's selected squads; false when none is selected.</summary>
    private bool TryFindSquadCenter(MatchView view, out float2 center)
    {
        var query = _squads.In(view.EntityManager);
        using var owners = query.ToComponentDataArray<Owner>(Allocator.Temp);
        using var transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        var sum = float2.zero;
        var count = 0;
        for (var i = 0; i < owners.Length; i++)
        {
            if (owners[i].Value == view.Local.Owner)
            {
                sum += transforms[i].Position.xz;
                count++;
            }
        }

        center = count > 0 ? sum / count : float2.zero;
        return count > 0;
    }

    private void Add(float3 position, float radius, Color color)
    {
        var matrix = Matrix4x4.TRS(new Vector3(position.x, position.y + Lift, position.z), Quaternion.identity,
            new Vector3(radius, 1f, radius));
        _rings.Add(new OverlayInstance(matrix, color));
    }
}
