using HyperRTS.Simulation.Common.Systems;
using Unity.Burst;
using Unity.Entities;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures
{
    /// <summary>Moves each <see cref="FallingWeapon"/> along its flight, then leaves it where it landed.</summary>
    [BurstCompile]
    [WorldSystemFilter(SimulationWorlds.Presented)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateAfter(typeof(CorpseSystem))]
    public partial struct FallingWeaponSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<FallingWeapon>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            new FlyJob { Now = (float)SystemAPI.Time.ElapsedTime }.ScheduleParallel();
        }

        [BurstCompile]
        private partial struct FlyJob : IJobEntity
        {
            public float Now;

            private void Execute(ref FallingWeapon weapon, ref LocalTransform transform, ref LocalToWorld world)
            {
                if (weapon.Landed)
                {
                    return;
                }

                transform = weapon.Place(Now);
                world.Value = transform.ToMatrix();
                weapon.Landed = weapon.Lands(Now);
            }
        }
    }
}
