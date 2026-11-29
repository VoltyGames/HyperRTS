using HyperRTS.Simulation.Buildings.Placement;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Events;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Common.Systems;
using HyperRTS.Simulation.Navigation.Areas;
using HyperRTS.Simulation.Navigation.Grid;
using HyperRTS.Simulation.Navigation.Reach;
using HyperRTS.Simulation.Orders;
using HyperRTS.Simulation.Production;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace HyperRTS.Simulation.Buildings.Construction
{
    /// <summary>
    /// Runs Build orders: builders walk to an allied site and add progress while in reach (<see cref="BuildWork"/> is on those frames), and a squad adds it for each
    /// living member. A site at full progress completes and raises <see cref="BuildingCompleted"/>. A builder that
    /// finishes a line piece with nothing queued goes on to the nearest unfinished piece of the same wall.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(ProductionSystemGroup))]
    public partial struct ConstructionSystem : ISystem
    {
        private TargetReach _reach;
        private EventWriter<BuildingCompleted> _completed;
        private EntityQuery _lines;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _reach = new TargetReach(ref state);
            // Pieces destroyed this frame are skipped in the job by their health.
            _lines = SystemAPI.QueryBuilder().WithAll<LinePlacement, NavObstacle, LocalTransform, Owner>().Build();
            state.RequireForUpdate<MapSettings>();
            state.RequireForUpdate<NavGrid>();
            _completed = new EventWriter<BuildingCompleted>(ref state);
            state.RequireForUpdate<OwnerRelations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            _reach.Update(ref state, SystemAPI.GetSingleton<MapSettings>());
            _completed.Update(ref state);

            var lines = _lines.ToEntityListAsync(state.WorldUpdateAllocator, state.Dependency, out var listed);
            state.Dependency = listed;
            new BuildJob
            {
                DeltaTime = SystemAPI.Time.DeltaTime,
                Relations = SystemAPI.GetSingleton<OwnerRelations>(),
                SiteLookup = SystemAPI.GetComponentLookup<ConstructionProgress>(false),
                SiteWorkLookup = SystemAPI.GetComponentLookup<SiteWork>(true),
                ProducibleLookup = SystemAPI.GetComponentLookup<Producible>(true),
                Reach = _reach,
                OwnerLookup = SystemAPI.GetComponentLookup<Owner>(true),
                CrewLookup = SystemAPI.GetBufferLookup<SquadMember>(true),
                WorkLookup = SystemAPI.GetComponentLookup<SquadWork>(false),
                ObstacleLookup = SystemAPI.GetComponentLookup<NavObstacle>(true),
                TransformLookup = SystemAPI.GetComponentLookup<LocalTransform>(true),
                QueueLookup = SystemAPI.GetBufferLookup<QueuedOrder>(true),
                LineLookup = SystemAPI.GetComponentLookup<LinePlacement>(true),
                HealthLookup = SystemAPI.GetComponentLookup<Health>(true),
                Lines = lines.AsDeferredJobArray(),
                Grid = SystemAPI.GetSingleton<NavGrid>(),
            }.Schedule();

            new FinishJob
            {
                Completed = _completed,
            }.Schedule();
        }

        /// <summary>Completes every site at full progress, however it got there.</summary>
        [BurstCompile]
        private partial struct FinishJob : IJobEntity
        {
            public EventWriter<BuildingCompleted> Completed;

            private void Execute(Entity site, ref ConstructionProgress progress,
                EnabledRefRW<ConstructionProgress> underConstruction, in Owner owner)
            {
                if (progress.Value < 1f)
                {
                    return;
                }

                underConstruction.ValueRW = false;
                Completed.Add(new BuildingCompleted { Building = site, Owner = owner.Value });
            }
        }
    }
}
