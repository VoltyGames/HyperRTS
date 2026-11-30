using HyperRTS.Simulation.Combat.Damage;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Events;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Common.Systems;
using HyperRTS.Simulation.Navigation.Spatial;
using HyperRTS.Simulation.Stats;
using HyperRTS.Simulation.Vision;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Transforms;

namespace HyperRTS.Simulation.Auras
{
    /// <summary>
    /// Every <see cref="Interval"/>, finds who stands in each active aura (finished, powered, alive), rewrites their
    /// <see cref="AuraPresence"/> and aura bonuses when that changes, and queues the auras' healing and damage.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(CombatSystemGroup))]
    [UpdateBefore(typeof(DamageSystem))]
    public partial struct AuraSystem : ISystem
    {
        public const float Interval = 0.25f;

        private NativeParallelMultiHashMap<Entity, AuraPresence> _hits;
        private NativeParallelMultiHashMap<Entity, AuraPresence> _coverage;
        private NativeParallelMultiHashMap<Entity, AuraPresence> _covers;
        private EventWriter<DamageEvent> _damage;
        private EntityQuery _auraQuery;
        private bool _hadAuras;
        private float _elapsed;

        public void OnCreate(ref SystemState state)
        {
            _hits = new NativeParallelMultiHashMap<Entity, AuraPresence>(256, Allocator.Persistent);
            _coverage = new NativeParallelMultiHashMap<Entity, AuraPresence>(64, Allocator.Persistent);
            _covers = new NativeParallelMultiHashMap<Entity, AuraPresence>(64, Allocator.Persistent);
            _damage = new EventWriter<DamageEvent>(ref state);
            _auraQuery = SystemAPI.QueryBuilder().WithAll<Aura>().Build();
            state.RequireForUpdate<SpatialIndex>();
            state.RequireForUpdate<OwnerRelations>();
        }

        public void OnDestroy(ref SystemState state)
        {
            state.CompleteDependency();
            _hits.Dispose();
            _coverage.Dispose();
            _covers.Dispose();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!IsDue(SystemAPI.Time.DeltaTime))
            {
                return;
            }

            _damage.Update(ref state);

            state.Dependency = new ClearJob { Hits = _hits, Coverage = _coverage, Covers = _covers }.Schedule(state.Dependency);
            new CollectJob
            {
                Index = SystemAPI.GetSingleton<SpatialIndex>(),
                Relations = SystemAPI.GetSingleton<OwnerRelations>(),
                Hits = _hits,
                Coverage = _coverage,
                Covers = _covers,
            }.Schedule();
            new ApplyJob
            {
                Hits = _hits,
                Coverage = _coverage,
                Covers = _covers,
                Relations = SystemAPI.GetSingleton<OwnerRelations>(),
                Auras = SystemAPI.GetComponentLookup<Aura>(true),
                Bonuses = SystemAPI.GetBufferLookup<GrantedModifier>(true),
                Modifiers = SystemAPI.GetBufferLookup<StatModifier>(false),
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                Damage = _damage,
            }.Schedule();
        }

        /// <summary>
        /// Every <see cref="Interval"/> while auras exist. Without auras there is nothing to apply, but one more pass
        /// after the last one goes clears its bonuses.
        /// </summary>
        private bool IsDue(float deltaTime)
        {
            if (IntervalTimer.Advance(ref _elapsed, Interval, deltaTime) == 0)
            {
                return false;
            }

            var hasAuras = !_auraQuery.IsEmptyIgnoreFilter;
            var due = hasAuras || _hadAuras;
            _hadAuras = hasAuras;
            return due;
        }

        [BurstCompile]
        private struct ClearJob : IJob
        {
            public NativeParallelMultiHashMap<Entity, AuraPresence> Hits;
            public NativeParallelMultiHashMap<Entity, AuraPresence> Coverage;
            public NativeParallelMultiHashMap<Entity, AuraPresence> Covers;

            public void Execute()
            {
                Hits.Clear();
                Coverage.Clear();
                Covers.Clear();
            }
        }

