using HyperRTS.Presentation.Rendering.Parts;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Machines
{
    /// <summary>
    /// Hides a stretch part while its scale is flat on some axis, since a squashed mesh still draws its faces as a
    /// card (an empty truck bed showing a picture of its cargo).
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateBefore(typeof(EntitiesGraphicsSystem))]
    public partial struct FlattenedPartSystem : ISystem
    {
        /// <summary>Scale on any axis below which a part counts as flat: a metre-sized mesh is under a centimetre thick.</summary>
        private const float FlatScale = 0.01f;

        private RenderSwitch _switch;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _switch = new RenderSwitch(ref state);
            state.RequireForUpdate<MachinePart>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            _switch.Update(ref state);
            foreach (var (stretch, entity) in SystemAPI.Query<RefRO<PostTransformMatrix>>()
                         .WithAll<MachinePart>().WithEntityAccess())
            {
                var hide = IsFlat(stretch.ValueRO.Value);
                if (_switch.IsHidden(entity, HideReason.Flattened) != hide)
                {
                    _switch.SetGroup(entity, HideReason.Flattened, hide);
                }
            }
        }

        private static bool IsFlat(float4x4 m)
        {
            var scale = new float3(math.length(m.c0.xyz), math.length(m.c1.xyz), math.length(m.c2.xyz));
            return math.cmin(scale) < FlatScale;
        }
    }
}
