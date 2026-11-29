using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Navigation.Agents;
using HyperRTS.Simulation.Navigation.Areas;
using HyperRTS.Simulation.Navigation.Grid;
using HyperRTS.Simulation.Vision;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Presentation.Environment.Ground.Stamps
{
    /// <summary>Lists the seen units standing in water, the only ones that can leave a wake.</summary>
    [BurstCompile]
    [WithNone(typeof(FogHidden), typeof(Inside))]
    public partial struct AfloatScanJob : IJobEntity
    {
        [ReadOnly] public NavGrid Grid;
        public NativeList<AfloatUnit> Afloat;

        private void Execute(Entity entity, in LocalToWorld transform, in NavAgent agent)
        {
            if (InWater(transform.Position))
            {
                Afloat.Add(new AfloatUnit { Entity = entity, Position = transform.Position, Radius = agent.Radius });
            }
        }

        // The height checks leave out aircraft and units on bridges.
        private readonly bool InWater(float3 position)
        {
            if ((Grid.Surface(Grid.Grid.Cell(position)) & NavSurface.Water) == 0)
            {
                return false;
            }

            return Grid.Terrain.Height(position.xz) < Grid.WaterLevel &&
                   position.y <= Grid.WaterLevel + TrampleStampSystem.MaxGroundGap;
        }
    }
}
