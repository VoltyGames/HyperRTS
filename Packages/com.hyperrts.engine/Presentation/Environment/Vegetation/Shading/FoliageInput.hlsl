/** HyperRTS/Foliage inputs shared by every pass. */
#ifndef HYPERRTS_FOLIAGE_INPUT_INCLUDED
#define HYPERRTS_FOLIAGE_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wind.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/Trample.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Craters/CraterSink.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Scatter/BurntPlants.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _Cutoff;
    half _Smoothness;
    half _Translucency;
    half _Wrap;
    half _HueVariation;
    float _WindStrength;
    float _WindSpeed;
    float _Flutter;
    float _WindScale;
    float _BranchSway;
    float _CardFlutter;
    float _TreeHeight;
    half _GroundBlend;
    half _GroundBlendHeight;
    half _VertexOcclusion;
    half _ScreenOcclusion;
    /** 0 for no trample, 1 for grass that flattens. */
    float _Trample;
    half _TwoSidedLeaves;
    half _ClusterVariation;
    half _BaseOcclusion;
    half _TipDry;
    float _MipBias;
CBUFFER_END

/** For PlantShading.hlsl: modelled leaves light the side in view; cards and canopies light both sides alike. */
#define PLANT_TWO_SIDED _TwoSidedLeaves
#define PLANT_WRAP _Wrap
#if defined(_GRASS_INSTANCES)
    /** A sward is many small quads, so its point lights are per vertex. */
    #define PLANT_VERTEX_LIGHTS 1
    #include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Grass/GrassInstance.cs.hlsl"

    /** The plants of the draw, read from _SlotOffset on by SV_InstanceID. */
    StructuredBuffer<GrassInstance> _Instances;
    /** Index in _Instances of the draw's first plant. */
    int _SlotOffset;
    /** Tint of a healthy sward. */
    half4 _GrassHealthy;
    /** Tint of a dry sward. */
    half4 _GrassDry;
#endif

/** Bends a world point of a plant by the trample under its root, for materials that trample. */
float3 PlantTrample(float3 world, float3 origin)
{
    if (_Trample < 0.5)
    {
        return world;
    }

    TrampleSample trample = SampleTrample(origin.xz);
    return TrampleBend(world, origin, trample.direction, trample.flatten);
}

/** Vertex input of every foliage pass. */
struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
#if defined(_TREE_WIND)
    float2 uv2 : TEXCOORD2;
    float2 uv3 : TEXCOORD3;
    float2 uv4 : TEXCOORD4;
#endif
    half4 color : COLOR;
    /**
     * Grass reads its instance from the buffer; with Unity's instancing on, the macro below declares the same field.
     */
#if defined(_GRASS_INSTANCES) && !UNITY_ANY_INSTANCING_ENABLED
    uint instanceID : SV_InstanceID;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

#if defined(_GRASS_INSTANCES)
/** The scattered plant a vertex belongs to. */
GrassInstance GrassAt(Attributes input)
{
    return _Instances[_SlotOffset + input.instanceID];
}

/** Unit xz direction a plant faces. */
float2 GrassFacing(GrassInstance grass)
{
    return float2(sin(grass.yaw), cos(grass.yaw));
}
#endif

/**
 * World position of a vertex trampled but before wind, with the plant's root in origin. Tree vertices stay in object
 * space.
 */
float3 PlaceFoliage(Attributes input, float4x4 objectToWorld, out float3 origin)
{
#if defined(_GRASS_INSTANCES)
    GrassInstance grass = GrassAt(input);
    origin = grass.position;
    float3 scaled = input.positionOS.xyz * float3(grass.width, grass.height, grass.width);
    return PlantTrample(origin + LeanOffset(PlantToWorld(scaled, GrassFacing(grass)), grass.lean), origin);
#elif defined(_TREE_WIND)
    origin = objectToWorld._m03_m13_m23;
    return input.positionOS.xyz;
#else
    origin = objectToWorld._m03_m13_m23;
    return PlantTrample(mul(objectToWorld, float4(input.positionOS.xyz, 1.0)).xyz, origin);
#endif
}

/** World normal of a vertex. */
half3 FoliageNormal(Attributes input)
{
#if defined(_GRASS_INSTANCES)
    return normalize(PlantToWorld(input.normalOS, GrassFacing(GrassAt(input))));
#else
    return TransformObjectToWorldNormal(input.normalOS);
#endif
}

/** World position of a placed vertex after wind and sinking into craters. */
float3 SwayFoliage(Attributes input, float4x4 objectToWorld, float3 placed, float3 origin, WindFrame frame)
{
#if defined(_TREE_WIND)
    TreeWindSettings settings = CreateTreeWindSettings(_WindStrength, _WindSpeed, _BranchSway, _CardFlutter, _TreeHeight,
        _WindScale);
    float3 swayed = TreeWindFromMesh(placed, input.uv2, input.uv3, input.uv4, input.color, settings, frame);
    return SinkIntoCrater(mul(objectToWorld, float4(swayed, 1.0)).xyz, origin);
#else
    float3 swayed = PlantWindPosition(placed, origin,
        PlantWindLean(origin, _WindStrength, _WindSpeed, _WindScale, frame), _Flutter, _WindScale, frame);
    return SinkIntoCrater(swayed, origin);
#endif
}

/**
 * Whether ash at the plant's root has burnt the vertex away: a tree sheds its leaf cards one by one, a shrub goes
 * whole.
 */
bool FoliageBurntAway(Attributes input, float3 origin)
{
#if defined(_GRASS_INSTANCES)
    return false;
#else
    #if defined(_TREE_WIND)
    float3 seed = float3(input.uv3.y, input.uv4.xy) + 31.0;
    #else
    float3 seed = float3(origin.x, 31.0, origin.z);
    #endif
    return Random(seed) < BurntShare(origin.xz);
#endif
}

/**
 * Final world position of a vertex, with the plant's root in origin. A burnt-away card collapses onto the root so no
 * pass draws it.
 */
float3 FoliagePosition(Attributes input, WindFrame frame, float4x4 objectToWorld, out float3 origin)
{
    float3 placed = PlaceFoliage(input, objectToWorld, origin);
    float3 swayed = SwayFoliage(input, objectToWorld, placed, origin, frame);
    return FoliageBurntAway(input, origin) ? origin : swayed;
}

#endif
