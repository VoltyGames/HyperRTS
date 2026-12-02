/** The pixel and surface the terrain's layers and stains work on; roads fill them in too, to take the same stains. */
#ifndef HYPERRTS_GROUND_SURFACE_INCLUDED
#define HYPERRTS_GROUND_SURFACE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

/** What lighting needs of a ground point. */
struct GroundSurface
{
    half3 albedo;
    /** Terrain tangent space: x east, y north, z along the terrain normal. */
    half3 normalTS;
    half smoothness;
    half occlusion;
    half height;
    half tintStrength;
    half grass;
};

/** A ground point being shaded, with its derivatives and distance-dependent blend shares. */
struct GroundPixel
{
    float2 xz;
    float3 positionWS;
    float3 dPdx;
    float3 dPdy;
    /** TerrainFrame of the terrain's own normal. */
    half3x3 frame;
    /** Metres to the camera. */
    float distance;
    /** The far sample's share of albedo. */
    half far;
    /** Share of the layers' normal detail kept at this distance. */
    half relief;
    /** The side projections' share for triplanar layers. */
    half side;
    /** The x and z projections' split of that share. */
    half2 sideWeights;
    /** (cos, sin) that lays u along this pixel's crop rows. */
    float2 rowTurn;
};

/** URP's SurfaceData for a GroundSurface, so terrain and roads light alike. */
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
