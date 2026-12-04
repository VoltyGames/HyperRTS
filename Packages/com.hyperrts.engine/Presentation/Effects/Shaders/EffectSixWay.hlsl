/**
 * Shader Graph function for smoke and fire sprites: lit from six directions by baked light maps, fogged, and
 * glowing from inside, written pre-exposed as URP's six-way lighting writes it.
 */
#ifndef HYPERRTS_EFFECT_SIX_WAY
#define HYPERRTS_EFFECT_SIX_WAY

#ifndef SHADERGRAPH_PREVIEW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SceneLighting.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SceneFog.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/SceneDepth.hlsl"

/** Eye distances in metres over which a particle fades in near the camera, so smoke thins as the camera enters it. */
#define SIX_WAY_NEAR_FADE_START 1.0
#define SIX_WAY_NEAR_FADE_END 4.0

/** The largest move between flipbook frames a motion map encodes, in sheet UV. */
#define FLIPBOOK_MOTION_RANGE (1.0 / 64.0)

/** Reads a motion map: R moves along U and G along V toward the next frame, both centred on 0.5. */
float2 FlipbookMotion(TEXTURE2D_PARAM(motionMap, motionSampler), float2 uv)
{
    return (SAMPLE_TEXTURE2D(motionMap, motionSampler, uv).rg * 2.0 - 1.0) * FLIPBOOK_MOTION_RANGE;
}

/** Pushes the current frame forward and pulls the next one back by the blend, so both meet where the smoke is. */
void FlipbookMotionWarp(TEXTURE2D_PARAM(motionMap, motionSampler), inout float2 current, inout float2 next, float blend)
{
    float2 currentMotion = FlipbookMotion(TEXTURE2D_ARGS(motionMap, motionSampler), current);
    float2 nextMotion = FlipbookMotion(TEXTURE2D_ARGS(motionMap, motionSampler), next);
    current -= currentMotion * blend;
    next += nextMotion * (1.0 - blend);
}

/** The six light maps of one pixel, blended between flipbook frames. */
struct SixWayMaps
{
    /** Light from +X right, +Y top and -Z back, in RGB. */
    half3 positive;
    /** Light from -X left, -Y bottom and +Z front, in RGB. */
    half3 negative;
};

/** Samples both maps and blends two flipbook frames. Positive alpha is the opacity and negative alpha the emission. */
SixWayMaps SampleSixWayMaps(TEXTURE2D_PARAM(positiveMap, positiveSampler), TEXTURE2D_PARAM(negativeMap, negativeSampler),
    float2 current, float2 next, half frameBlend, out half opacity, out half emission)
{
    half4 positive = lerp(SAMPLE_TEXTURE2D(positiveMap, positiveSampler, current),
        SAMPLE_TEXTURE2D(positiveMap, positiveSampler, next), frameBlend);
    half4 negative = lerp(SAMPLE_TEXTURE2D(negativeMap, negativeSampler, current),
        SAMPLE_TEXTURE2D(negativeMap, negativeSampler, next), frameBlend);
    SixWayMaps maps;
    maps.positive = positive.rgb;
    maps.negative = negative.rgb;
    opacity = positive.a;
    emission = negative.a;
    return maps;
}

/**
 * How much a unit light from direction, in the particle basis, lights the pixel. Z swaps maps because the positive
 * map holds the back.
 */
half SixWayResponse(half3 direction, SixWayMaps maps)
{
    half3 towardPositive = half3(maps.positive.rg, maps.negative.b);
    half3 towardNegative = half3(maps.negative.rg, maps.positive.b);
    half3 lit = lerp(towardNegative, towardPositive, step(0.0h, direction));
    return dot(direction * direction, lit);
}

/** The sun's light on the particle. */
half3 SixWayMainLight(float3 positionWS, half3x3 basis, SixWayMaps maps)
{
    Light sun = SunLight(positionWS, float3(0.0, 0.0, 0.0));
    half visible = sun.shadowAttenuation * sun.distanceAttenuation;
    return sun.color * (visible * SixWayResponse(mul(basis, sun.direction), maps));
}

/** Unshadowed point and spot lights, so explosion flashes and fires light the smoke around them. */
half3 SixWayAdditionalLights(float3 positionWS, float2 screenUV, half3x3 basis, SixWayMaps maps)
{
    half3 lighting = half3(0.0h, 0.0h, 0.0h);
    #if defined(_ADDITIONAL_LIGHTS)
        InputData inputData = LightLoopInput(positionWS, screenUV);
        uint lightCount = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lightCount)
            Light light = GetAdditionalLight(lightIndex, positionWS);
            lighting += light.color * (light.distanceAttenuation * SixWayResponse(mul(basis, light.direction), maps));
        LIGHT_LOOP_END
    #endif
    return lighting;
}

