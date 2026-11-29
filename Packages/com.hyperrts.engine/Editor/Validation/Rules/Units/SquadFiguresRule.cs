using System;
using HyperRTS.Editor.Validation.Issues;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Squads;
using UnityEngine;

namespace HyperRTS.Editor.Validation.Rules.Units;

/// <summary>
/// A squad has a figure for each of its members, each figure shows at most one other model (an upgraded one or an
/// emplaced one, not both), and every figure body and gear renderer lists meshes it can draw. Every figure finds its
/// clips in the clip table its renderers share and has meshes and materials the bone shader can play.
/// </summary>
public sealed class SquadFiguresRule : AuthoringRule<SquadFiguresAuthoring>
{
    protected override void Check(SquadFiguresAuthoring squad, ValidationIssues issues)
    {
        try
        {
            squad.CheckClips();
        }
        catch (InvalidOperationException e)
        {
            // The bake throws on a missing clip; report it so the rest of the squad is still checked.
            issues.Error(squad, e.Message);
        }

        var members = squad.TryGetComponent<SquadAuthoring>(out var authoring) ? authoring.members.Count : 0;
        if (members != squad.figures.Count)
        {
            issues.Error(squad, $"{squad.name} lists {squad.figures.Count} figures but has {members} squad members.");
        }

        for (var i = 0; i < squad.figures.Count; i++)
        {
            var figure = squad.figures[i];
            if (figure.HasTwoVariants)
            {
                issues.Error(squad, $"{squad.name} figure {i} has both an upgraded and an emplaced figure; keep one.");
            }

            CheckModel(squad, figure.root, issues);
            CheckModel(squad, figure.upgradedRoot, issues);
            CheckModel(squad, figure.emplacedRoot, issues);
        }
    }

    private static void CheckModel(SquadFiguresAuthoring squad, Transform model, ValidationIssues issues)
    {
        if (model == null)
        {
            return;
        }

        foreach (var body in model.GetComponentsInChildren<FigureBodyAuthoring>(true))
        {
            var problem = body.Problem();
            if (problem != null)
            {
                issues.Error(squad, $"{squad.name} figure body '{body.Figure}' {problem}.");
            }
        }

        foreach (var gear in model.GetComponentsInChildren<FigureGearAuthoring>(true))
        {
            var problem = gear.Problem();
            if (problem != null)
            {
                issues.Error(squad, $"{squad.name} figure gear '{gear.Figure}' {problem}.");
            }
        }

        foreach (var part in SquadFiguresAuthoring.Renderers(model))
        {
            if (!part.TryGetComponent<MeshFilter>(out var filter) || !part.TryGetComponent<MeshRenderer>(out var renderer))
            {
                issues.Error(squad, $"{squad.name} figure {model.name} part {part.name} has no mesh and renderer.");
                continue;
            }

            var problem = part.Problem(filter.sharedMesh, renderer);
            if (problem != null)
            {
                issues.Error(squad, $"{squad.name} figure {model.name} part {part.name} {problem}.");
            }
        }
    }
}
