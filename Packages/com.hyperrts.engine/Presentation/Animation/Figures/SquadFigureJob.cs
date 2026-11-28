using HyperRTS.Presentation.Animation.Clips;
using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Combat.Deploy;
using HyperRTS.Simulation.Combat.Weapons;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures
{
    /// <summary>Plays each squad's figures: swaps models, picks clips for motion, posture and fire, and queues hides.</summary>
    [BurstCompile]
    internal partial struct SquadFigureJob : IJobEntity
    {
        public float Now;
        public float DeltaTime;
        public SquadRules Rules;
        [ReadOnly] public BufferLookup<WeaponPose> Poses;
        [ReadOnly] public ComponentLookup<Deployable> Deployables;
        [ReadOnly] public ComponentLookup<LocalToWorld> Places;

        // Each squad writes only itself: its figures' clip changes, which their parts pull, and the hides it queues.
        public NativeQueue<FigureHide>.ParallelWriter Hides;

        private void Execute(Entity entity, ref SquadFigures squad, DynamicBuffer<SquadFigure> figures,
            in DynamicBuffer<SquadMember> members, in LocalToWorld place, in Suppression suppression)
        {
            var hasPoses = Poses.TryGetBuffer(entity, out var poses);
            var count = math.min(figures.Length, members.Length);
            var crewing = Deployable.IsEmplaced(Deployables, entity);
            ShowDeployedModel(entity, ref squad, crewing);
            for (var i = 0; i < count; i++)
            {
                var member = members[i];
                var figure = figures[i];
                figure.ClearEdit();
                if (member.Alive && figure.NeedsOtherModel(member, crewing))
                {
                    figure.SwapModel();
                }

                if (figure.State == FigureState.Unset && figure.HasOtherModel)
                {
                    Hides.Enqueue(new FigureHide { Root = entity, Branch = figure.Other.Model.Figure, Hide = true });
                }

                var shots = hasPoses && member.Weapon < poses.Length ? poses[member.Weapon].Shots : (byte)0;
                var moving = FigureState.Idle;
                var activity = default(FigureActivity);
                if (member.Alive)
                {
                    figure.Observe(place.Position + new float3(figure.Offset.x, 0f, figure.Offset.y), shots, DeltaTime);
                    squad.AlertUntil = figure.Fights(suppression.Value) ? Now + figure.Clips.Value.AlertTime : squad.AlertUntil;
                    activity = Observe(ref figure, member, squad, suppression.Value, out moving);
                }

                var next = figure.Next(member.Alive, moving);
                Animate(entity, ref figure, next, member, activity);

                figures[i] = figure;
            }
        }

        private FigureActivity Observe(ref SquadFigure figure, in SquadMember member, in SquadFigures squad,
            float suppression, out FigureState moving)
        {
            var hold = figure.Clips.Value.FireHold(member.Posture);
            var firing = figure.Shots.Within(hold);
            moving = squad.Moving(figure.Speed, figure.State, Now - figure.StateSince);
            var action = Working(member, moving, firing);
            // A walking figure would slide through a clip played in place.
            var react = figure.State == FigureState.Idle && moving == FigureState.Idle && action == MemberAction.None;
            figure.OneShot.Watch(ref figure.Clips.Value, member, figure.Posture, suppression, react, Now);
            var covered = member.Cover != CoverKind.None && member.Posture == Posture.Crouch;
            var idle = squad.IdleFor(suppression, Rules, Now);
            return new FigureActivity(firing, action, covered, suppression > 0f, idle);
        }

        private void Animate(Entity root, ref SquadFigure figure, FigureState next, in SquadMember member,
            in FigureActivity activity)
        {
            if (next != figure.State)
            {
                Show(root, ref figure, next, member, activity);
            }
            else if (next != FigureState.Die && next != FigureState.Hidden)
            {
                Pose(ref figure, next, member.Posture, activity);
            }

            if (next is FigureState.Walk or FigureState.Run && figure.Retune(Now))
            {
                figure.MarkRetimed();
            }
        }

        // The model shows from the start of deploying until packing up; hiding it is a no-op on a squad that has none.
        private void ShowDeployedModel(Entity root, ref SquadFigures squad, bool deployed)
        {
            if (squad.DeployedModel == Entity.Null || squad.ModelHidden == !deployed)
            {
                return;
            }

            squad.ModelHidden = !deployed;
            Hides.Enqueue(new FigureHide { Root = root, Branch = squad.DeployedModel, Hide = squad.ModelHidden });
        }

        private void Show(Entity root, ref SquadFigure figure, FigureState next, in SquadMember member,
            in FigureActivity activity)
        {
            var hidden = next == FigureState.Hidden;
            Hides.Enqueue(new FigureHide { Root = root, Branch = figure.Figure, Hide = hidden });
            figure.State = next;
            figure.StateSince = Now;
            if (hidden)
            {
                return;
            }

            if (next == FigureState.Die)
            {
                figure.HideAt = float.PositiveInfinity;
                Fall(ref figure, DieClip(figure, member));
                return;
            }

            Pose(ref figure, next, member.Posture, activity);
        }

        // A standing member at its place on a site works unless it is firing.
        private static MemberAction Working(in SquadMember member, FigureState moving, bool firing)
        {
            var standing = member.Posture == Posture.Stand && moving == FigureState.Idle;
            return standing && !firing ? member.Action : MemberAction.None;
        }

        private ClipRange DieClip(in SquadFigure figure, in SquadMember member)
        {
            var direction = member.BlastDirection;
            return figure.Clips.Value.Fall(member.Posture, member.Death, new float3(direction.x, 0f, direction.y),
                Places[figure.Figure].Value);
        }

        // The legs follow motion and posture; the upper body fires over them or keeps their clip, in step with them.
        // A shot while the fire clip still plays lets it run on, since a restart would fade from the clip's own pose.
        private void Pose(ref SquadFigure figure, FigureState moving, Posture posture, in FigureActivity activity)
        {
            figure.Posture = posture;
            figure.Firing = activity.Firing;
            figure.Action = activity.Action;
            var once = figure.OneShot.Plays(Now);
            var phase = Pick(ref figure, moving, activity, once, out var lower, out var upper);
            var lowerChanged = !figure.Lower.SameAs(lower);
            if (lowerChanged)
            {
                figure.Lower = lower;
                figure.LowerRate = once ? 1f : figure.RateFor(lower);
                figure.LowerStart = figure.StartTime(lower, Now, figure.LowerRate, phase);
            }

            var sameUpper = figure.Upper.SameAs(upper);
            var fireRuns = sameUpper && Now < figure.UpperStart + upper.FrameCount / upper.Fps;
            var refire = figure.Shot && activity.Firing && !once && !upper.Loop && !fireRuns;
            var upperChanged = !sameUpper || refire;
            if (!lowerChanged && !upperChanged)
            {
                return;
            }

            figure.Upper = upper;
            var upperStart = figure.LowerStart;
            var upperRate = figure.LowerRate;
            if (!upper.SameAs(lower))
            {
                upperRate = 1f;
                upperStart = figure.StartTime(upper, Now, upperRate, figure.Phase);
            }

            figure.MarkPlayed(lowerChanged, upperChanged, upperStart, upperRate);
        }

        // A clip played once covers the whole body, then an action, then cover while it holds fire. Returns the loop
        // phase the legs' clip starts at: the figure's own, or its idle pick's.
        private float Pick(ref SquadFigure figure, FigureState moving, in FigureActivity activity, bool once,
            out ClipRange lower, out ClipRange upper)
        {
            ref var clips = ref figure.Clips.Value;
            var phase = figure.Phase;
            if (once)
            {
                lower = upper = figure.OneShot.Clip;
            }
            else if (activity.Action != MemberAction.None)
            {
                lower = upper = clips.Action(activity.Action);
            }
            else if (activity.Covered && !activity.Firing && moving == FigureState.Idle)
            {
                lower = upper = activity.UnderFire ? clips.CoverPeek : Idle(ref figure, FigureClips.CoverList, out phase);
            }
            else
            {
                lower = moving == FigureState.Idle
                    ? Idle(ref figure, FigureClips.IdleList(figure.Posture, activity.Idle), out phase)
                    : clips.Stride(figure.Posture, moving);
                upper = clips.Upper(figure.Posture, lower, activity.Firing);
            }

            return phase;
        }

        private ClipRange Idle(ref SquadFigure figure, int list, out float phase)
        {
            var clip = figure.Idle.Choose(ref figure.Clips.Value, list, figure.Look.Seed, Now);
            phase = figure.Idle.Phase;
            return clip;
        }

        private void Fall(ref SquadFigure figure, in ClipRange clip)
        {
            figure.Lower = clip;
            figure.Upper = clip;
            figure.LowerStart = Now;
            figure.LowerRate = 1f;
            figure.MarkPlayed(true, true, Now, 1f);
        }
    }
}
