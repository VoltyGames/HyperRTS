using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.GameEntities;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Simulation.Vision;

/// <summary>Shows this unit or building to hostile players on the minimap as a pulsing ring, through fog of war.</summary>
[AddComponentMenu(HyperRTSMenu.Entity + "Vision/Minimap Beacon")]
[Icon(HyperRTSIcons.MinimapBeaconAuthoring)]
[HelpURL(HyperRTSDocs.Vision)]
[DisallowMultipleComponent]
[RequiresAuthoring(typeof(GameEntityAuthoring), "a Unit or Building")]
public class MinimapBeaconAuthoring : AuthoringBehaviour
{
    public class Baker : Baker<MinimapBeaconAuthoring>
    {
        public override void Bake(MinimapBeaconAuthoring authoring) => this.Writer().Add<MinimapBeacon>();
    }
}
