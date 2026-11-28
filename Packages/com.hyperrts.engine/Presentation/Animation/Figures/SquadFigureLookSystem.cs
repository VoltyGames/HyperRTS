using HyperRTS.Presentation.Rendering.LitTeam;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Systems;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures
{
    /// <summary>
    /// Gives each new squad's figures their <see cref="FigureLook"/> once its spawn number is known: the body mesh,
    /// scale, fabric tint and dust, seeded so every client and a replay show the same soldiers. Runs once per squad.
    /// </summary>
    [BurstCompile]
    [WorldSystemFilter(SimulationWorlds.Presented)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    [UpdateBefore(typeof(SquadFigureSystem))]
    public partial struct SquadFigureLookSystem : ISystem
    {
        private EntityQuery _new;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _new = SystemAPI.QueryBuilder().WithAll<NewFigures, SquadFigures, SpawnNumber>().Build();
            state.RequireForUpdate(_new);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Enabled bits count here, unlike for RequireForUpdate, so a match of placed squads schedules nothing.
            if (_new.IsEmpty)
            {
                return;
            }

            state.Dependency = new LookJob
            {
                Pools = SystemAPI.GetBufferLookup<BodyMesh>(true),
                Parts = SystemAPI.GetComponentLookup<FigurePart>(true),
                Meshes = SystemAPI.GetComponentLookup<MaterialMeshInfo>(),
                Tints = SystemAPI.GetComponentLookup<FabricTint>(),
                Grime = SystemAPI.GetComponentLookup<GrimeLevels>(),
                Spots = SystemAPI.GetComponentLookup<LocalTransform>(),
            }.Schedule(state.Dependency);
        }

        [BurstCompile]
        private partial struct LookJob : IJobEntity
        {
            [ReadOnly] public BufferLookup<BodyMesh> Pools;
            [ReadOnly] public ComponentLookup<FigurePart> Parts;
            public ComponentLookup<MaterialMeshInfo> Meshes;
            public ComponentLookup<FabricTint> Tints;
            public ComponentLookup<GrimeLevels> Grime;
            public ComponentLookup<LocalTransform> Spots;

            private void Execute(DynamicBuffer<SquadFigure> figures, in DynamicBuffer<FigureRenderer> renderers,
                in SquadFigures squad, in SpawnNumber number, EnabledRefRW<NewFigures> waiting)
            {
                // A local world numbers a spawn in its next simulation update.
                if (number.Value == 0)
                {
                    return;
                }

                waiting.ValueRW = false;
                var taken = new NativeList<int>(figures.Length, Allocator.Temp);
                for (var i = 0; i < figures.Length; i++)
                {
                    ref var figure = ref figures.ElementAt(i);
                    figure.Look = squad.Variety.Roll(number.Value, i, Pool(renderers, figure.Figure), taken);
                    Resize(figure.Figure, figure.Look.Scale);
                    if (figure.HasOtherModel)
                    {
                        Resize(figure.Other.Model.Figure, figure.Look.Scale);
                    }
                }

                foreach (var renderer in renderers)
                {
                    if (Pools.TryGetBuffer(renderer.Part, out var pool))
                    {
                        Dress(renderer.Part, pool, figures[Parts[renderer.Part].Index].Look);
                    }
                }
            }

            // The base model's body pool, which sets the pick; a figure without a body has none.
            private readonly NativeArray<BodyMesh> Pool(in DynamicBuffer<FigureRenderer> renderers, Entity model)
            {
                foreach (var renderer in renderers)
                {
                    if (renderer.Model == model && Pools.TryGetBuffer(renderer.Part, out var pool))
                    {
                        return pool.AsNativeArray();
                    }
                }

                return default;
            }

            private void Resize(Entity model, float scale)
            {
                var spot = Spots[model];
                spot.Scale = scale;
                Spots[model] = spot;
            }

            private void Dress(Entity part, in DynamicBuffer<BodyMesh> pool, in FigureLook look)
            {
                var mesh = Meshes[part];
                mesh.Mesh = look.Mesh(pool);
                Meshes[part] = mesh;
                Tints[part] = look.Fabric;
                Grime[part] = look.Grime;
            }
        }
    }
}