        [BurstCompile]
        [WithNone(typeof(Offline))]
        private partial struct CollectJob : IJobEntity
        {
            [ReadOnly] public SpatialIndex Index;
            public OwnerRelations Relations;
            public NativeParallelMultiHashMap<Entity, AuraPresence> Hits;
            public NativeParallelMultiHashMap<Entity, AuraPresence> Coverage;
            public NativeParallelMultiHashMap<Entity, AuraPresence> Covers;

            private void Execute(Entity entity, in Aura aura, in LocalTransform transform, in Owner owner)
            {
                var collector = new AuraCollector
                {
                    Relations = Relations,
                    Affects = aura.Affects,
                    Hits = Hits,
                    Coverage = Coverage,
                    Covers = Covers,
                    Presence = new AuraPresence
                    {
                        AuraId = aura.AuraId, Source = entity, SourceOwner = owner.Value, Countered = aura.Countered,
                        CoversMinimap = aura.CoversMinimap,
                    },
                };
                Index.Query(transform.Position, aura.Radius, ref collector);
            }
        }

        /// <summary>Single-threaded: aura damage goes to the one damage queue in a stable order.</summary>
        [BurstCompile]
        [WithPresent(typeof(MinimapCover))]
        private partial struct ApplyJob : IJobEntity
        {
            [ReadOnly] public NativeParallelMultiHashMap<Entity, AuraPresence> Hits;
            [ReadOnly] public NativeParallelMultiHashMap<Entity, AuraPresence> Coverage;
            [ReadOnly] public NativeParallelMultiHashMap<Entity, AuraPresence> Covers;
            public OwnerRelations Relations;
            [ReadOnly] public ComponentLookup<Aura> Auras;
            [ReadOnly] public BufferLookup<GrantedModifier> Bonuses;
            [ReadOnly] public ComponentLookup<LocalTransform> Transforms;
            public BufferLookup<StatModifier> Modifiers;
            public EventWriter<DamageEvent> Damage;

            private void Execute(Entity entity, DynamicBuffer<AuraPresence> presence, ref MinimapCover cover,
                EnabledRefRW<MinimapCover> covered)
            {
                var current = AuraPresences.Resolve(Hits, Coverage, Relations, entity).Items;
                if (!AuraPresences.Matches(presence, current))
                {
                    SwapBonuses(entity, presence, current);
                    presence.Clear();
                    foreach (var item in current)
                    {
                        presence.Add(item);
                    }
                }

                foreach (var item in current)
                {
                    Tick(entity, item);
                }

                UpdateCover(entity, ref cover, covered);
            }

            private readonly void UpdateCover(Entity entity, ref MinimapCover cover, EnabledRefRW<MinimapCover> covered)
            {
                var hidden = AuraPresences.TryResolveCover(Covers, Coverage, Relations, entity, out var owner);
                if (hidden && cover.SourceOwner != owner)
                {
                    cover.SourceOwner = owner;
                }

                if (covered.ValueRO != hidden)
                {
                    covered.ValueRW = hidden;
                }
            }

            private void SwapBonuses(Entity entity, DynamicBuffer<AuraPresence> previous,
                in FixedList512Bytes<AuraPresence> current)
            {
                if (!Modifiers.TryGetBuffer(entity, out var modifiers))
                {
                    return;
                }

                foreach (var item in previous)
                {
                    new StatModifiers(modifiers).RemoveSource(StatSource.Aura(item.AuraId));
                }

                foreach (var item in current)
                {
                    if (Bonuses.TryGetBuffer(item.Source, out var bonuses))
                    {
                        foreach (var bonus in bonuses)
                        {
                            modifiers.Add(bonus.Modifier);
                        }
                    }
                }
            }

            private void Tick(Entity entity, in AuraPresence item)
            {
                var aura = Auras[item.Source];
                var position = Transforms[entity].Position;
                var origin = Transforms[item.Source].Position;
                if (aura.HealPerSecond > 0f)
                {
                    Damage.Add(DamageEvent.Direct(entity, position, item.Source, item.SourceOwner,
                        -aura.HealPerSecond * Interval).Typed(aura.Damage).From(origin));
                }

                if (aura.DamagePerSecond > 0f)
                {
                    Damage.Add(DamageEvent.Direct(entity, position, item.Source, item.SourceOwner,
                        aura.DamagePerSecond * Interval).Typed(aura.Damage).From(origin));
                }
            }
        }
    }
}
