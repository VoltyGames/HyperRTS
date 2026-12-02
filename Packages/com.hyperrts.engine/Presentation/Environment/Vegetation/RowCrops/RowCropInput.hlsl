/** HyperRTS/RowCrop inputs shared by every pass. */
#ifndef HYPERRTS_ROW_CROP_INPUT_INCLUDED
#define HYPERRTS_ROW_CROP_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wind.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/Trample.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Craters/CraterSink.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/RowCrops/RowCropInstance.cs.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _Cutoff;
    half _Smoothness;
    half _Translucency;
    half _HueVariation;
    float _WindStrength;
    float _WindSpeed;
    float _Flutter;
    half _GroundBlend;
    half _GroundBlendHeight;
    half _CanopyShade;
    half _ScreenOcclusion;
    half _WindSheen;
    float _MipBias;
CBUFFER_END

/** Height of the crop in metres, set per draw from RowCrop.height. */
float _CanopyHeight;

/** The plants of the draw, read from _SlotOffset on by SV_InstanceID. */
StructuredBuffer<RowCropInstance> _Instances;
/** Index in _Instances of the draw's first plant. */
int _SlotOffset;

/** For PlantShading.hlsl: the side in view is lit, bent skyward so a field reads lit from above. */
#define PLANT_TWO_SIDED 1.0
#define PLANT_WRAP 1.0

/** Vertex input of every row crop pass. */
struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    uint instanceID : SV_InstanceID;
};

/** World position of a vertex placed by its plant, leaned and trampled, before wind. */
float3 PlaceRowCrop(Attributes input, RowCropInstance plant)
{
    float3 origin = plant.position;
    float3 world = origin + LeanOffset(PlantToWorld(input.positionOS.xyz * plant.scale, plant.facing), plant.lean);
    return TrampleBend(world, origin, plant.trampleDirection, plant.bend);
}

/** Wind lean of a plant, in Wind.hlsl's plant mode at full scale. */
float RowCropLean(RowCropInstance plant, WindFrame frame)
{
    return PlantWindLean(plant.position, _WindStrength, _WindSpeed, 1.0, frame);
}

/** World position of a placed vertex after wind and sinking into craters. */
float3 SwayRowCrop(float3 placed, RowCropInstance plant, float lean, WindFrame frame)
{
    return SinkIntoCrater(PlantWindPosition(placed, plant.position, lean, _Flutter, 1.0, frame), plant.position);
}

/** Final world position of a vertex. */
float3 RowCropPosition(Attributes input, RowCropInstance plant, float lean, WindFrame frame)
{
    return SwayRowCrop(PlaceRowCrop(input, plant), plant, lean, frame);
}

/** Light left under the field's heads, falling off fast below them so rows show dark gaps between lit tops. */
half CanopyLight(float height)
{
    half depth = (half)saturate(height / _CanopyHeight);
    return lerp(1.0 - _CanopyShade, 1.0, depth * depth);
}

/**
 * Brightness factor from gusts: bent tops show their pale sides, so a gust rolls a lighter band across the field and
 * lulls darken.
 */
half WindSheen(float3 origin, float height, WindFrame frame)
{
    if (_HyperRTSWindDetail < 0.5 || _WindSheen <= 0.0)
    {
        return 1.0;
    }

    half top = (half)saturate(height / _CanopyHeight);
    return 1.0 + _WindSheen * (half)WindGust(origin.xz, frame) * top * top;
}

/** World normal of a vertex. */
half3 RowCropNormal(Attributes input, RowCropInstance plant)
{
    return normalize(PlantToWorld(input.normalOS, plant.facing));
}

#endif
