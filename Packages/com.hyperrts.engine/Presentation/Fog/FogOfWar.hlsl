/** Fog of war from FogOfWarRenderer's globals, for the full-screen pass and transparents. Needs URP Core.hlsl first. */
#ifndef HYPERRTS_FOG_OF_WAR_INCLUDED
#define HYPERRTS_FOG_OF_WAR_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Filtering.hlsl"

TEXTURE2D(_HyperRTSFogOfWar);
SAMPLER(sampler_HyperRTSFogOfWar);
/** The fogged area in world metres: x min x, y min z, z size x, w size z. */
float4 _HyperRTSFogOfWarRect;
/** The fog colour; a is 0 when no fog is shown. */
half4 _HyperRTSFogOfWarColor;
/** x: opacity beyond the map, y: metres it fades in over, zw: one cell in uv. */
float4 _HyperRTSFogOfWarBorder;
/** How much colour the fog drains, 0 to 1. */
float _HyperRTSFogOfWarDesaturation;

/** The grid's opacity through core's cubic B-spline filter, so its cell steps read as smooth curves. */
half FogOfWarOpacity(float2 uv)
{
    float2 cell = _HyperRTSFogOfWarBorder.zw;
    float4 texelSize = float4(1.0 / cell, cell);
    return SampleTexture2DBicubic(TEXTURE2D_ARGS(_HyperRTSFogOfWar, sampler_HyperRTSFogOfWar), saturate(uv), texelSize,
        float2(1.0, 1.0), 0).r;
}

/** Fog colour (rgb) and amount (a) over a world point. */
half4 FogOfWarAt(float3 positionWS)
{
    if (_HyperRTSFogOfWarColor.a <= 0.0)
    {
        return half4(0.0, 0.0, 0.0, 0.0);
    }

    float2 uv = (positionWS.xz - _HyperRTSFogOfWarRect.xy) / _HyperRTSFogOfWarRect.zw;
    half opacity = FogOfWarOpacity(uv);

    // Scenery past the playable edge stays dim whatever the grid says.
    float2 outside = max(_HyperRTSFogOfWarRect.xy - positionWS.xz, positionWS.xz - (_HyperRTSFogOfWarRect.xy + _HyperRTSFogOfWarRect.zw));
    opacity = max(opacity, _HyperRTSFogOfWarBorder.x * saturate(max(outside.x, outside.y) / _HyperRTSFogOfWarBorder.y));
    return half4(_HyperRTSFogOfWarColor.rgb, opacity * _HyperRTSFogOfWarColor.a);
}

/** A lit colour under fog from FogOfWarAt: drained of colour, then darkened toward the fog colour. */
half3 ApplyFogOfWar(half3 color, half4 fog)
{
    half grey = Luminance(color);
    half3 muted = lerp(color, grey.xxx, saturate(fog.a * 2.0) * _HyperRTSFogOfWarDesaturation);
    return lerp(muted, fog.rgb, fog.a);
}

#endif
