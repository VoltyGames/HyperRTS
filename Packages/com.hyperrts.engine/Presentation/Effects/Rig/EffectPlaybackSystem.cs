using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Presentation.Common;
using HyperRTS.Presentation.Effects.Streams;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Prefabs;
using HyperRTS.Simulation.Common.Systems;
using HyperRTS.Simulation.Cues;
using HyperRTS.Simulation.Cues.Effects;
using HyperRTS.Simulation.Navigation.Heights;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Presentation.Effects.Rig
{
    /// <summary>
    /// Bursts the frame's <see cref="CueEvent"/>s from the pool at their sockets; an impact plays the shooter's
    /// <see cref="SurfaceEffects"/> rig for the material struck, and a squad's fire plays at each firing figure's muzzle.
    /// Skips what the local player can't see or is beyond a rig's range.
    /// </summary>
    [WorldSystemFilter(SimulationWorlds.Presented)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateAfter(typeof(SquadFigureSystem))]
    public partial class EffectPlaybackSystem : SystemBase
    {
        private TypeCatalog<EffectSet> _catalog;
        private EffectPool _pool;
        private CueVisibility _visibility;
        private TracerFlights _tracers;
        private FigureMuzzles _muzzles;
        private readonly List<FigureMuzzles.Muzzle> _found = [];

        protected override void OnCreate()
        {
            _catalog = new TypeCatalog<EffectSet>(SystemAPI.QueryBuilder().WithAll<EntityInfo>()
                .WithAny<EntityEffect, EntityImpactEffects>().WithOptions(EntityQueryOptions.IncludePrefab).Build(),
                EffectSet.Read);
            _pool = World.GetOrCreateSystemManaged<EffectPoolSystem>().Pool;
            _visibility = new CueVisibility(ref CheckedStateRef);
            _tracers = new TracerFlights(_pool);
            _muzzles = new FigureMuzzles(EntityManager);
            RequireForUpdate<PrefabRegistry>();
            RequireForUpdate<CueQueue>();
        }

        protected override void OnUpdate()
        {
            _visibility.Begin();
            _muzzles.Begin();
            var now = (float)SystemAPI.Time.ElapsedTime;
            var registry = SystemAPI.GetSingleton<PrefabRegistry>();
            var hasTerrain = SystemAPI.TryGetSingleton(out TerrainHeight terrain);
            foreach (var cue in SystemAPI.GetSingletonBuffer<CueEvent>(true))
            {
                if (!_visibility.IsSeen(cue))
                {
                    continue;
                }

                if (cue.Slot == CueSlot.Impact)
                {
                    PlayImpact(cue, registry, terrain, hasTerrain);
                }
                else if (cue.Slot == CueSlot.Tracer)
                {
                    _tracers.Launch(FindRig(cue, registry), cue);
                }
                else
                {
                    PlayAt(cue, FindRig(cue, registry), now);
                }
            }

            _tracers.Advance(SystemAPI.Time.DeltaTime);
        }

        protected override void OnStopRunning() => _tracers.Clear();

        // A squad drawn as figures flashes at each firing figure's muzzle, and nowhere else.
        private void PlayAt(in CueEvent cue, GameObject rig, float now)
        {
            _found.Clear();
            if (cue.Slot != CueSlot.Fire || !_muzzles.Find(cue, now, _found))
            {
                _pool.Play(rig, cue.Position, EffectPose.Facing(cue.Direction));
                return;
            }

            foreach (var muzzle in _found)
            {
                _pool.Play(rig, muzzle.Position, EffectPose.Facing(muzzle.Direction));
            }
        }

        private GameObject FindRig(in CueEvent effect, in PrefabRegistry registry)
        {
            var set = _catalog.Find(EntityManager, registry, effect.TypeId);
            if (set == null || !set.TryGet(effect.Slot, effect.Variant, out var entry))
            {
                return null;
            }

            return entry.Rig.IsValid() ? entry.Rig.Value : null;
        }

        private void PlayImpact(in CueEvent impact, in PrefabRegistry registry, in TerrainHeight terrain,
            bool hasTerrain)
        {
            var prefab = _catalog.Find(EntityManager, registry, impact.TypeId)?.ImpactRig(impact.Material);
            var rig = _pool.Get(prefab);
            if (rig == null || !_pool.InRange(rig, impact.Position))
            {
                return;
            }

            // Variants share the root's ground alignment, since the pose is set before one is picked.
            var (position, rotation) = EffectPose.Impact(impact, terrain, hasTerrain, rig.alignToGround);
            rig.Play(position, rotation, impact.Radius);
        }
    }
}
