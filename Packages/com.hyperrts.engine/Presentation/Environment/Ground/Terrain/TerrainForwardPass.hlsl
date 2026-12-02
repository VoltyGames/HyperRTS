// HyperRTS/Terrain forward pass: the layered ground lit with its trample, stains, craters and wetness (the ground tint
// map's damp hollows, raised by the weather's wetness in Wetness.hlsl).
#ifndef HYPERRTS_TERRAIN_FORWARD_PASS_INCLUDED
#define HYPERRTS_TERRAIN_FORWARD_PASS_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SceneLighting.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundSurface.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainPixel.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainLayers.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Terrain/TerrainMicro.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/Trample.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundStains.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundCrater.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wetness.hlsl"

#define RUT_DEPTH 0.12
#define RUT_DARKENING 0.4
#define SOIL_TINT 0.65
#define FLATTEN_DARKENING 0.06
#define CRATER_RELIEF 0.6       // on top of the dented mesh's slope, so the sun shapes the bowl from the RTS camera
#define CRATER_FULL_DEPTH 0.5
#define CRATER_DARKENING 0.3
#define CRATER_DAMPNESS 0.2
#define CRATER_OCCLUSION 0.35
#define CRATER_PUDDLE 0.6

struct TerrainForwardVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half3 vertexSH : TEXCOORD3;
    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        float4 shadowCoord : TEXCOORD5;
    #endif
};

TerrainForwardVaryings TerrainForwardVertex(TerrainAttributes input)
{
    UNITY_SETUP_INSTANCE_ID(input);
    TerrainInstancing(input);
    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    TerrainForwardVaryings output = (TerrainForwardVaryings)0;
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.uv = input.uv;
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.vertexSH = SampleSHVertex(output.normalWS);

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        output.shadowCoord = GetShadowCoord(position);
    #endif
    return output;
}

// Returns where puddles gather, and the tracks it read, zero without maps.
half ApplyTrample(inout GroundSurface surface, float2 positionXZ, out TrackSample tracks)
{
    tracks = (TrackSample)0;
    UNITY_BRANCH
    if (!HasTrampleMaps())
    {
        return 0.0;
    }

    tracks = ReadTracks(positionXZ);
    half flatten = ReadTrample(positionXZ).flatten;
    half bowl = (half)saturate(max(tracks.crater, 0.0) / CRATER_FULL_DEPTH);
    half3 earth = surface.albedo * half3(0.62, 0.5, 0.4);
    surface.albedo = lerp(surface.albedo, earth, SOIL_TINT * max(tracks.churn, bowl));
    surface.albedo *= (1.0 - RUT_DARKENING * tracks.depth) * (1.0 - FLATTEN_DARKENING * flatten) *
        (1.0 - CRATER_DARKENING * bowl);
    surface.smoothness = saturate(surface.smoothness + CRATER_DAMPNESS * bowl);
    surface.occlusion *= 1.0 - CRATER_OCCLUSION * bowl;

    ApplyScorch(surface, tracks.scorch);

    half2 slope = (half2)(tracks.slope * RUT_DEPTH + tracks.craterSlope * CRATER_RELIEF);
    surface.normalTS = normalize(half3(surface.normalTS.xy + slope, surface.normalTS.z));
    return max(tracks.depth, CRATER_PUDDLE * bowl);
}

// How readily water stands here: broad noise, damp hollows and ruts place whole pools, fine noise only ragged their
// edges. Two unrelated broad scales keep pools off the tile grid. Explicit gradients, as it runs in a branch.
half PuddleCollect(GroundSurface surface, half dampness, half rut, float2 st, float2 dx, float2 dy)
{
    half near = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_LinearRepeat, st, dx, dy).g;
    half wide = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_LinearRepeat, st * 0.41 + 0.37, dx * 0.41, dy * 0.41).g;
    half fine = SAMPLE_TEXTURE2D_GRAD(_NoiseMap, sampler_LinearRepeat, st * 2.7, dx * 2.7, dy * 2.7).b;
    half broad = (near + wide) * 0.5;
    half edge = (fine - 0.5) * 0.3 + (0.5 - surface.height) * 0.3;
    return (broad - 0.5) * 2.0 + dampness * 0.6 + rut * 1.2 + edge;
}

