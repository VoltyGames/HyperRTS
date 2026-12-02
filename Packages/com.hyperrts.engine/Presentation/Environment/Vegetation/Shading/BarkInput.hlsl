/** HyperRTS/Bark inputs, shared by every pass so the SRP Batcher sees one UnityPerMaterial layout. */
#ifndef HYPERRTS_BARK_INPUT_INCLUDED
#define HYPERRTS_BARK_INPUT_INCLUDED
/** Marks URP's LitInput.hlsl as included, so its declarations don't clash with these. */
#define UNIVERSAL_LIT_INPUT_INCLUDED
/** Every bark pass samples the normal map; URP's Lit pass files read this keyword. */
#define _NORMALMAP

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/DetailMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wind.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Craters/CraterSink.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Scatter/BurntPlants.hlsl"

/** Linear-light colour of a burnt trunk. */
#define BARK_CHAR half3(0.0023, 0.002, 0.0018)
/** Smoothness a fully burnt trunk loses, so it reads matt. */
#define BARK_CHAR_SMOOTHNESS_LOSS 0.6

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _BaseColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
float _WindStrength;
float _WindSpeed;
float _BranchSway;
float _TreeHeight;
float _WindScale;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SurfaceMaps.hlsl"

/** HDRP mask layout: R metallic, G occlusion, A smoothness. */
TEXTURE2D(_MaskMap);    SAMPLER(sampler_MaskMap);

/** A bark vertex swayed by tree wind and sunk into any crater, in object space. */
float3 BarkWindPosition(float3 positionOS, float2 uv2, float2 uv3, float2 uv4, half4 color, WindFrame frame)
{
    TreeWindSettings settings = CreateTreeWindSettings(_WindStrength, _WindSpeed, _BranchSway, 0.0, _TreeHeight, _WindScale);
    return SinkObjectIntoCrater(TreeWindFromMesh(positionOS, uv2, uv3, uv4, color, settings, frame), 0.0);
}

/** Fills the surface from the bark maps; URP's pass files call it by name. */
inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData outSurfaceData)
{
    outSurfaceData = (SurfaceData)0;
    half4 albedo = SampleBaseMap(uv) * GetBaseColor();
    // Ash at the trunk's root, so a tree chars with the ground it stands on.
    half burnt = BurntShare(UNITY_MATRIX_M._m03_m23);
    outSurfaceData.albedo = lerp(albedo.rgb, BARK_CHAR, burnt);
    outSurfaceData.alpha = 1.0;
    outSurfaceData.specular = half3(0.0, 0.0, 0.0);
    outSurfaceData.normalTS = SampleNormal(uv);

    half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
    outSurfaceData.metallic = mask.r * _Metallic;
    outSurfaceData.smoothness = mask.a * _Smoothness;
    outSurfaceData.occlusion = lerp(1.0, mask.g, _OcclusionStrength);
    outSurfaceData.smoothness *= 1.0 - BARK_CHAR_SMOOTHNESS_LOSS * burnt;
}

#endif
