using System;
using HyperRTS.Presentation.Fog;
using HyperRTS.Presentation.Rendering.Parts;
using Unity.Collections;
using Unity.Entities;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// Lets fallen figures and corpses go once their hold ends: at once out of the camera's view, or fading, the first
/// fallen first, while more than their cap lie on show.
/// </summary>
internal sealed class FallenFigures(EntityManager entities) : IDisposable
{
    /// <summary>The squads' fallen figures, which the scan lists each frame, then the corpses.</summary>
    public NativeList<FallenFigure> Fallen = new(Allocator.Persistent);

    public void AddCorpses(NativeArray<Entity> corpses)
    {
        foreach (var root in corpses)
        {
            var corpse = entities.GetComponentData<Corpse>(root);
            Fallen.Add(new FallenFigure
            {
                Corpse = root, Position = corpse.World.c3.xyz, HeldUntil = corpse.HeldUntil, HideAt = corpse.HideAt,
            });
        }
    }

    public void Retire(CorpseBudget budget, ref RenderSwitch renders, float now)
    {
        var staying = 0;
        foreach (var fallen in Fallen)
        {
            staying += fallen.Staying ? 1 : 0;
        }

        // Only the cap needs the first fallen first.
        if (staying > budget.FallenCap)
        {
            Fallen.Sort();
        }

        for (var i = 0; i < Fallen.Length; i++)
        {
            var fallen = Fallen[i];
            if (fallen.Staying && now >= fallen.HeldUntil)
            {
                var seen = budget.InView(fallen.Position);
                if (!seen || staying > budget.FallenCap)
                {
                    fallen.HideAt = seen ? now + SquadFigures.FadeTime : now;
                    staying--;
                }
            }

            if (!fallen.Staying)
            {
                Apply(fallen, ref renders, now);
            }
        }
    }

    // A figure that hides shows fully again, so a member reinforced into it isn't faded.
    private void Apply(in FallenFigure fallen, ref RenderSwitch renders, float now)
    {
        var reveal = now >= fallen.HideAt ? 1f : (fallen.HideAt - now) / SquadFigures.FadeTime;
        if (fallen.Corpse != Entity.Null)
        {
            ApplyCorpse(fallen, reveal);
            return;
        }

        ref var figure = ref entities.GetBuffer<SquadFigure>(fallen.Squad).ElementAt(fallen.Figure);
        if (figure.State != FigureState.Die)
        {
            return;
        }

        figure.HideAt = fallen.HideAt;
        foreach (var renderer in entities.GetBuffer<FigureRenderer>(fallen.Squad))
        {
            if (renderer.Model == figure.Figure)
            {
                Reveal(renderer.Part, reveal);
            }
        }

        if (now >= fallen.HideAt)
        {
            renders.SetBranch(fallen.Squad, figure.Figure, HideReason.Figure, true);
            figure.State = FigureState.Hidden;
            figure.StateSince = now;
        }
    }

    private void ApplyCorpse(in FallenFigure fallen, float reveal)
    {
        var corpse = entities.GetComponentData<Corpse>(fallen.Corpse);
        if (corpse.HideAt != fallen.HideAt)
        {
            corpse.HideAt = fallen.HideAt;
            entities.SetComponentData(fallen.Corpse, corpse);
        }

        foreach (var copy in entities.GetBuffer<LinkedEntityGroup>(fallen.Corpse, true))
        {
            Reveal(copy.Value, reveal);
        }
    }

    // Parts take the fade's property once the fog first shows them.
    private void Reveal(Entity part, float reveal)
    {
        if (entities.HasComponent<RevealFade>(part))
        {
            entities.SetComponentData(part, new RevealFade { Value = reveal });
        }
    }

    public void Dispose() => Fallen.Dispose();
}
