using System;
using HyperRTS.Presentation.Common;
using HyperRTS.Presentation.Quality;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// The corpses a frame may make, the fallen that may lie on show, the figures waiting for corpses and the camera that
/// orders and sees them.
/// </summary>
internal sealed class CorpseBudget : IDisposable
{
    public NativeList<CorpseHandover> Handovers = new(Allocator.Persistent);
    public NativeList<WaitingFall> Waiting = new(Allocator.Persistent);
    private readonly Plane[] _view = new Plane[6];
    public Camera Camera;
    public float3 CameraPosition;
    public int Left;
    public int FallenCap;

    public void Begin()
    {
        Camera = MainCamera.Find(Camera);
        CameraPosition = Camera == null ? default : (float3)Camera.transform.position;
        if (Camera != null)
        {
            GeometryUtility.CalculateFrustumPlanes(Camera, _view);
        }

        Left = DetailBudget.CorpsesPerFrameAt(PresentationQuality.Current.Effects);
        FallenCap = DetailBudget.FallenAt(PresentationQuality.Current.Effects);
    }

    // Without a camera every figure is as near as any other.
    public float DistanceTo(float3 position) => Camera == null ? 0f : math.distance(CameraPosition, position);

    /// <summary>Whether a figure lying at <paramref name="position"/> may be in the camera's view; none is without a camera.</summary>
    public bool InView(float3 position)
    {
        if (Camera == null)
        {
            return false;
        }

        var lying = new Bounds((Vector3)position + new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
        return GeometryUtility.TestPlanesAABB(_view, lying);
    }

    // Everything fits the budget, so the order doesn't matter.
    public void SortWaiting()
    {
        if (Waiting.Length <= Left)
        {
            return;
        }

        for (var i = 0; i < Waiting.Length; i++)
        {
            var waiting = Waiting[i];
            waiting.Distance = DistanceTo(waiting.Shown.World.c3.xyz);
            Waiting[i] = waiting;
        }

        Waiting.Sort();
    }

    public void SortHandovers()
    {
        for (var i = 0; i < Handovers.Length; i++)
        {
            var handover = Handovers[i];
            handover.Distance = DistanceTo(handover.World.c3.xyz);
            Handovers[i] = handover;
        }

        Handovers.Sort();
    }

    public void Dispose()
    {
        Handovers.Dispose();
        Waiting.Dispose();
    }
}
