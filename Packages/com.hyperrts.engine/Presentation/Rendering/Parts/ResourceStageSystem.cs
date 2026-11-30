using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Systems;
using HyperRTS.Simulation.Resources.Gathering;
using HyperRTS.Simulation.Resources.Income;
using Unity.Burst;
using Unity.Entities;
using Unity.Rendering;

namespace HyperRTS.Presentation.Rendering.Parts
{
    /// <summary>
    /// Shows the <see cref="ResourceStage"/> model matching how much of a resource node or an income reserve is left.
    /// </summary>
    [WorldSystemFilter(SimulationWorlds.Presented)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateBefore(typeof(EntitiesGraphicsSystem))]
    [BurstCompile]
    public partial struct ResourceStageSystem : ISystem
    {
        private RenderSwitch _switch;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _switch = new RenderSwitch(ref state);
            state.RequireForUpdate<ShownResourceStage>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            _switch.Update(ref state);
            foreach (var (node, stages, shown, entity) in SystemAPI
                         .Query<RefRO<ResourceNode>, DynamicBuffer<ResourceStage>, RefRW<ShownResourceStage>>()
                         .WithChangeFilter<ResourceNode>().WithEntityAccess())
            {
                Show(entity, stages, ref shown.ValueRW, node.ValueRO.Remaining);
            }

            foreach (var (reserve, stages, shown, entity) in SystemAPI
                         .Query<RefRO<ResourceReserve>, DynamicBuffer<ResourceStage>, RefRW<ShownResourceStage>>()
                         .WithChangeFilter<ResourceReserve>().WithEntityAccess())
            {
                Show(entity, stages, ref shown.ValueRW, reserve.ValueRO.Share);
            }
        }

        private void Show(Entity entity, DynamicBuffer<ResourceStage> stages, ref ShownResourceStage shown, float share)
        {
            var index = IModelStage.Pick(stages.AsNativeArray(), share);
            if (index == shown.Index)
            {
                return;
            }

            shown.Index = index;
            _switch.ShowStage(entity, stages.AsNativeArray(), index);
        }
    }
}
