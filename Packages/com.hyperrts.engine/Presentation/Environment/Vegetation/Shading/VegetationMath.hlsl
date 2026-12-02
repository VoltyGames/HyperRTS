/**
 * Plant facing and lean shared by wind, trample and the plant shaders, and the dry patches plants and terrain colour
 * by.
 */
#ifndef HYPERRTS_VEGETATION_MATH_INCLUDED
#define HYPERRTS_VEGETATION_MATH_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/GeometricTools.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Hash.hlsl"

/** Turns an offset in plant space to world space: +Z faces the plant's way, +X is its right, +Y up. */
float3 PlantToWorld(float3 v, float2 facing)
{
    float3 forward = float3(facing.x, 0.0, facing.y);
    float3 right = float3(facing.y, 0.0, -facing.x);
    return right * v.x + float3(0.0, v.y, 0.0) + forward * v.z;
}

/** Shears height over by a few degrees: close enough to a turn and keeps the root in place. */
float3 LeanOffset(float3 offset, float2 lean)
{
    float upright = sqrt(saturate(1.0 - dot(lean, lean)));
    return float3(offset.x + lean.x * offset.y, offset.y * upright, offset.z + lean.y * offset.y);
}

/** Turns a point about a line through pivot along a unit axis by angle radians. */
float3 RotateAboutUnitAxis(float3 pivot, float3 position, float3 axis, float angle)
{
    float3 foot = pivot + axis * dot(axis, position - pivot);
    float3 across = position - foot;
    float s, c;
    sincos(angle, s, c);
    return foot + across * c + cross(axis, across) * s;
}

/** Noise cells per metre of the coarse (10 m) and fine (about 4.4 m) octaves of the dry patches. */
static const float PatchCoarseCellsPerMetre = 1.0 / 10.0;
static const float PatchFineCellsPerMetre = 9.0 / 40.0;
/** Share of the fine octave in the blend. */
static const float PatchFineWeight = 0.35;

/** How dry the ground is at a world point, 0 green to 1 dry: the octaves stretched towards the full range. */

float DryPatch(float2 positionXZ)
{
    float coarse = ValueNoise(positionXZ * PatchCoarseCellsPerMetre);
    float fine = ValueNoise(positionXZ * PatchFineCellsPerMetre);
    return saturate((lerp(coarse, fine, PatchFineWeight) - 0.5) * 1.6 + 0.5);
}

#endif
