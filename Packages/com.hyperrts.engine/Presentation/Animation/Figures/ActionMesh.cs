using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Mathematics;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The mesh a figure renderer draws while its figure does one action.</summary>
[Serializable]
public struct ActionMesh
{
    public MemberAction action;

    [Tooltip("The part mesh drawn while the figure does the action, such as a tool in the hand or the weapon slung on the back.")]
    public Mesh mesh;

    /// <summary>The bone with the most weight over the mesh's vertices.</summary>
    public readonly int MainBone()
    {
        var indices = new List<Vector4>();
        var weights = new List<Vector4>();
        mesh.GetUVs(BoneAnimatedAuthoring.IndexChannel, indices);
        mesh.GetUVs(BoneAnimatedAuthoring.WeightChannel, weights);
        var sums = new float[PoseSlots.MostBones];
        for (var vertex = 0; vertex < indices.Count; vertex++)
        {
            for (var k = 0; k < 4; k++)
            {
                sums[(int)indices[vertex][k]] += Mathf.Abs(weights[vertex][k]);
            }
        }

        return Array.IndexOf(sums, Mathf.Max(sums));
    }

    /// <summary>The mesh's bounds in its bind pose.</summary>
    public readonly AABB Bounds() => new() { Center = mesh.bounds.center, Extents = mesh.bounds.extents };
}
