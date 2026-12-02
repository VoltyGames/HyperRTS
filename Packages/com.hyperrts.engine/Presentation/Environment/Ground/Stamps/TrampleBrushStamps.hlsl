/** The stamp shapes and fragments TrampleBrush.shader draws into the trample, tracks, scar and stain maps. */
#ifndef HYPERRTS_TRAMPLE_BRUSH_STAMPS_INCLUDED
#define HYPERRTS_TRAMPLE_BRUSH_STAMPS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/VegetationMath.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/TrampleGlobals.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/TrampleStamp.cs.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Stamps/ScarShape.hlsl"

StructuredBuffer<TrampleStamp> _TrampleStamps;
/** Index in _TrampleStamps of the first stamp of this draw. */
int _TrampleStampOffset;
/** What the Fade pass subtracts from every channel. */
float4 _TrampleFade;

/** One stamp's quad corner with its per-stamp payload. */
struct StampVaryings
{
    float4 positionCS : SV_POSITION;
    /** Position in the stamp's half sizes: x across, y along its forward, -1 to 1. */
    float2 local : TEXCOORD0;
    /** The stamp's payload; each pass reads its own meaning into it. */
    nointerpolation float4 value : TEXCOORD1;
    nointerpolation float2 forward : TEXCOORD2;
    /** Random per stamp, 0 to 2 pi. */
    nointerpolation float phase : TEXCOORD3;
    /** Rim height in metres of a scar stamp. */
    nointerpolation float rim : TEXCOORD4;
};

/** Clip position of a map uv. The texture's first row is clip y = +1. */
float4 MapClip(float2 uv)
{
    float2 clip = uv * 2.0 - 1.0;
    clip.y = -clip.y;
    return float4(clip, 0.5, 1.0);
}

/** One of the six corners of a stamp's quad, placed over the maps. */
StampVaryings StampVertex(uint vertexID : SV_VertexID, uint instanceID : SV_InstanceID)
{
    static const float2 corners[6] =
    {
        float2(-1.0, -1.0), float2(1.0, -1.0), float2(1.0, 1.0),
        float2(-1.0, -1.0), float2(1.0, 1.0), float2(-1.0, 1.0),
    };
    TrampleStamp stamp = _TrampleStamps[_TrampleStampOffset + instanceID];
    float2 corner = corners[vertexID];
    float2 right = float2(stamp.Forward.y, -stamp.Forward.x);
    float2 world = stamp.Center + right * (corner.x * stamp.HalfSize.x) + stamp.Forward * (corner.y * stamp.HalfSize.y);

    StampVaryings output;
    output.positionCS = MapClip(TrampleUV(world));
    output.local = corner;
    output.value = stamp.Value;
    output.forward = stamp.Forward;
    output.phase = Random(float3(stamp.Center, 0.0)) * TWO_PI;
    output.rim = stamp.Rim;
    return output;
}

/**
 * 1 inside the stamp's shape (round if value.w is above one half, else rectangular), easing to 0 at its edge from
 * inner.
 */
float Footprint(StampVaryings input, float inner)
{
    float2 reach = abs(input.local);
    float edge = input.value.w > 0.5 ? length(input.local) : max(reach.x, reach.y);
    return 1.0 - smoothstep(inner, 1.0, edge);
}

/** Writes the heading into RG, weighted by the footprint. */
half4 TrampleDirectionFragment(StampVaryings input) : SV_Target
{
    float weight = Footprint(input, 0.75) * input.value.z;
    return half4(input.forward * 0.5 + 0.5, 0.0, weight);
}

/** Writes flatten into B and crop damage into A. */
half4 TrampleAmountFragment(StampVaryings input) : SV_Target
{
    float weight = Footprint(input, 0.75);
    return half4(0.0, 0.0, input.value.x * weight, input.value.y * weight);
}

/**
 * Writes the rut into R and the churned soil into G. The rut is a ramp that falls linearly to the tyre's edge, so the
 * reader can place a crisp edge between texels; the churned soil around it stays soft.
 */
half4 TracksFragment(StampVaryings input) : SV_Target
{
    bool round = input.value.w > 0.5;
    float across = round ? length(input.local) : abs(input.local.x);
    float ends = round ? 1.0 : 1.0 - smoothstep(0.9, 1.0, abs(input.local.y));
    float ramp = saturate((1.0 - across) * RUT_RAMP) * ends;
    return half4(input.value.x * ramp, input.value.y * Footprint(input, 0.6), 0.0, 0.0);
}

/**
 * Adds rut depth to R over the stamp's new ground only: consecutive frames' stamps overlap, their new ground never
 * does.
 */
