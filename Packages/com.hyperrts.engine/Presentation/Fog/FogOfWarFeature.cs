using HyperRTS.Presentation.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HyperRTS.Presentation.Fog;

/// <summary>Draws the <see cref="FogOfWarRenderer"/> grid full screen in game cameras while a match shows it.</summary>
public sealed class FogOfWarFeature : ScriptableRendererFeature
{
    private Material _material;
    private FogOfWarPass _pass;

    public override void Create()
    {
        _material = CoreUtils.CreateEngineMaterial(EngineShaders.Get().FogOfWar);
        _pass = new FogOfWarPass(_material);
    }

    // Orthographic cameras are top-down captures such as the minimap, where the fog doesn't draw.
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        var cameraData = renderingData.cameraData;
        if (cameraData.camera.orthographic || cameraData.cameraType != CameraType.Game || !FogOfWarRenderer.Shown)
        {
            return;
        }

        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        _material = null;
        _pass = null;
    }
}
