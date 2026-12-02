/** Material properties and accessors for every LitTeam pass, so URP's SRP Batcher sees one layout. */
#ifndef HYPERRTS_LIT_TEAM_INPUT_INCLUDED
#define HYPERRTS_LIT_TEAM_INPUT_INCLUDED
/** URP's LitForwardPass includes LitInput.hlsl itself; its guard keeps this file's declarations the only ones. */
#define UNIVERSAL_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/DetailMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitFeatures.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Macros.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _BaseColor;
half4 _EmissionColor;
/** The owner's colour (rgb) and how much of it applies (a, 0 for neutral). */
float4 _TeamColor;
/** Object-space heights (bottom, top) between which team colour shows. */
float4 _TeamStrip;
/** Rigid VAT clip: start frame, frames, fps (negative plays once), start time. */
float4 _VATClip;
/** Bone clips of the lower and upper body, packed like _VATClip. */
float4 _LowerClip;
float4 _UpperClip;
/** Pose each body half fades out of: frame, next frame, blend, and the time the clip switched. */
float4 _LowerFade;
float4 _UpperFade;
float4 _VATPositions_TexelSize;
/** Seconds a bone clip takes to fade in. */
float _BoneFadeTime;
/** Live pose slot, or below 0 to play the clips. */
float _PoseSlot;
/** Grime amounts: dust, mud, wet, soot, each 0 to 1. */
float4 _Grime;
/** Grime bands in object space: x the unit's ground height, y the mud top and z the dust top above it. */
float4 _GrimeBand;
/** Fabric tint: value share, turn sine, one minus turn cosine. */
float4 _FabricTint;
/** Track lift in metres at stations 0 to 3 and 4 to 7. */
float4 _TrackLift0;
float4 _TrackLift1;
/** Track extent: front z, back z, axle y, wheel radius. */
float4 _TrackSpan;
/** Belt travel in metres. */
float _TrackTravel;
/** 1 drops the object into a crater under it, 0 leaves it. */
float _CraterSink;
/** Metres its body reaches: it drops only to the shallowest ground that far round it. */
float _SinkRadius;
/** Build progress, 0 to 1. */
float _BuildProgress;
/** How much of the unit still shows as it fades into or out of the fog, 1 fully shown. */
float _Reveal;
float _BuildDropHeight;
float _BuildDropSlice;
float _BuildDropFrom;
float4 _ClothHoist;
float4 _ClothAlong;
float4 _ClothSide;
float _ClothAmplitude;
float _ClothWaves;
float _ClothSpeed;
float _DetailTiling;
float _DetailAlbedoStrength;
float _DetailNormalStrength;
float _DetailFadeStart;
float _DetailFadeEnd;
half4 _WeatheringDirtColor;
float _WeatheringStrength;
float _WeatheringBaseHeight;
float _WeatheringStreaks;
float _WeatheringRoofMottle;
/** Interior atlas columns, rows and the cell margin. */
float4 _InteriorAtlas;
half _LightLevel;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
half _MaskSetsSurface;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

/** Declared in every variant, only their use ifdef'd, so the material layout matches across variants. */
#ifdef UNITY_DOTS_INSTANCING_ENABLED

UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)
    UNITY_DOTS_INSTANCED_PROP(float4, _BaseColor)
    UNITY_DOTS_INSTANCED_PROP(float4, _TeamColor)
    UNITY_DOTS_INSTANCED_PROP(float4, _TeamStrip)
    UNITY_DOTS_INSTANCED_PROP(float4, _VATClip)
    UNITY_DOTS_INSTANCED_PROP(float4, _LowerClip)
    UNITY_DOTS_INSTANCED_PROP(float4, _UpperClip)
    UNITY_DOTS_INSTANCED_PROP(float4, _LowerFade)
    UNITY_DOTS_INSTANCED_PROP(float4, _UpperFade)
    UNITY_DOTS_INSTANCED_PROP(float4, _Grime)
    UNITY_DOTS_INSTANCED_PROP(float4, _GrimeBand)
    UNITY_DOTS_INSTANCED_PROP(float4, _FabricTint)
    UNITY_DOTS_INSTANCED_PROP(float4, _TrackLift0)
    UNITY_DOTS_INSTANCED_PROP(float4, _TrackLift1)
    UNITY_DOTS_INSTANCED_PROP(float4, _TrackSpan)
    UNITY_DOTS_INSTANCED_PROP(float , _TrackTravel)
    UNITY_DOTS_INSTANCED_PROP(float , _SinkRadius)
    UNITY_DOTS_INSTANCED_PROP(float , _PoseSlot)
    UNITY_DOTS_INSTANCED_PROP(float , _BuildProgress)
    UNITY_DOTS_INSTANCED_PROP(float , _Reveal)
    UNITY_DOTS_INSTANCED_PROP(float , _LightLevel)
UNITY_DOTS_INSTANCING_END(MaterialPropertyMetadata)

static float4 unity_DOTS_Sampled_BaseColor;
static float4 unity_DOTS_Sampled_TeamColor;
static float4 unity_DOTS_Sampled_TeamStrip;
static float4 unity_DOTS_Sampled_VATClip;
static float4 unity_DOTS_Sampled_LowerClip;
static float4 unity_DOTS_Sampled_UpperClip;
static float4 unity_DOTS_Sampled_LowerFade;
static float4 unity_DOTS_Sampled_UpperFade;
static float4 unity_DOTS_Sampled_Grime;
static float4 unity_DOTS_Sampled_GrimeBand;
static float4 unity_DOTS_Sampled_FabricTint;
static float4 unity_DOTS_Sampled_TrackLift0;
static float4 unity_DOTS_Sampled_TrackLift1;
static float4 unity_DOTS_Sampled_TrackSpan;
static float  unity_DOTS_Sampled_TrackTravel;
static float  unity_DOTS_Sampled_SinkRadius;
static float  unity_DOTS_Sampled_PoseSlot;
static float  unity_DOTS_Sampled_BuildProgress;
static float  unity_DOTS_Sampled_Reveal;
static float  unity_DOTS_Sampled_LightLevel;