void ApplyWetness(inout GroundSurface surface, half dampness, half rut, float2 positionXZ)
{
    Wet(surface.albedo, surface.smoothness, surface.normalTS, dampness, _WetDarkening, _WetSmoothness);
    float2 st = positionXZ / _PuddleNoiseSize;
    float2 dx = ddx(st);
    float2 dy = ddy(st);

    UNITY_BRANCH
    if (!RainWet())
    {
        return;
    }

    // Grass sheds rain, so it darkens and pools less.
    half shed = lerp(1.0, _GrassWetness, surface.grass);
    // Rain has its own, less glossy wetting: from the camera's pitch a glossy field mirrors the sky and turns grey.
    Wet(surface.albedo, surface.smoothness, surface.normalTS, max(_HyperRTSWetness * shed - dampness, 0.0),
        _RainDarkening, _RainSmoothness);
    half collect = PuddleCollect(surface, dampness, rut, st, dx, dy) * shed;
    half puddles = RainPuddles(surface.albedo, surface.smoothness, surface.normalTS, collect, _PuddleCoverage,
        _PuddleSmoothness);
    surface.occlusion = lerp(surface.occlusion, 1.0, puddles * 0.5);
}

InputData TerrainInputData(TerrainForwardVaryings input, GroundPixel pixel, half3 normalTS)
{
    InputData inputData = GroundInputData(input.positionWS, input.positionCS, pixel.frame, normalTS);

    #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
        inputData.shadowCoord = input.shadowCoord;
    #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        const bool isSurfaceTypeTransparent = false;
        inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS, isSurfaceTypeTransparent,
            inputData.geometricNormalWS);
    #endif

    GIParams giParams = (GIParams)0;
    giParams.vertexSH = input.vertexSH;
    giParams.positionWS = inputData.positionWS;
    giParams.normalWS = inputData.normalWS;
    giParams.viewDirWS = inputData.viewDirectionWS;
    giParams.positionSS = input.positionCS.xy;
    InitializeBakedGI(giParams, inputData.bakedGI, inputData.shadowMask);
    return inputData;
}

void TerrainForwardFragment(TerrainForwardVaryings input, out half4 outColor : SV_Target0
    #ifdef _WRITE_RENDERING_LAYERS
        , out uint outRenderingLayers : SV_Target1
    #endif
    )
{
    ClipHoles(input.uv);
    GroundPixel pixel = GetTerrainPixel(input.uv, input.positionWS, TerrainNormalWS(input.uv, input.normalWS));
    GroundSurface surface = BlendLayers(input.uv, pixel);
    #ifdef TERRAIN_HIGH_DETAIL
        ApplyMicro(surface, pixel);
    #endif
    half dampness = ApplyGroundTint(surface, input.uv, input.positionWS.xz);
    TrackSample tracks;
    half rut = ApplyTrample(surface, input.positionWS.xz, tracks);
    half mud = ApplyStains(surface, pixel, 1.0h);
    ApplyCraterGround(surface, pixel, tracks.crater, tracks.scorch);
    ApplyWetness(surface, dampness, max(rut, mud), input.positionWS.xz);
    InputData inputData = TerrainInputData(input, pixel, surface.normalTS);
    SurfaceData surfaceData = GroundSurfaceData(surface);
    #ifdef _DBUFFER
        const bool isSpecularSetup = false;
        ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData, isSpecularSetup);
    #endif

    half4 color = GroundFragmentPBR(inputData, surfaceData);
    outColor = half4(color.rgb, 1.0);
    #ifdef _WRITE_RENDERING_LAYERS
        outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
}

#endif
