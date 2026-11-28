using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;

namespace HyperRTS.Presentation.Animation.Figures
{
    /// <summary>
    /// Writes into each gear part's <see cref="GearMesh"/> buffer the render mesh array index of each of its meshes,
    /// then sets the part to what it draws while its figure does no action.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(PostBakingSystemGroup))]
    public partial struct FigureGearBakingSystem : ISystem
    {
        private EntityQuery _sources;
        private EntityQuery _parts;

        public void OnCreate(ref SystemState state)
        {
            const EntityQueryOptions options = EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities |
                                               EntityQueryOptions.IgnoreComponentEnabledState;
            _sources = new EntityQueryBuilder(Allocator.Temp).WithAll<GearMeshSource, MaterialMeshInfo>()
                .WithOptions(options).Build(ref state);
            _parts = new EntityQueryBuilder(Allocator.Temp).WithAll<GearMesh, GearShown, MaterialMeshInfo, HiddenBy>()
                .WithOptions(options).Build(ref state);
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            using var sources = _sources.ToEntityArray(Allocator.Temp);
            foreach (var entity in sources)
            {
                var source = em.GetComponentData<GearMeshSource>(entity);
                var meshes = em.GetBuffer<GearMesh>(source.Part);
                meshes[(int)source.Action] = new GearMesh
                {
                    Mesh = em.GetComponentData<MaterialMeshInfo>(entity).Mesh, Bone = source.Bone, Bounds = source.Bounds,
                };
            }

            using var parts = _parts.ToEntityArray(Allocator.Temp);
            foreach (var part in parts)
            {
                var drawn = em.GetComponentData<MaterialMeshInfo>(part);
                var hidden = em.GetComponentData<HiddenBy>(part);
                em.GetBuffer<GearMesh>(part)[(int)MemberAction.None].Draw(ref drawn, ref hidden);
                em.SetComponentData(part, drawn);
                em.SetComponentData(part, hidden);
                em.SetComponentEnabled<MaterialMeshInfo>(part, hidden.Reasons == 0);
            }
        }
    }
}
