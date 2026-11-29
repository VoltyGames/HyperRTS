using HyperRTS.Simulation.Buildings.Placement;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Navigation.Agents;
using HyperRTS.Simulation.Navigation.Areas;
using HyperRTS.Simulation.Navigation.Grid;
using HyperRTS.Simulation.Navigation.Reach;
using HyperRTS.Simulation.Orders;
using HyperRTS.Simulation.Production;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Simulation.Buildings.Construction
{
    /// <summary>Single-threaded so several builders can add to one site.</summary>
    [BurstCompile]
    [WithPresent(typeof(ActiveOrder), typeof(MoveDestination), typeof(Arrival), typeof(BuildWork))]
    public partial struct BuildJob : IJobEntity
    {
        public float DeltaTime;
        public OwnerRelations Relations;
        public ComponentLookup<ConstructionProgress> SiteLookup;
        [ReadOnly] public ComponentLookup<SiteWork> SiteWorkLookup;
        [ReadOnly] public ComponentLookup<Producible> ProducibleLookup;
        public TargetReach Reach;
        [ReadOnly] public NavGrid Grid;
        [ReadOnly] public ComponentLookup<Owner> OwnerLookup;
        [ReadOnly] public BufferLookup<SquadMember> CrewLookup;
        public ComponentLookup<SquadWork> WorkLookup;
        [ReadOnly] public ComponentLookup<NavObstacle> ObstacleLookup;
        [ReadOnly] public ComponentLookup<LocalTransform> TransformLookup;
        [ReadOnly] public BufferLookup<QueuedOrder> QueueLookup;
        [ReadOnly] public ComponentLookup<LinePlacement> LineLookup;
        [ReadOnly] public ComponentLookup<Health> HealthLookup;

        /// <summary>Every standing line piece, built or not.</summary>
        [ReadOnly] public NativeArray<Entity> Lines;

        private void Execute(Entity builderEntity, in Builder builder, ref ActiveOrder order, EnabledRefRW<ActiveOrder> busy,
            RefRW<MoveDestination> destination, EnabledRefRW<MoveDestination> moving, EnabledRefRW<Arrival> arrived, EnabledRefRW<BuildWork> working,
            in LocalTransform transform, in NavAgent agent, in Owner owner)
        {
            WorkLookup.DisableIfPresent(builderEntity);
            working.ValueRW = false;
            if (!busy.ValueRO || order.Value.Type != OrderType.Build)
            {
                return;
            }

            var site = order.Value.Target;
            if (!IsAlliedSite(site, owner.Value))
            {
                ActiveOrder.Finish(busy, moving);
                return;
            }

            var walk = Reach.Approach(site, transform, agent,
                new MoveControl(destination, moving, arrived), Grid, ReachClaims.None);
            if (ActiveOrder.StopsShort(walk, busy, moving))
            {
                return;
            }

            working.ValueRW = true;
            SendToWork(builderEntity, site);
            if (!Advance(site, builder.Rate * Crew(builderEntity)))
            {
                return;
            }

            MoveOn(builderEntity, site, transform.Position, ref order, busy, moving);
        }

        // A finished piece ends the order, or sends the builder to the next piece of its wall.
        private void MoveOn(Entity builderEntity, Entity site, float3 from, ref ActiveOrder order,
            EnabledRefRW<ActiveOrder> busy, EnabledRefRW<MoveDestination> moving)
        {
            var next = Entity.Null;
            if (QueueLookup[builderEntity].IsEmpty)
            {
                var wall = new WallLine(Lines, LineLookup, OwnerLookup, HealthLookup, SiteLookup, Reach);
                next = wall.NearestUnfinished(site, from);
            }

            if (next == Entity.Null)
            {
                ActiveOrder.Finish(busy, moving);
                return;
            }

            var position = TransformLookup[next].Position;
            order.Value = new Order { Type = OrderType.Build, Target = next, Position = position };
        }

        /// <summary>A squad's work is its living members, each adding the builder's rate.</summary>
        private int Crew(Entity builder) =>
            CrewLookup.TryGetBuffer(builder, out var members) ? new SquadRoster(members).CountLiving() : 1;

        /// <summary>Sends a squad's members along the site's long side to do its work.</summary>
        private void SendToWork(Entity builder, Entity site)
        {
            if (!WorkLookup.HasComponent(builder) || !ObstacleLookup.TryGetComponent(site, out var obstacle))
            {
                return;
            }

            var place = TransformLookup[site];
            var along = math.rotate(place.Rotation, new float3(1f, 0f, 0f)).xz;
            WorkLookup[builder] = new SquadWork
            {
                Center = place.Position.xz,
                Along = math.normalizesafe(along, new float2(1f, 0f)),
                Length = obstacle.Size.x,
                HalfWidth = obstacle.Size.y * 0.5f,
                Action = SiteWorkLookup[site].Action,
                Progress = SiteLookup[site].Value,
            };
            WorkLookup.SetComponentEnabled(builder, true);
        }

        private bool IsAlliedSite(Entity site, byte owner)
        {
            if (!Reach.Exists(site))
            {
                return false;
            }

            return BuildingRules.IsAlliedSite(SiteLookup, OwnerLookup, Relations, site, owner);
        }

        /// <summary>Adds this frame's work and returns true once the site is at full progress.</summary>
        private bool Advance(Entity site, float rate)
        {
            ref var progress = ref SiteLookup.GetRefRW(site).ValueRW;
            progress.Value += DeltaTime * rate / Producible.GetBuildTime(ProducibleLookup, site);
            if (progress.Value < 1f)
            {
                return false;
            }

            progress.Value = 1f;
            return true;
        }
    }
}
