using HyperRTS.Presentation.Overlays;
using HyperRTS.Presentation.Rendering.Silhouettes;
using UnityEngine;
using UnityEngine.UIElements;

namespace HyperRTS.Editor.PlayMode.Staging.Steps;

/// <summary>Hides or shows every UI panel, the unit overlays (markers, health bars, rally lines) and the silhouettes of hidden units, for clean footage.</summary>
internal sealed class CleanStep(bool clean) : StagingStep
{
    public override void Run(StagingRun run)
    {
        foreach (var panel in Object.FindObjectsByType<PanelRenderer>())
        {
            panel.enabled = !clean;
        }

        foreach (var overlays in Object.FindObjectsByType<OverlayRenderer>())
        {
            overlays.enabled = !clean;
        }

        UnitSilhouettes.Hide(clean);
    }
}
