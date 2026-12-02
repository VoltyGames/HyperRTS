/** The terrain's inputs: material properties, layer textures, and what the terrain sets on every draw. */
#ifndef HYPERRTS_TERRAIN_INPUT_INCLUDED
#define HYPERRTS_TERRAIN_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

/**
 * The detail tier, from the material keywords. TERRAIN_HIGH_DETAIL (far sample, micro detail, triplanar slopes) is
 * High and Ultra, TERRAIN_PARALLAX Ultra only.
 */
#if !defined(_TERRAIN_SIMPLE) && !defined(_TERRAIN_NO_FAR)
    #define TERRAIN_HIGH_DETAIL
    #ifndef _TERRAIN_NO_PARALLAX
        #define TERRAIN_PARALLAX
    #endif
#endif

CBUFFER_START(UnityPerMaterial)
    float4 _Control0_TexelSize;
    float _LayerCount;
    float _HeightBlendDepth;
    half _ControlWarp;
    float _ControlWarpSize;
    float _ReliefStart;
    float _ReliefEnd;
    half _FarRelief;
    float _FarTiling;
    float _FarStart;
    float _FarEnd;
    half _FarBlend;
    float _VariationSize;
    half _Variation;
    half _GrassPatches;
    half _WetDarkening;
    half _WetSmoothness;
    half _RainDarkening;
    half _RainSmoothness;
    half _GrassWetness;
    half _PuddleCoverage;
    half _PuddleSmoothness;
    float _PuddleNoiseSize;
    float _MicroTiling;
    half _MicroNormal;
    half _MicroOcclusion;
    half _MicroAlbedo;
    float _MicroStart;
    float _MicroEnd;
    float _TriplanarStart;
    float _TriplanarFull;
    float _ParallaxDepth;
    float _ParallaxEnd;
    #include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/StainProperties.hlsl"
CBUFFER_END

CBUFFER_START(_Terrain)
    /** (1 / width, 1 / height, 1 / (width - 1), 1 / (height - 1)) of the heightmap. */
    float4 _TerrainHeightmapRecipSize;
    /** (scale x, scale y / max height, scale z, 0) of the heightmap. */
    float4 _TerrainHeightmapScale;
    #ifdef SCENESELECTIONPASS
        int _ObjectId;
        int _PassValue;
    #endif
CBUFFER_END

/** One slice per layer: RGB albedo (sRGB), A height (linear, stretched to 0..1 per layer). */
TEXTURE2D_ARRAY(_AlbedoArray);
SAMPLER(sampler_AlbedoArray);
/** One slice per layer: u east, v north, before the layer's rotation. */
TEXTURE2D_ARRAY(_NormalArray);
/** One slice per layer: R occlusion, G smoothness (linear). */
TEXTURE2D_ARRAY(_MaskArray);
/** 16 x 5 floats, point-sampled, one column per layer; see TerrainLayerParams. */
TEXTURE2D(_LayerParams);
/** _Control0 to _Control3 are the alphamaps, four layers' weights each. */
TEXTURE2D(_Control0);
TEXTURE2D(_Control1);
TEXTURE2D(_Control2);
TEXTURE2D(_Control3);
/** Over the whole terrain, linear: RGB tint (0.5 neutral, doubled), A wetness of damp hollows. */
TEXTURE2D(_GroundTintMap);
/** Linear, bilinear: RG crop row direction (x east, y north) as 0..1, (0.5, 0.5) off fields. */
TEXTURE2D(_RowMap);
TEXTURE2D(_NoiseMap);
/** Tileable soil grain, linear: RG normal xy, B occlusion, A albedo variation. */
TEXTURE2D(_MicroMap);
TEXTURE2D(_TerrainHolesTexture);
SAMPLER(sampler_TerrainHolesTexture);

#ifdef UNITY_INSTANCING_ENABLED
    TYPED_TEXTURE2D(float4, _TerrainHeightmapTexture);
    TEXTURE2D(_TerrainNormalmapTexture);
#endif

UNITY_INSTANCING_BUFFER_START(Terrain)
    /** (x base, y base, skip scale, unused) of the instanced heightmap patch. */
    UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
UNITY_INSTANCING_BUFFER_END(Terrain)

struct TerrainAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

/** Instanced draws send flat patches: position, normal and terrain UV come from the heightmap. */
void TerrainInstancing(inout TerrainAttributes input)
{
    #ifdef UNITY_INSTANCING_ENABLED
        float4 patch = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
        float2 coords = (input.positionOS.xy + patch.xy) * patch.z;
        float height = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(coords, 0)));
        input.positionOS.xz = coords * _TerrainHeightmapScale.xz;
        input.positionOS.y = height * _TerrainHeightmapScale.y;
        input.normalOS = _TerrainNormalmapTexture.Load(int3(coords, 0)).rgb * 2.0 - 1.0;
        input.uv = coords * _TerrainHeightmapRecipSize.zw;
    #endif
}

/** Instanced patches read the terrain's normal map per pixel, so shading doesn't change with the patch LOD. */
half3 TerrainNormalWS(float2 uv, half3 vertexNormalWS)
{
    #ifdef UNITY_INSTANCING_ENABLED
        float2 coords = (uv / _TerrainHeightmapRecipSize.zw + 0.5) * _TerrainHeightmapRecipSize.xy;
        half3 normalOS = SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_LinearClamp, coords).rgb * 2.0 - 1.0;
        return TransformObjectToWorldNormal(normalOS);
    #else
        return normalize(vertexNormalWS);
    #endif
}

/** Terrain tangent space as rows: x east, y north, z along the terrain normal. */
half3x3 TerrainFrame(half3 normalWS)
{
    half3 tangentWS = normalize(cross(normalWS, half3(0.0, 0.0, 1.0)));
    return half3x3(tangentWS, cross(tangentWS, normalWS), normalWS);
}

/** Discards pixels over terrain holes. */
void ClipHoles(float2 uv)
{
    #ifdef _ALPHATEST_ON
        // Compressed hole maps store 0 as about 1/2047.
        clip(SAMPLE_TEXTURE2D(_TerrainHolesTexture, sampler_TerrainHolesTexture, uv).r - 0.0005);
    #endif
}

/** Alphamap uv for a terrain uv: texel centres sit on the terrain's edges, like its heightmap samples. */
float2 ControlUV(float2 uv)
{
    return (uv * (_Control0_TexelSize.zw - 1.0) + 0.5) * _Control0_TexelSize.xy;
}

#endif
