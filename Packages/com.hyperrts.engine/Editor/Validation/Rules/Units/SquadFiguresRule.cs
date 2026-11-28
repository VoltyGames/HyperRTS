using HyperRTS.Editor.Validation.Issues;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Simulation.Squads;
using UnityEngine;

namespace HyperRTS.Editor.Validation.Rules.Units;

/// <summary>
/// A squad has a figure for each of its members, each figure shows at most one other model (an upgraded one or an
/// emplaced one, not both), and every figure body and gear renderer lists meshes it can draw.
/// </summary>
public sealed class SquadFiguresRule : AuthoringRule<SquadFiguresAuthoring>
{
    protected override void Check(SquadFiguresAuthoring squad, ValidationIssues issues)
    {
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

            CheckMeshLists(squad, figure.root, issues);
            CheckMeshLists(squad, figure.upgradedRoot, issues);
            CheckMeshLists(squad, figure.emplacedRoot, issues);
        }
    }

    private static void CheckMeshLists(SquadFiguresAuthoring squad, Transform model, ValidationIssues issues)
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
    }
}
