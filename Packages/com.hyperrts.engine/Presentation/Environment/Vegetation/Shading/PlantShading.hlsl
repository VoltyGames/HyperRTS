/**
 * Shading shared by HyperRTS/Foliage and HyperRTS/RowCrop: wrapped sun, light through the leaf, sheen and point lights
 * on a textured plant whose root fades into the ground. Include after the shader's input file, which declares the
 * material properties, PLANT_WRAP (1 foliage lighting down to 0 opaque solid), PLANT_TWO_SIDED (0 both sides lit alike,
 * 1 side in view lit, bent skyward) and PLANT_VERTEX_LIGHTS (point and spot lights per vertex instead of per pixel).
 */
#ifndef HYPERRTS_PLANT_SHADING_INCLUDED
#define HYPERRTS_PLANT_SHADING_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SceneLighting.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/RenderingLayersTarget.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/VegetationMath.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/Wetness.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/WorldRect.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/GroundColor.hlsl"

/** Darkening of leaves and stems at full rain. */
#define PLANT_RAIN_DARKENING 0.22
/** Light through a leaf takes its colour twice, so it reads saturated yellow-green. */
#define PLANT_TRANSMISSION_GAIN 2.5
/** Share of transmission that still glows where the plant's own shadow falls. */
#define PLANT_SHADOWED_TRANSMISSION 0.3
/** A waxy leaf's reflectance head on. */
#define PLANT_LEAF_F0 0.04

/** Vertex output of the forward pass. */
struct ForwardVaryings
{
    float4 positionCS : SV_POSITION;
    /** xy albedo UV, z height up the plant, 0 at the root, in _GroundBlendHeight units. */
    float3 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    /** rgb per-plant shade, a canopy occlusion. */
    half4 tint : TEXCOORD3;
    /** rgb ground colour over the texture's mean brightness, a root blend. */
    half4 ground : TEXCOORD4;
    #if defined(PLANT_VERTEX_LIGHTS)
        /** Point and spot light summed per vertex. */
        half3 vertexLight : TEXCOORD5;
    #endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

/** Wrapped light on the facing side plus light through the leaf toward the eye; the root wraps and passes none. */
half PlantDiffuse(half3 normal, half3 toLight, half3 view, half canopy, half root)
{
    half wrapping = 0.5 * (1.0 - root) * PLANT_WRAP;
    half wrap = saturate((dot(normal, toLight) + wrapping) / (1.0 + wrapping));
    half through = pow(saturate(dot(-toLight, view)), 4.0) * _Translucency * canopy * (1.0 - root) * PLANT_WRAP;
    return wrap * canopy + through;
}

/**
 * Sunlight through the leaf to its side away from the sun whatever the view, so a crown's far side glows from above.
 */
half PlantTransmission(half3 normal, half3 toLight, half canopy, half root, half shadow)
{
    half through = saturate(-dot(normal, toLight)) * _Translucency * canopy * (1.0 - root) * PLANT_WRAP;
    return through * lerp(PLANT_SHADOWED_TRANSMISSION, 1.0, shadow);
}

/** Normalised Blinn-Phong with Schlick's Fresnel: a soft waxy sheen that brightens toward grazing views. */
half PlantSheen(half3 normal, half3 toLight, half3 view)
{
    half3 halfway = normalize(toLight + view);
    half power = exp2(_Smoothness * 10.0 + 1.0);
    half fresnel = PLANT_LEAF_F0 + (1.0 - PLANT_LEAF_F0) * pow(1.0 - saturate(dot(halfway, view)), 5.0);
    half lobe = (power + 8.0) / 25.13 * pow(saturate(dot(normal, halfway)), power);
    return lobe * fresnel * saturate(dot(normal, toLight));
}

/**
 * Point and spot light at a vertex, for ground cover whose small blades and costly cutout overdraw make per-pixel
 * lights too dear.
 */
half3 PlantVertexLights(float3 positionWS, half3 normalWS)
{
    half3 lighting = half3(0.0, 0.0, 0.0);
    #if defined(_ADDITIONAL_LIGHTS)
        float2 screenUV = ComputeNormalizedDeviceCoordinates(positionWS, GetWorldToHClipMatrix());
        InputData inputData = LightLoopInput(positionWS, screenUV);
        half3 view = GetWorldSpaceNormalizeViewDir(positionWS);
        half3 normal = normalize(normalWS);
        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, positionWS);
            // The side in view is only known per pixel, so both sides light alike.
            half3 facing = dot(normal, light.direction) >= 0.0 ? normal : -normal;
            half diffuse = PlantDiffuse(facing, light.direction, view, 1.0, 0.0);
            lighting += light.color * (light.distanceAttenuation * diffuse);
        LIGHT_LOOP_END
    #endif
    return lighting;
}

