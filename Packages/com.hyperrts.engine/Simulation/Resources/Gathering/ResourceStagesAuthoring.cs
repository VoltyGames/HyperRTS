using System;
using System.Collections.Generic;
using HyperRTS.Simulation.Common.Authoring;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Simulation.Resources.Gathering;

/// <summary>
/// Swaps between child models as a resource node or an income reserve empties (a full pile, then smaller ones),
/// and back up as it regrows or is refilled.
/// </summary>
[AddComponentMenu(HyperRTSMenu.Entity + "Resources/Resource Stages")]
[Icon(HyperRTSIcons.ResourceStagesAuthoring)]
[HelpURL(HyperRTSDocs.Resources)]
[DisallowMultipleComponent]
public class ResourceStagesAuthoring : AuthoringBehaviour
{
    [Tooltip("From full to nearly spent, by a resource node's amount or a resource income's reserve. Each shows while the remaining share is at or below its threshold; the first should be 1.")]
    public List<Stage> stages = [];

    [Serializable]
    public class Stage
    {
        [Tooltip("Shown while the remaining amount is at or below this share of the starting amount or reserve capacity.")]
        [Range(0f, 1f)]
        public float below = 1f;

        [Tooltip("Child object holding this stage's model.")]
        public GameObject visual;
    }

    public class Baker : Baker<ResourceStagesAuthoring>
    {
        public override void Bake(ResourceStagesAuthoring authoring)
        {
            var stages = new List<ResourceStage>();
            foreach (var stage in authoring.stages)
            {
                stages.Add(new ResourceStage
                {
                    Below = stage.below,
                    Visual = GetEntity(stage.visual, TransformUsageFlags.Dynamic),
                });
            }

            var writer = this.Writer();
            writer.AddBuffer(stages);
            writer.Add(new ShownResourceStage { Index = -1 });
        }
    }
}
