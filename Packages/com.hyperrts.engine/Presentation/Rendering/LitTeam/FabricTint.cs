using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace HyperRTS.Presentation.Rendering.LitTeam;

/// <summary>
/// HyperRTS/LitTeam's shift of the fabric under the team mask's G on a render entity: x the share its value moves,
/// y the turn of its hue (1 a full circle). Zero leaves it as painted.
/// </summary>
[MaterialProperty("_FabricTint")]
public struct FabricTint : IComponentData
{
    public float2 Value;
}
