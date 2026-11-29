using System.Collections.Generic;
using HyperRTS.Presentation.Effects.Lights;
using HyperRTS.Presentation.Effects.Rig;
using HyperRTS.Presentation.Quality;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Systems;
using HyperRTS.Simulation.Death;
using HyperRTS.Simulation.Vision;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

namespace HyperRTS.Presentation.Effects.Streams
{
    /// <summary>
    /// Streams each drawn entity's <see cref="LoopEffect"/>s at their sockets while in range, fading them with timers and
    /// <see cref="Decay"/>. Hands the streamed loops to <see cref="LoopLights"/> and <see cref="SmokeShadows"/>.
    /// </summary>
    [WorldSystemFilter(SimulationWorlds.Presented)]
    [UpdateInGroup(typeof(PresentationSystemGroup))]
    public partial class LoopEffectSystem : EffectStreamSystem
    {
        private readonly Dictionary<Entity, double> _firstSeen = [];
        private readonly List<Entity> _gone = [];
        private readonly SmokeShadows _smoke = new();
        private GameObject _lightsRoot;
        private LoopLights _lights;
        private EntityQuery _loops;
        private int _loopsVersion;
        private float _reach;
        private float _deltaTime;

        protected override void OnCreate()
        {
            base.OnCreate();
            _loops = GetEntityQuery(ComponentType.ReadOnly<LoopEffect>());
            RequireForUpdate(_loops);
            _lightsRoot = new GameObject("HyperRTS Loop Lights") { hideFlags = HideFlags.DontSave };
            _lights = new LoopLights(_lightsRoot.transform);
        }

        protected override void OnDestroy() => CoreUtils.Destroy(_lightsRoot);

        // The last loop is gone, so put out its light and shadow.
        protected override void OnStopRunning()
        {
            base.OnStopRunning();
            ShowLightsAndShadows(0f);
        }

        protected override void OnUpdate()
        {
            CompleteDependency();
            var now = SystemAPI.Time.ElapsedTime;
            _deltaTime = SystemAPI.Time.DeltaTime;
            _reach = PresentationQuality.Current.Effects == DetailLevel.Low ? 0.5f : 1f;
            var health = SystemAPI.GetComponentLookup<Health>(true);
            var decays = SystemAPI.GetComponentLookup<Decay>(true);
            Streams.BeginFrame();
            foreach (var (loops, place, entity) in SystemAPI.Query<DynamicBuffer<LoopEffect>, RefRO<LocalToWorld>>()
                         .WithNone<FogHidden, Inside, ConstructionProgress>().WithEntityAccess())
            {
                if (!_firstSeen.TryGetValue(entity, out var seen))
                {
                    _firstSeen[entity] = seen = now;
                }

                var fraction = health.TryGetComponent(entity, out var hp) ? hp.Fraction : 1f;
                var standing = decays.TryGetComponent(entity, out var decay) ? 1f - decay.DespawnProgress : 1f;
                for (var i = 0; i < loops.Length; i++)
                {
                    Stream(new LoopSource(entity, place.ValueRO, fraction, (float)(now - seen), standing), i, loops[i]);
                }
            }

            Streams.EndFrame();
            ShowLightsAndShadows((float)now);
            Prune();
        }

        private void Stream(in LoopSource source, int index, in LoopEffect loop)
        {
            var strength = loop.Strength(source.Age) * source.Standing;
            var belowHealth = loop.AboveHealth > 0f && source.Health <= loop.AboveHealth;
            if (strength <= 0f || belowHealth || !loop.Rig.IsValid())
            {
                return;
            }

            var socket = math.transform(source.Place.Value, loop.Socket);
            var state = Streams.Step(loop.Rig.Value, source.Entity, index, socket, _reach);
            if (state == null)
            {
                return;
            }

            state.EmitLoop(source.Place.Rotation, _deltaTime, strength);
            _lights.Offers.Add(state.Rig.LoopLight, socket, strength, state.Key, source.Age);
            // The shadow follows the smoke actually emitted, which density thins.
            _smoke.Offers.Add(state.Rig.SmokeShadow, socket, strength * DetailBudget.Density, state.Key, source.Age);
        }

        /// <summary>The entity a loop streams from, with its health fraction, seconds seen and how much of it still stands.</summary>
        private readonly record struct LoopSource(Entity Entity, LocalToWorld Place, float Health, float Age, float Standing);

        private void ShowLightsAndShadows(float time)
        {
            var eye = Pool.Eye;
            _lights.Show(eye, PresentationQuality.Current.Effects, time);
            _smoke.Show(eye, PresentationQuality.Current.Effects);
        }

        /// <summary>Forgets when entities that no longer exist were first seen, once loop entities came or went.</summary>
        private void Prune()
        {
            var version = _loops.GetCombinedComponentOrderVersion(includeEntityType: false);
            if (version == _loopsVersion)
            {
                return;
            }

            _loopsVersion = version;
            _gone.Clear();
            foreach (var entity in _firstSeen.Keys)
            {
                if (!EntityManager.Exists(entity))
                {
                    _gone.Add(entity);
                }
            }

            foreach (var entity in _gone)
            {
                _firstSeen.Remove(entity);
            }
        }
    }
}
