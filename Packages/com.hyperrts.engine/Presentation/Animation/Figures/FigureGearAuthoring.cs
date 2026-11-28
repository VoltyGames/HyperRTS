using System;
using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;
using Unity.Rendering;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// Changes what a squad figure's renderer draws with the action its figure plays: a tool in the hand, or the weapon
/// slung on the back in place of the one in hand. An action it doesn't list draws nothing.
/// </summary>
[AddComponentMenu(HyperRTSMenu.Look + "Animation/Figure Gear")]
[Icon(HyperRTSIcons.FigureGearAuthoring)]
[HelpURL(HyperRTSDocs.Presentation)]
[DisallowMultipleComponent]
[RequireComponent(typeof(BoneAnimatedAuthoring))]
public class FigureGearAuthoring : AuthoringBehaviour
{
    [Tooltip("The mesh drawn for each action, None for no action; an action not listed draws nothing. Every mesh shares the renderer's one material, and the Mesh Filter's mesh must be one of them.")]
    public List<ActionMesh> gear = [];

    /// <summary>The figure this renderer belongs to, for messages.</summary>
    public string Figure => transform.parent != null ? $"{transform.parent.name}/{name}" : name;

    /// <summary>Why this renderer's gear can't bake, or null when it can.</summary>
    public string Problem()
    {
        if (gear.Count == 0)
        {
            return "lists no gear";
        }

        var missing = gear.FindIndex(entry => entry.mesh == null);
        if (missing >= 0)
        {
            return $"has no mesh for action {gear[missing].action}";
        }

        if (GetComponent<FigureBodyAuthoring>() != null)
        {
            return "is also a Figure Body, which picks its own mesh";
        }

        var renderer = GetComponent<MeshRenderer>();
        if (renderer.sharedMaterials.Length != 1)
        {
            return "needs one material, which every gear mesh shares";
        }

        if (!gear.Exists(entry => entry.mesh == GetComponent<MeshFilter>().sharedMesh))
        {
            return "has a Mesh Filter mesh that is not one of its gear meshes";
        }

        return EntryProblem(renderer);
    }

    private string EntryProblem(MeshRenderer renderer)
    {
        var animated = GetComponent<BoneAnimatedAuthoring>();
        foreach (var entry in gear)
        {
            if (gear.FindAll(other => other.action == entry.action).Count > 1)
            {
                return $"lists action {entry.action} more than once";
            }

            var problem = animated.Problem(entry.mesh, renderer);
            if (problem != null)
            {
                return $"mesh '{entry.mesh.name}' for action {entry.action} {problem}";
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
            throw new InvalidOperationException($"Figure Gear on '{Figure}' {problem}.");
        }
    }

    public class Baker : Baker<FigureGearAuthoring>
    {
        public override void Bake(FigureGearAuthoring authoring)
        {
            var renderer = GetComponent<MeshRenderer>();
            DependsOn(GetComponent<MeshFilter>().sharedMesh);
            DependsOn(renderer.sharedMaterial);
            foreach (var entry in authoring.gear)
            {
                DependsOn(entry.mesh);
            }

            authoring.Check();
            var part = GetEntity(TransformUsageFlags.Dynamic);
            var meshes = new GearMesh[Enum.GetValues<MemberAction>().Length];
            Array.Fill(meshes, new GearMesh { Hidden = true });
            var writer = this.Writer();
            writer.AddBuffer(meshes);
            writer.Add(new GearShown { Action = MemberAction.None });
            // Each mesh joins the scene's render mesh array through a baking-only renderer, whose index the part keeps.
            foreach (var entry in authoring.gear)
            {
                var source = CreateAdditionalEntity(TransformUsageFlags.None, true);
                AddComponent(source, new RenderMeshUnmanaged(entry.mesh, renderer.sharedMaterial));
                AddComponent(source, new MaterialMeshInfo());
                AddComponent(source, new GearMeshSource
                {
                    Part = part, Action = entry.action, Bone = entry.MainBone(), Bounds = entry.Bounds(),
                });
            }
        }
    }
}
