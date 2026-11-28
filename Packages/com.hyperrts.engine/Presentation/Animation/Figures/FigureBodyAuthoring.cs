using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Presentation.Rendering.LitTeam;
using HyperRTS.Simulation.Common.Authoring;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// Marks a squad figure's body renderer: it draws one of its meshes, picked per figure at spawn, and takes the
/// figure's fabric tint and dust. Weapons and other gear keep their own look.
/// </summary>
[AddComponentMenu(HyperRTSMenu.Look + "Animation/Figure Body")]
[Icon(HyperRTSIcons.FigureBodyAuthoring)]
[HelpURL(HyperRTSDocs.Presentation)]
[DisallowMultipleComponent]
[RequireComponent(typeof(BoneAnimatedAuthoring))]
public class FigureBodyAuthoring : AuthoringBehaviour
{
    [Tooltip("The bodies this renderer may draw, from the same bone kit. Figures of a squad draw different ones while the list allows. The Mesh Filter's mesh must be one of them.")]
    public List<Mesh> meshes = [];

    [Tooltip("Metres above the feet where the body's dust ends.")]
    [Unit("m")]
    [Min(0.1f)]
    public float dustHeight = 0.9f;

    /// <summary>The figure this body belongs to, for messages.</summary>
    public string Figure => transform.parent != null ? $"{transform.parent.name}/{name}" : name;

    /// <summary>Why this body can't bake, or null when it can.</summary>
    public string Problem()
    {
        if (meshes.Count == 0)
        {
            return "lists no meshes";
        }

        var renderer = GetComponent<MeshRenderer>();
        if (renderer.sharedMaterials.Length != 1)
        {
            return "needs one material, which every mesh it draws shares";
        }

        if (!meshes.Contains(GetComponent<MeshFilter>().sharedMesh))
        {
            return "has a Mesh Filter mesh that is not one of its meshes";
        }

        var animated = GetComponent<BoneAnimatedAuthoring>();
        foreach (var mesh in meshes)
        {
            if (mesh == null)
            {
                return "has an empty mesh slot";
            }

            var problem = animated.Problem(mesh, renderer);
            if (problem != null)
            {
                return $"mesh '{mesh.name}' {problem}";
            }
        }

        return null;
    }

    /// <summary>Fails, naming the figure, when <see cref="Problem"/> finds one.</summary>
    public void Check()
    {
        var problem = Problem();
        if (problem != null)
        {
            throw new InvalidOperationException($"Figure Body on '{Figure}' {problem}.");
        }
    }

    // The grime band in the meshes' object space: the ground at the bind pose's feet.
    private float4 Band()
    {
        var feet = meshes[0].bounds.min.y;
        var top = dustHeight / transform.lossyScale.y;
        return new float4(feet, top, top, 0f);
    }

    public class Baker : Baker<FigureBodyAuthoring>
    {
        public override void Bake(FigureBodyAuthoring authoring)
        {
            var renderer = GetComponent<MeshRenderer>();
            DependsOn(GetComponent<MeshFilter>().sharedMesh);
            DependsOn(renderer.sharedMaterial);
            foreach (var mesh in authoring.meshes)
            {
                DependsOn(mesh);
            }

            authoring.Check();
            var body = GetEntity(TransformUsageFlags.Dynamic);
            var writer = this.Writer();
            writer.AddBuffer(new BodyMesh[authoring.meshes.Count]);
            writer.Add(new FabricTint());
            writer.Add(new GrimeLevels());
            writer.Add(new GrimeBand { Value = authoring.Band() });
            // Each mesh joins the scene's render mesh array through a baking-only renderer, whose index the body keeps.
            for (var i = 0; i < authoring.meshes.Count; i++)
            {
                var source = CreateAdditionalEntity(TransformUsageFlags.None, true);
                AddComponent(source, new RenderMeshUnmanaged(authoring.meshes[i], renderer.sharedMaterial));
                AddComponent(source, new MaterialMeshInfo());
                AddComponent(source, new BodyMeshSource { Body = body, Index = i });
            }
        }
    }
}
