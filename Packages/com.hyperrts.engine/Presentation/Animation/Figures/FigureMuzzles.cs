using System.Collections.Generic;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.Cues;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// Where a squad's figures hold their weapon muzzles, read from the pose their renderers draw now, so a squad's fire
/// cue plays at each firing figure instead of at the squad.
/// </summary>
public sealed class FigureMuzzles(EntityManager entities)
{
    private readonly EntityQuery _squads = entities.CreateEntityQuery(
        ComponentType.ReadOnly<SquadFigures>(), ComponentType.ReadOnly<SpawnNumber>());

    private readonly Dictionary<int, Entity> _byNumber = [];
    private bool _listed;

    /// <summary>A muzzle in the world: where a shot leaves and the unit direction of the barrel.</summary>
    public readonly record struct Muzzle(float3 Position, float3 Direction);

    /// <summary>Call once per update, before <see cref="Find"/>.</summary>
    public void Begin() => _listed = false;

    /// <summary>
    /// Adds to <paramref name="muzzles"/> the muzzle of each living figure of the cue's squad that fires the cue's
    /// weapon, as it is at clock time <paramref name="now"/>. False when the cue's source is not a squad drawn as figures.
    /// </summary>
    public bool Find(in CueEvent cue, float now, List<Muzzle> muzzles)
    {
        if (cue.SourceNumber == 0 || !Squad(cue.SourceNumber, out var squad))
        {
            return false;
        }

        var figures = entities.GetBuffer<SquadFigure>(squad, true);
        var members = entities.GetBuffer<SquadMember>(squad, true);
        var parts = entities.GetBuffer<FigureRenderer>(squad, true);
        for (var i = 0; i < math.min(figures.Length, members.Length); i++)
        {
            if (members[i].Alive && members[i].Weapon == cue.Variant && figures[i].IsShown)
            {
                AddMuzzle(figures[i], parts, now, muzzles);
            }
        }

        return true;
    }

    private bool Squad(int number, out Entity squad)
    {
        if (!_listed)
        {
            List();
        }

        return _byNumber.TryGetValue(number, out squad);
    }

    private void List()
    {
        _listed = true;
        _byNumber.Clear();
        using var entities = _squads.ToEntityArray(Allocator.Temp);
        using var numbers = _squads.ToComponentDataArray<SpawnNumber>(Allocator.Temp);
        for (var i = 0; i < entities.Length; i++)
        {
            _byNumber[numbers[i].Value] = entities[i];
        }
    }

    private void AddMuzzle(in SquadFigure figure, in DynamicBuffer<FigureRenderer> parts, float now, List<Muzzle> muzzles)
    {
        if (figure.MuzzleBone == 0)
        {
            return;
        }

        ref var clips = ref figure.Clips.Value;

        foreach (var part in parts)
        {
            if (part.Model != figure.Model)
            {
                continue;
            }

            var skin = new PartPose(entities, part.Part).Skin(ref clips.Ragdoll, figure.MuzzleBone, now);
            var world = clips.Ragdoll.BoneWorld(figure.MuzzleBone, skin, entities.GetComponentData<LocalToWorld>(figure.Model).Value);
            muzzles.Add(new Muzzle(world.c3.xyz, math.normalize(world.c2.xyz)));
            return;
        }
    }
}
