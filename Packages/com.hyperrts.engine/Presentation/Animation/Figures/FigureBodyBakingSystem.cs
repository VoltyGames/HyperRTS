using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;

namespace HyperRTS.Presentation.Animation.Figures
{
    /// <summary>
    /// Writes into each figure body's <see cref="BodyMesh"/> buffer the render mesh array index of each of its meshes,
    /// once Entities Graphics has built the array.
    /// </summary>
    [WorldSystemFilter(WorldSystemFilterFlags.BakingSystem)]
    [UpdateInGroup(typeof(PostBakingSystemGroup))]
    public partial struct FigureBodyBakingSystem : ISystem
    {
        private EntityQuery _sources;

        public void OnCreate(ref SystemState state)
        {
            _sources = new EntityQueryBuilder(Allocator.Temp).WithAll<BodyMeshSource, MaterialMeshInfo>()
                .WithOptions(EntityQueryOptions.IncludePrefab | EntityQueryOptions.IncludeDisabledEntities |
                             EntityQueryOptions.IgnoreComponentEnabledState).Build(ref state);
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            using var sources = _sources.ToEntityArray(Allocator.Temp);
            foreach (var entity in sources)
            {
                var source = em.GetComponentData<BodyMeshSource>(entity);
                var mesh = em.GetComponentData<MaterialMeshInfo>(entity).Mesh;
                var pool = em.GetBuffer<BodyMesh>(source.Body);
                pool[source.Index] = new BodyMesh { Mesh = mesh };
            }
        }
    }
}