/** Normal to light with: two-sided plants light the side in view, bent skyward; the rest light both sides alike. */
half3 PlantNormal(half3 normalWS, bool front, half root)
{
    bool back = !front && PLANT_TWO_SIDED >= 0.5;
    half side = back ? -1.0 : 1.0;
    half skyward = max(root, PLANT_TWO_SIDED * 0.5);
    return normalize(lerp(normalize(normalWS) * side, half3(0.0, 1.0, 0.0), skyward));
}

/** Unshadowed point and spot lights, so fires and explosion flashes light the plants round them. */
half3 PlantAdditionalLights(ForwardVaryings input, half3 normal, half3 view, half root)
{
    half3 lighting = half3(0.0, 0.0, 0.0);
    #if defined(PLANT_VERTEX_LIGHTS)
        lighting = input.vertexLight * input.tint.a;
    #elif defined(_ADDITIONAL_LIGHTS)
        InputData inputData = LightLoopInput(input.positionWS, GetNormalizedScreenSpaceUV(input.positionCS));
        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, input.positionWS);
            half diffuse = PlantDiffuse(normal, light.direction, view, input.tint.a, root);
            lighting += light.color * (light.distanceAttenuation * diffuse);
        LIGHT_LOOP_END
    #endif
    return lighting;
}

/**
 * Wrapped sun, transmission and sheen, all dimmed by the canopy occlusion; the root gets plain up-facing light. Every
 * term carries the 1/PI URP Lit's diffuse and specular do, so plants match it once pre-exposed.
 */
URP_LIGHT_ACCUM3 PlantLight(half3 albedo, ForwardVaryings input, half3 normal, half root)
{
    half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
    Light sun = SunLight(input.positionWS, input.normalWS);
    // Shadow and cookie only: culling attenuation isn't set for indirect draws.
    half3 direct = sun.color * sun.shadowAttenuation;
    half canopy = input.tint.a;

    // Screen AO reads dense blades as a crevice the canopy term already darkens, so each material takes only its share.
    half occlusion = canopy;
    #if defined(_SCREEN_SPACE_OCCLUSION)
        const bool isSurfaceTypeTransparent = false;
        half screen = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS), isSurfaceTypeTransparent).indirectAmbientOcclusion;
        occlusion *= lerp(1.0, screen, _ScreenOcclusion);
    #endif

    half3 lit = direct * PlantDiffuse(normal, sun.direction, view, canopy, root);
    lit += PlantAdditionalLights(input, normal, view, root);
    half3 ambient = SurfaceCacheAmbient(input.positionWS, normal, view, input.positionCS.xy) * occlusion;
    half through = PlantTransmission(normal, sun.direction, canopy, root, sun.shadowAttenuation);
    half3 transmitted = sun.color * (albedo * PLANT_TRANSMISSION_GAIN * through);
    half3 sheen = direct * (PlantSheen(normal, sun.direction, view) * canopy * (1.0 - root) * PLANT_WRAP);
    URP_LIGHT_ACCUM3 lambert = albedo * INV_PI;
    return lambert * (lit + ambient + transmitted) + sheen * INV_PI;
}

/**
 * rgb ground colour over the texture's mean brightness, so the root keeps the texture's detail; a is the blend, 0 for
 * none.
 */