/** Ambient light: the up and down maps take the probe's sky and ground, the other four its mean horizon. */
half3 SixWayAmbient(half3x3 basis, SixWayMaps maps)
{
    half3 ambientUp = SampleSH(half3(0.0h, 1.0h, 0.0h));
    half3 ambientDown = SampleSH(half3(0.0h, -1.0h, 0.0h));
    half3 ambientSide = 0.25h * (SampleSH(half3(1.0h, 0.0h, 0.0h)) + SampleSH(half3(-1.0h, 0.0h, 0.0h))
        + SampleSH(half3(0.0h, 0.0h, 1.0h)) + SampleSH(half3(0.0h, 0.0h, -1.0h)));
    half3 up = mul(basis, half3(0.0h, 1.0h, 0.0h));
    half fromUp = SixWayResponse(up, maps);
    half fromDown = SixWayResponse(-up, maps);
    half total = dot(maps.positive + maps.negative, half3(1.0h, 1.0h, 1.0h));
    return ambientUp * fromUp + ambientDown * fromDown + ambientSide * (total - fromUp - fromDown);
}

/** Glow colour: hot cores ramp toward the ramp's right end, cooling edges toward its left. */
half3 SixWayGlow(TEXTURE2D_PARAM(ramp, rampSampler), half3 color, half emissionMap, half heat)
{
    half emission = saturate(emissionMap * heat);
    return color * SAMPLE_TEXTURE2D_LOD(ramp, rampSampler, float2(emission, 0.5), 0).rgb * emission;
}

/**
 * Premultiplied, pre-exposed colour: the lit smoke is fogged and scaled by its alpha, and the glow adds on top and dims
 * in fog. Light takes the Lambertian 1/PI URP's six-way lighting gives direct and ambient light; the glow is emission
 * and takes none.
 */
half4 SixWayShade(SixWayMaps maps, float3 positionWS, float2 screenUV, half3x3 basis, half3 ambient, half3 tint,
    half alpha, half3 glow, SceneFog fog)
{
    float exposure = GetPreExposureMultiplier();
    URP_LIGHT_ACCUM3 light = SixWayMainLight(positionWS, basis, maps)
        + SixWayAdditionalLights(positionWS, screenUV, basis, maps) + ambient;
    half3 lit = ClampExposed(tint * light * (INV_PI * exposure));
    half3 smoke = ApplySceneFog(lit, fog) * alpha;
    half3 emission = ClampExposed(glow * exposure);
    return half4(smoke + emission * ((1.0h - fog.atmosphere.a) * (1.0h - fog.war.a)), alpha);
}

/** The UV of one frame of a sheet whose frame 0 is top left, as VFX Graph numbers them. */
float2 SixWayFrameUV(float frame, float2 uv, float2 sheet)
{
    float2 tile = float2(fmod(frame, sheet.x), sheet.y - 1.0 - floor(frame / sheet.x));
    return (tile + uv) / sheet;
}

#endif

/** Frame is the particle's flipbook index, blending into the next. */
void EffectSixWay_float(float2 UV, float3 WorldPosition, float3 Normal, float3 Tangent, float3 Bitangent,
    UnityTexture2D PositiveMap, UnityTexture2D NegativeMap, UnityTexture2D MotionMap, UnityTexture2D EmissionRamp,
    float2 FlipbookSize, float Frame, float3 ParticleColor, float ParticleAlpha, float Opacity, float AmbientStrength,
    float3 EmissionColor, float Heat, float SoftDistance, out float3 Color, out float Alpha)
{
#ifdef SHADERGRAPH_PREVIEW
    Color = ParticleColor;
    Alpha = ParticleAlpha;
#else
    float frame = floor(Frame);
    half frameBlend = Frame - frame;
    float2 current = SixWayFrameUV(frame, UV, FlipbookSize);
    float2 next = SixWayFrameUV(fmod(frame + 1.0, FlipbookSize.x * FlipbookSize.y), UV, FlipbookSize);
    FlipbookMotionWarp(TEXTURE2D_ARGS(MotionMap.tex, MotionMap.samplerstate), current, next, frameBlend);
    half opacity;
    half emissionMap;
    SixWayMaps maps = SampleSixWayMaps(TEXTURE2D_ARGS(PositiveMap.tex, PositiveMap.samplerstate),
        TEXTURE2D_ARGS(NegativeMap.tex, NegativeMap.samplerstate), current, next, frameBlend, opacity, emissionMap);

    float2 screenUV = ComputeNormalizedDeviceCoordinates(WorldPosition, GetWorldToHClipMatrix());
    float eyeDepth = LinearEyeDepth(WorldPosition, GetWorldToViewMatrix());
    half soft = DepthFade(screenUV, eyeDepth, SoftDistance);
    half near = saturate((eyeDepth - SIX_WAY_NEAR_FADE_START) / (SIX_WAY_NEAR_FADE_END - SIX_WAY_NEAR_FADE_START));
    half fade = ParticleAlpha * soft * near;
    half alpha = saturate(opacity * Opacity) * fade;

    // Rows are the particle basis: X right, Y up, Z toward the camera.
    half3x3 basis = half3x3(Tangent, Bitangent, Normal);
    half3 ambient = SixWayAmbient(basis, maps) * AmbientStrength;
    half3 glow = SixWayGlow(TEXTURE2D_ARGS(EmissionRamp.tex, sampler_LinearClamp), EmissionColor, emissionMap, Heat) * fade;
    SceneFog fog;
    fog.atmosphere = AtmosphereFogAt(screenUV, eyeDepth);
    fog.war = FogOfWarAt(WorldPosition);
    half4 shaded = SixWayShade(maps, WorldPosition, screenUV, basis, ambient, ParticleColor, alpha, glow, fog);
    Color = shaded.rgb;
    Alpha = shaded.a;
#endif
}

#endif