half4 RutDeepenFragment(StampVaryings input) : SV_Target
{
    if (abs(input.local.y) > input.rim)
    {
        discard;
    }

    return half4(input.value.z * saturate((1.0 - abs(input.local.x)) * RUT_RAMP), 0.0, 0.0, 0.0);
}

/** The scar stamp's point at this fragment. */
ScarPoint ScarAt(StampVaryings input)
{
    ScarPoint p;
    p.local = input.local;
    p.bowl = input.value.z;
    p.phase = input.phase;
    return p;
}

/**
 * Writes churn into G, scorch into B and the ground level into A: the bias plus the depth, so Max keeps the deepest. A
 * scar without a bowl is a footprint.
 */
half4 ScarsFragment(StampVaryings input) : SV_Target
{
    // A negative bowl radius is a trench: flat floor, steep sides, open ends so segments join.
    if (input.value.z < 0.0)
    {
        float wall = 1.0 - smoothstep(0.85, 1.0, abs(input.local.x));
        return half4(0.0, input.value.w * wall, 0.0, HYPERRTS_GROUND_LEVEL_BIAS + input.value.x * wall);
    }

    ScarPoint p = ScarAt(input);
    if (input.value.z <= 0.0)
    {
        float burnt = 1.0 - smoothstep(0.85, 1.0, max(abs(input.local.x), abs(input.local.y)) * Ragged(p));
        return half4(0.0, input.value.w * burnt, input.value.y * burnt, 0.0);
    }

    float bowl = BowlDepth(p);
    return half4(0.0, input.value.w * saturate(bowl * 3.0), input.value.y * ScorchShare(p),
        HYPERRTS_GROUND_LEVEL_BIAS + input.value.x * bowl);
}

/** The lip of the same scars in A, drawn with Min so it also buries part of an older bowl under it. */
half4 ScarRimsFragment(StampVaryings input) : SV_Target
{
    if (input.value.z <= 0.0 || input.rim <= 0.0)
    {
        discard;
    }

    float lip = LipHeight(ScarAt(input));
    if (lip <= 0.0)
    {
        discard;
    }

    return half4(0.0, 0.0, 0.0, HYPERRTS_GROUND_LEVEL_BIAS - input.rim * lip);
}

/** How level a building's footprint makes the ground here: 1 inside, easing to 0 over the skirt. */
float FillWeight(StampVaryings input)
{
    float2 offset = input.local * float2(input.value.x + input.value.z, input.value.y + input.value.z);
    return LevelSkirtWeight(offset, input.value.xy, input.value.z);
}

/** Min caps a bowl at the level; the cap rises to the top of the range at the skirt's outer edge. */
half4 FillCapFragment(StampVaryings input) : SV_Target
{
    return half4(0.0, 0.0, 0.0, 1.0 - FillWeight(input) * (1.0 - HYPERRTS_GROUND_LEVEL_BIAS));
}

/** Max raises a rim to the level. */
half4 FillFloorFragment(StampVaryings input) : SV_Target
{
    return half4(0.0, 0.0, 0.0, FillWeight(input) * HYPERRTS_GROUND_LEVEL_BIAS);
}

/** Boat wake into R, brightest along the edges where the bow wave breaks. */
half4 WakeFragment(StampVaryings input) : SV_Target
{
    float across = abs(input.local.x);
    float shape = (1.0 - smoothstep(0.75, 1.0, across)) * (1.0 - smoothstep(0.85, 1.0, abs(input.local.y)));
    float edge = lerp(0.6, 1.0, smoothstep(0.3, 0.8, across));
    float along = lerp(0.5, 1.0, input.local.y * 0.5 + 0.5);
    return half4(input.value.x * shape * edge * along, 0.0, 0.0, 0.0);
}

/** A stain disc with a ragged, soft edge, so overlapping stains build up unevenly. */
half4 StainFragment(StampVaryings input) : SV_Target
{
    float angle = atan2(input.local.y, input.local.x);
    float ragged = 1.0 + 0.12 * sin(4.0 * angle + input.phase) + 0.07 * sin(7.0 * angle - 1.7 * input.phase);
    float cover = 1.0 - smoothstep(0.45, 1.0, length(input.local) * ragged);
    return half4(input.value * cover);
}

/** A full-screen triangle for the fade. */
float4 FadeVertex(uint vertexID : SV_VertexID) : SV_POSITION
{
    return GetFullScreenTriangleVertexPosition(vertexID, 0.5);
}

/** The fade amount to subtract from the maps. */
half4 FadeFragment() : SV_Target
{
    return (half4)_TrampleFade;
}

#endif