void SetupDOTSLitTeamMaterialPropertyCaches()
{
    unity_DOTS_Sampled_BaseColor            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _BaseColor);
    unity_DOTS_Sampled_TeamColor            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _TeamColor);
    unity_DOTS_Sampled_TeamStrip            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _TeamStrip);
    unity_DOTS_Sampled_VATClip              = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _VATClip);
    unity_DOTS_Sampled_LowerClip             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _LowerClip);
    unity_DOTS_Sampled_UpperClip             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _UpperClip);
    unity_DOTS_Sampled_LowerFade             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _LowerFade);
    unity_DOTS_Sampled_UpperFade             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _UpperFade);
    unity_DOTS_Sampled_Grime                = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _Grime);
    unity_DOTS_Sampled_GrimeBand            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _GrimeBand);
    unity_DOTS_Sampled_FabricTint           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _FabricTint);
    unity_DOTS_Sampled_TrackLift0           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _TrackLift0);
    unity_DOTS_Sampled_TrackLift1           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _TrackLift1);
    unity_DOTS_Sampled_TrackSpan            = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float4, _TrackSpan);
    unity_DOTS_Sampled_TrackTravel          = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _TrackTravel);
    unity_DOTS_Sampled_SinkRadius           = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _SinkRadius);
    unity_DOTS_Sampled_PoseSlot             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _PoseSlot);
    unity_DOTS_Sampled_BuildProgress        = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _BuildProgress);
    unity_DOTS_Sampled_Reveal               = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _Reveal);
    unity_DOTS_Sampled_LightLevel             = UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT(float , _LightLevel);
}

#undef UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES
#define UNITY_SETUP_DOTS_MATERIAL_PROPERTY_CACHES() SetupDOTSLitTeamMaterialPropertyCaches()

#define _BaseColor              unity_DOTS_Sampled_BaseColor
#define _TeamColor              unity_DOTS_Sampled_TeamColor
#define _TeamStrip              unity_DOTS_Sampled_TeamStrip
#define _VATClip                unity_DOTS_Sampled_VATClip
#define _LowerClip               unity_DOTS_Sampled_LowerClip
#define _UpperClip               unity_DOTS_Sampled_UpperClip
#define _LowerFade               unity_DOTS_Sampled_LowerFade
#define _UpperFade               unity_DOTS_Sampled_UpperFade
#define _Grime                  unity_DOTS_Sampled_Grime
#define _GrimeBand              unity_DOTS_Sampled_GrimeBand
#define _FabricTint             unity_DOTS_Sampled_FabricTint
#define _TrackLift0             unity_DOTS_Sampled_TrackLift0
#define _TrackLift1             unity_DOTS_Sampled_TrackLift1
#define _TrackSpan              unity_DOTS_Sampled_TrackSpan
#define _TrackTravel            unity_DOTS_Sampled_TrackTravel
#define _SinkRadius             unity_DOTS_Sampled_SinkRadius
#define _PoseSlot               unity_DOTS_Sampled_PoseSlot
#define _BuildProgress          unity_DOTS_Sampled_BuildProgress
#define _Reveal                 unity_DOTS_Sampled_Reveal
#define _LightLevel               unity_DOTS_Sampled_LightLevel

#endif

TEXTURE2D(_EmissionMap);        SAMPLER(sampler_EmissionMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_TeamMask);           SAMPLER(sampler_TeamMask);

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SurfaceMaps.hlsl"

/** Accessors URP's Utils headers declare and build every feature on. */
half4 GetEmissionColor()        { return _EmissionColor; }
half GetSmoothness()            { return _Smoothness; }
half GetMetallic()              { return _Metallic; }
half GetOcclusionStrength()     { return _OcclusionStrength; }
float4 GetBaseMapST()           { return _BaseMap_ST; }
float4 GetBaseMapTexelSize()    { return _BaseMap_TexelSize; }

half4 SampleEmissionMap(float2 uv)      { return SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv); }

/**
 * One mask map: R metallic, G occlusion, A smoothness. With _MaskSetsSurface off the mask gives occlusion alone and
 * metallic and smoothness stay on their sliders.
 */
half4 SampleMetallicGlossMap(float2 uv)
{
    half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
    mask.r = lerp(_Metallic, mask.r, _MaskSetsSurface);
    mask.a = lerp(1.0, mask.a, _MaskSetsSurface);
    return mask;
}

/** Occlusion comes from the mask map; URP's occlusion helper still names this behind a keyword that is never set. */
half4 SampleOcclusionMap(float2 uv)     { return half4(1.0, 1.0, 1.0, 1.0); }

/** There is no specular workflow, but URP's passes still name it behind IsSpecularSetup(), which is always false. */
static const half4 _SpecColor = half4(0.0, 0.0, 0.0, 0.0);
half4 GetSpecColor()                    { return _SpecColor; }
half4 SampleSpecGlossMap(float2 uv)     { return _SpecColor; }

/** The blend mode URP's LitPassFragment reads for glass fog; LitTeam glass is premultiplied. */
static const half _Blend = 1.0;

#include "Packages/com.hyperrts.engine/Presentation/Rendering/LitTeam/LitTeamSurface.hlsl"

#endif
