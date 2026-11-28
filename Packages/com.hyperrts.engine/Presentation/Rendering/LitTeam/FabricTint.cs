using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace HyperRTS.Presentation.Rendering.LitTeam;

/// <summary>
/// HyperRTS/LitTeam's shift of the fabric under the team mask's G on a render entity: x the share its value moves,
/// y and z the sine and one minus the cosine of its hue turn, so the shader needs no trig. Zero leaves it as painted.
/// </summary>
[MaterialProperty("_FabricTint")]
public struct FabricTint : IComponentData
{
    public float4 Value;

    /// <summary>Moves the value by <paramref name="share"/> and turns the hue by <paramref name="turn"/> of a full circle.</summary>
    public static FabricTint Create(float share, float turn)
    {
        math.sincos(turn * 2f * math.PI, out var sin, out var cos);
        return new FabricTint { Value = new float4(share, sin, 1f - cos, 0f) };
    }
}
