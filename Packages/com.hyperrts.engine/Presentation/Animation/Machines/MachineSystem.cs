using HyperRTS.Presentation.Environment.Weather;
using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Abilities;
using HyperRTS.Simulation.Air;
using HyperRTS.Simulation.Buildings;
using HyperRTS.Simulation.Combat.Deploy;
using HyperRTS.Simulation.Combat.Weapons;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Buildings;
using HyperRTS.Simulation.Common.Geometry;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Production;
using HyperRTS.Simulation.Resources.Gathering;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Machines
{
    /// <summary>
    /// Runs machine clocks, easing them to a stop while a machine shouldn't run, and poses their parts from the clock.
    /// Links and pointers read last frame's transforms.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(PoseSystemGroup))]
    public partial struct MachineSystem : ISystem
    {
        private RenderSwitch _switch;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _switch = new RenderSwitch(ref state);
            state.RequireForUpdate<MachineClock>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            _switch.Update(ref state);
            // No Wind in the scene means still air.
            SystemAPI.TryGetSingleton(out WindState wind);
            state.Dependency = new ClockJob
            {
                DeltaTime = SystemAPI.Time.DeltaTime,
                Owners = SystemAPI.GetComponentLookup<Owner>(true),
                Offlines = SystemAPI.GetComponentLookup<Offline>(true),
                Poses = SystemAPI.GetBufferLookup<WeaponPose>(true),
                Deployables = SystemAPI.GetComponentLookup<Deployable>(true),
                Producers = SystemAPI.GetComponentLookup<Producer>(true),
                DropRuns = SystemAPI.GetComponentLookup<DropRun>(true),
                Works = SystemAPI.GetComponentLookup<BuildWork>(true),
                Harvesters = SystemAPI.GetComponentLookup<Harvester>(true),
                Harvests = SystemAPI.GetComponentLookup<HarvestState>(true),
                Cooldowns = SystemAPI.GetBufferLookup<AbilityCooldown>(true),
            }.ScheduleParallel(state.Dependency);
            state.Dependency = new PartJob
            {
                Clocks = SystemAPI.GetComponentLookup<MachineClock>(true),
                Places = SystemAPI.GetComponentLookup<LocalToWorld>(true),
                Downwind = wind.Downwind,
            }.ScheduleParallel(state.Dependency);
            state.Dependency = new StretchJob
            {
                Clocks = SystemAPI.GetComponentLookup<MachineClock>(true),
                Switch = _switch,
            }.Schedule(state.Dependency);
        }

        [BurstCompile]
        private partial struct ClockJob : IJobEntity
        {
            public float DeltaTime;
            [ReadOnly] public ComponentLookup<Owner> Owners;
            [ReadOnly] public ComponentLookup<Offline> Offlines;
            [ReadOnly] public BufferLookup<WeaponPose> Poses;
            [ReadOnly] public ComponentLookup<Deployable> Deployables;
            [ReadOnly] public ComponentLookup<Producer> Producers;
            [ReadOnly] public ComponentLookup<DropRun> DropRuns;
            [ReadOnly] public ComponentLookup<BuildWork> Works;
            [ReadOnly] public ComponentLookup<Harvester> Harvesters;
            [ReadOnly] public ComponentLookup<HarvestState> Harvests;
            [ReadOnly] public BufferLookup<AbilityCooldown> Cooldowns;

            private void Execute(ref MachineClock clock)
            {
                if (clock.Run == MachineRun.Deployed)
                {
                    clock.Follow(Deployables[clock.Owner].Progress, DeltaTime);
                    return;
                }

                if (clock.Run == MachineRun.Loaded)
                {
                    clock.Follow(Harvesters[clock.Owner].LoadFraction(Harvests[clock.Owner]), DeltaTime);
                    return;
                }

                // Owner sits on the game entity, not on a machine nested in its model.
                var owned = Owners.TryGetComponent(clock.Owner, out var owner) && owner.Value != Owner.Neutral;
                clock.Advance((!clock.OwnedOnly || owned) && Runs(ref clock), DeltaTime);
            }

            private bool Runs(ref MachineClock clock)
            {
                var building = clock.Owner;
                var offline = Offlines.HasEnabled(building) ? Offlines[building] : default;
                return clock.Run switch
                {
                    MachineRun.Powered => offline.Reasons == OfflineReason.None,
                    MachineRun.Producing => Producers.TryGetComponent(building, out var working) && working.State == ProducerState.Working,
                    MachineRun.Firing => clock.ChangedRecently(Shots(building), DeltaTime),
                    MachineRun.Releasing => Producers.TryGetComponent(building, out var producer) && clock.ChangedRecently(producer.Released, DeltaTime),
                    MachineRun.Dropping => DropRuns.TryGetComponent(building, out var drop) && drop.Active,
                    MachineRun.Building => clock.WorkedRecently(Works.HasEnabled(building), DeltaTime),
                    MachineRun.Gathering => Harvests.TryGetComponent(building, out var gather) && gather.Filling,
                    MachineRun.Charged => clock.WorkedRecently(Charged(building), DeltaTime),
                    MachineRun.Unloading => Harvests.TryGetComponent(building, out var unload) && unload.Phase == HarvestPhase.Unloading,
                    _ => true,
                };
            }

            private bool Charged(Entity building)
            {
                if (!Cooldowns.TryGetBuffer(building, out var cooldowns))
                {
                    return false;
                }

                foreach (var cooldown in cooldowns)
                {
                    if (cooldown.IsReady)
                    {
                        return true;
                    }
                }

                return false;
            }

            // Any weapon or interceptor shot changes the sum, which wraps like each count.
            private uint Shots(Entity building)
            {
                byte shots = 0;
                if (Poses.TryGetBuffer(building, out var poses))
                {
                    foreach (var pose in poses)
                    {
                        shots += pose.Shots;
                    }
                }

                return shots;
            }
        }

        [BurstCompile]
        private partial struct PartJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<MachineClock> Clocks;
            [ReadOnly] public ComponentLookup<LocalToWorld> Places;
            public float3 Downwind;

            private void Execute(ref LocalTransform transform, in MachinePart part, in Parent parent)
            {
                if (!Clocks.TryGetComponent(part.Machine, out var clock))
                {
                    return;
                }

                switch (part.Motion)
                {
                    case MachineMotion.Spin:
                    case MachineMotion.Swing:
                    case MachineMotion.Slide:
                    case MachineMotion.Raise:
                    case MachineMotion.Extend:
                        Cycle(ref transform, part, clock);
                        break;
                    case MachineMotion.Downwind:
                        if (Places.TryGetComponent(parent.Value, out var frame))
                        {
                            transform.Rotation = part.FacingDownwind(math.rotate(math.inverse(frame.Rotation), Downwind));
                        }

                        break;
                    case MachineMotion.Point:
                        Point(ref transform, part, parent.Value);
                        break;
                    case MachineMotion.Link:
                        Link(ref transform, part, parent.Value);
                        break;
                    case MachineMotion.Stretch:
                        break;
                }
            }

            private static void Cycle(ref LocalTransform transform, in MachinePart part, in MachineClock clock)
            {
                var cycle = math.radians(part.Speed * clock.Time + part.Phase);
                switch (part.Motion)
                {
                    case MachineMotion.Spin:
                        transform.Rotation = math.mul(part.Rest, quaternion.AxisAngle(part.Axis, cycle));
                        break;
                    case MachineMotion.Swing:
                        var angle = math.radians(part.Offset + part.Amplitude * math.sin(cycle));
                        transform.Rotation = math.mul(part.Rest, quaternion.AxisAngle(part.Axis, angle));
                        break;
                    case MachineMotion.Slide:
                        var travel = part.Offset + part.Amplitude * math.sin(cycle);
                        transform.Position = part.RestPosition + part.Axis * travel;
                        break;
                    case MachineMotion.Raise:
                        var raised = math.radians(part.Amplitude) * part.Unfolded(clock.Ramp);
                        transform.Rotation = math.mul(part.Rest, quaternion.AxisAngle(part.Axis, raised));
                        break;
                    case MachineMotion.Extend:
                        transform.Position = part.RestPosition + part.Axis * (part.Amplitude * part.Unfolded(clock.Ramp));
                        break;
                }
            }

            private void Point(ref LocalTransform transform, in MachinePart part, Entity parent)
            {
                if (Places.TryGetComponent(part.Aim, out var aim) & Places.TryGetComponent(parent, out var frame))
                {
                    transform.Rotation = part.Pointing(math.transform(math.inverse(frame.Value), aim.Position));
                }
            }

            private void Link(ref LocalTransform transform, in MachinePart part, Entity parent)
            {
                var ok = Places.TryGetComponent(part.Follow, out var follow) & Places.TryGetComponent(part.Aim, out var aim)
                    & Places.TryGetComponent(parent, out var frame);
                if (!ok)
                {
                    return;
                }

                var toLocal = math.inverse(frame.Value);
                var start = math.transform(toLocal, follow.Position);
                var direction = math.normalizesafe(math.transform(toLocal, aim.Position) - start, math.up());
                transform.Position = start;
                transform.Rotation = Rotations.FromTo(math.up(), direction);
            }
        }

        /// <summary>
        /// Only stretch parts carry a <see cref="PostTransformMatrix"/> and a <see cref="HiddenBy"/>, which the baker adds
        /// for them. Runs on one thread, since a flat part hides its child meshes too.
        /// </summary>
        [BurstCompile]
        private partial struct StretchJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<MachineClock> Clocks;
            public RenderSwitch Switch;

            private void Execute(Entity entity, ref PostTransformMatrix stretch, in MachinePart part)
            {
                if (part.Motion != MachineMotion.Stretch || !Clocks.TryGetComponent(part.Machine, out var clock))
                {
                    return;
                }

                stretch.Value = part.Stretched(clock.Ramp);
                var flat = part.IsFlat(clock.Ramp);
                if (Switch.IsHidden(entity, HideReason.Flattened) != flat)
                {
                    Switch.SetGroup(entity, HideReason.Flattened, flat);
                }
            }
        }
    }
}