half4 RootGround(float3 origin)
{
    // Without a blend the root keeps its own colour, so the fetches would go unused; most materials have none.
    [branch]
    if (_GroundBlend <= 0.0)
    {
        return half4(0.0, 0.0, 0.0, 0.0);
    }

    float2 uv = RectUV(_HyperRTSGroundRect, origin.xz);
    half3 ground = SAMPLE_TEXTURE2D_LOD(_HyperRTSGroundColor, sampler_HyperRTSGroundColor, uv, 0).rgb;
    half mean = Luminance(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(0.5, 0.5), 16).rgb);
    half weight = _HyperRTSGroundRect.z > 0.0 ? _GroundBlend : 0.0;
    return half4(ground / max(mean, 0.02), weight);
}

/** Per-plant tint: drier plants go straw-yellow, and random in [0, 1] brightens or darkens by the hue variation. */
half3 PlantTint(half dry, half random)
{
    half3 straw = lerp(half3(1.0, 1.0, 1.0), half3(1.12, 1.02, 0.72), dry * _HueVariation * 4.0);
    return straw * (1.0 - _HueVariation + random * _HueVariation * 2.0);
}

/** Dithers tree leaves away near the match camera; the shadow caster never uses it. */
#if defined(_TREE_WIND)
    #include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/ViewFade.hlsl"
    #define DISPLACED_VIEW_FADE(positionCS) TreeViewFade(positionCS)
#else
    #define DISPLACED_VIEW_FADE(positionCS)
#endif

/** Samples the base map; a negative _MipBias keeps thin blades and stalks sharp for temporal anti-aliasing. */
half4 SamplePlant(float2 uv)
{
    return SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, uv, _MipBias);
}

/** Hook DisplacedPasses.hlsl calls: alpha cut and LOD fade for every plant prepass. */
void ClipDisplaced(float2 uv, float4 positionCS)
{
    clip(SamplePlant(uv).a * _BaseColor.a - _Cutoff);
    LODFadeCrossFade(positionCS);
}

/** Forward vertex output for a placed vertex; height is up the plant, 0 at the root. */
ForwardVaryings PlantForwardVaryings(float3 positionWS, float3 origin, float2 uv, float height, half3 normalWS, half4 tint)
{
    ForwardVaryings output = (ForwardVaryings)0;
    output.positionWS = positionWS;
    output.positionCS = TransformWorldToHClip(positionWS);
    output.uv = float3(TRANSFORM_TEX(uv, _BaseMap), height);
    output.normalWS = normalWS;
    output.tint = tint;
    output.ground = RootGround(origin);
    #if defined(PLANT_VERTEX_LIGHTS)
        output.vertexLight = PlantVertexLights(positionWS, normalWS);
    #endif
    return output;
}

/** Fragment stage of the forward pass, writing pre-exposed colour. */
void ForwardFrag(ForwardVaryings input, bool front : SV_IsFrontFace, out half4 outColor : SV_Target0 RENDERING_LAYERS_TARGET)
{
    UNITY_SETUP_INSTANCE_ID(input);
    half4 texel = SamplePlant(input.uv.xy);
    half4 albedo = texel * _BaseColor;
    clip(albedo.a - _Cutoff);
    LODFadeCrossFade(input.positionCS);
    DISPLACED_VIEW_FADE(input.positionCS);
    albedo.rgb *= input.tint.rgb * (1.0 - PLANT_RAIN_DARKENING * _HyperRTSWetness);

    half root = input.ground.a * (1.0 - smoothstep(0.0, _GroundBlendHeight, input.uv.z));
    albedo.rgb = lerp(albedo.rgb, input.ground.rgb * Luminance(texel.rgb), root);

    half3 normal = PlantNormal(input.normalWS, front, root);
    URP_LIGHT_ACCUM3 color = ClampExposed(GetPreExposureMultiplier() * PlantLight(albedo.rgb, input, normal, root));
    outColor = half4(color, 1.0);
    WRITE_RENDERING_LAYERS;
}

#endif
