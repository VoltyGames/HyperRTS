// The pixel and surface the terrain's layers and stains work on; roads fill them in too, to take the same stains.
#ifndef HYPERRTS_GROUND_SURFACE_INCLUDED
#define HYPERRTS_GROUND_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct GroundSurface
{
    half3 albedo;
    half3 normalTS;    // terrain tangent space: x east, y north, z along the terrain normal
    half smoothness;
    half occlusion;
    half height;
    half tintStrength;
    half grass;
};

struct GroundPixel
{
    float2 xz;
    float3 positionWS;
    float3 dPdx;
    float3 dPdy;
    half3x3 frame;     // TerrainFrame of the terrain's own normal
    float distance;    // to the camera
    half far;          // the far sample's share of albedo
    half relief;       // share of the layers' normal detail kept at this distance
    half side;         // the side projections' share for triplanar layers
    half2 sideWeights; // x and z projections' split of that share
    float2 rowTurn;    // (cos, sin) that lays u along this pixel's crop rows
};

// URP's SurfaceData for a GroundSurface, so terrain and roads light alike.
SurfaceData GroundSurfaceData(GroundSurface surface)
{
    SurfaceData surfaceData = (SurfaceData)0;
    surfaceData.albedo = surface.albedo;
    surfaceData.smoothness = surface.smoothness;
    surfaceData.normalTS = surface.normalTS;
    surfaceData.occlusion = surface.occlusion;
    surfaceData.alpha = 1.0;
    return surfaceData;
}

#endif
