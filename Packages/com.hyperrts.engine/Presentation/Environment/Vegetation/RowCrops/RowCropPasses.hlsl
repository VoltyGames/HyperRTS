/** HyperRTS/RowCrop vertex passes, shaded like HyperRTS/Foliage and all placing vertices through RowCropInput. */
#ifndef HYPERRTS_ROW_CROP_PASSES_INCLUDED
#define HYPERRTS_ROW_CROP_PASSES_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/RowCrops/RowCropInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/PlantShading.hlsl"

/** Vertex stage of the forward pass. */
ForwardVaryings ForwardVert(Attributes input)
{
    RowCropInstance plant = _Instances[_SlotOffset + input.instanceID];
    WindFrame frame = WindThisFrame();
    float lean = RowCropLean(plant, frame);
    float3 world = RowCropPosition(input, plant, lean, frame);
    float height = input.positionOS.y * plant.scale;
    // The field ripens in the same dry patches as the ground and grass round it.
    half3 shade = PlantTint((half)DryPatch(plant.position.xz), plant.shade) * WindSheen(plant.position, height, frame);
    half4 tint = half4(shade, CanopyLight(height));
    half3 normal = PlantWindNormal(RowCropNormal(input, plant), lean);
    return PlantForwardVaryings(world, plant.position, input.uv, height, normal, tint);
}

/**
 * Hook DisplacedPasses.hlsl calls to place a vertex at the given frame's wind pose; instances are in world space, so
 * the object matrix is unused.
 */
void Displace(Attributes input, WindFrame frame, float4x4 objectToWorld, out float3 positionWS, out half3 normalWS,
    out float2 uv)
{
    RowCropInstance plant = _Instances[_SlotOffset + input.instanceID];
    positionWS = RowCropPosition(input, plant, RowCropLean(plant, frame), frame);
    normalWS = RowCropNormal(input, plant);
    uv = TRANSFORM_TEX(input.uv, _BaseMap);
}

/** Crop cards are two-sided: SSAO and reflections need the side facing the camera. */
#define DISPLACED_FACING_NORMALS
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/DisplacedPasses.hlsl"

#endif
