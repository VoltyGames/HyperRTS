using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace HyperRTS.Simulation.Squads
{
    /// <summary>Fills a <see cref="SquadStanding"/> from every squad on the ground, before they walk.</summary>
    [BurstCompile]
    internal partial struct SquadStandingJob : IJobEntity
    {
        public SquadStanding Standing;
        [ReadOnly] public ComponentLookup<Inside> InsideLookup;

        private void Execute(Entity entity, in DynamicBuffer<SquadMember> members, in LocalTransform transform)
        {
            if (!InsideLookup.HasEnabled(entity))
            {
                Standing.Add(entity, transform.Position.xz, members);
            }
        }
    }
}
