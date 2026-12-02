/**
 * Static weathering for buildings: dirt splashed up wall bases, rain streaks down walls, mottled and pooled grime on
 * roofs. Procedural in object space, so it needs no textures and every pass sees the same pattern.
 */
#ifndef HYPERRTS_LIT_TEAM_WEATHERING_INCLUDED
#define HYPERRTS_LIT_TEAM_WEATHERING_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Rendering/ShaderLibrary/Hash.hlsl"

/** Lanes a streak may run down, per metre across the wall; a streak is a fraction of its lane wide. */
#define STREAK_LANES_PER_METRE 3.0
/** Metres of wall each lane is cut into; a streak starts somewhere in a cut and fades out below it. */
#define STREAK_CUT_METRES 2.5
/** Share of cuts that carry a streak, so most of the wall stays clean. */
#define STREAK_SHARE 0.35
/** Roof patches span a few metres. */
#define MOTTLE_PER_METRE 0.3

/** Weights of the wall (near-vertical) and roof (upward) parts of a surface facing along normalOS. */
half WallWeight(float3 normalOS) { return 1.0 - smoothstep(0.2, 0.5, abs(normalOS.y)); }
half RoofWeight(float3 normalOS) { return smoothstep(0.5, 0.9, normalOS.y); }

/**
 * Strength, 0 to 1, of a rain streak at a wall point: a thin, slightly wavering drip that starts at a random height
 * in its cut, darkest there, and fades out down the wall. across and height are metres; depth seeds facing walls.
 */
half RainStreak(float across, float depth, float height)
{
    // Depth shifts the lattice smoothly; hashing its raw bits would sparkle as interpolation jitters them.
    float wander = (ValueNoise(float2(across * 0.7, height * 1.5 + depth)) - 0.5) * 0.12;
    float lane = (across + wander + depth * 1.37) * STREAK_LANES_PER_METRE;
    float laneIndex = floor(lane);
    float cut = (height + depth * 0.71) / STREAK_CUT_METRES + Unit(Pcg((uint)(int)laneIndex));
    float cutIndex = floor(cut);
    uint cutHash = Pcg3(asuint(int3((int)laneIndex, (int)cutIndex, 0)));
    if (Unit(cutHash) > STREAK_SHARE)
    {
        return 0.0;
    }

    // Centred somewhere in the lane, a fifth to a half of it wide, with soft edges.
    float centre = 0.25 + Channel(cutHash, 1u) * 0.5;
    float halfWidth = 0.1 + Channel(cutHash, 2u) * 0.15;
    half profile = 1.0 - smoothstep(halfWidth * 0.4, halfWidth, abs(frac(lane) - centre));
    if (profile <= 0.0)
    {
        return 0.0;
    }

    // Starts a random way down its cut and runs on to the cut's foot, fading as it goes.
    float start = 0.5 + Channel(cutHash, 3u) * 0.5;
    half run = saturate(frac(cut) / start);
    half grain = 0.6 + 0.4 * ValueNoise(float2(lane * 4.0, height * 3.0));
    return profile * run * run * step(frac(cut), start) * grain;
}

/** Dirt at the wall base and rain streaks down it. */
void ApplyWallWeathering(float3 positionOS, float3 normalOS, half amount, inout SurfaceData surface)
{
    // Across the wall and into it: the depth seeds the noise, so facing walls don't mirror each other.
    float2 facing = normalize(normalOS.xz + float2(1e-5, 0.0));
    float across = dot(positionOS.xz, float2(-facing.y, facing.x));
    float depth = dot(positionOS.xz, facing);
    float height = positionOS.y;

    float coarse = ValueNoise(float2(across, height) * 2.5);
    float ragged = coarse * 0.7 + ValueNoise(float2(across, height + depth) * 7.0) * 0.3;
    half dirt = saturate((1.0 - height / _WeatheringBaseHeight) * 1.8 + (ragged - 0.5) * 0.8 - 0.1);
    dirt *= amount;
    // Mostly the dirt's own colour: it darkens pale concrete and lightens dark paint, so the band reads on both.
    half3 soiled = lerp(surface.albedo * 0.6, _WeatheringDirtColor.rgb, 0.65);
    surface.albedo = lerp(surface.albedo, soiled, dirt);
    surface.smoothness *= 1.0 - dirt * 0.6;

    [branch]
    if (_WeatheringStreaks > 0.0)
    {
        half streak = RainStreak(across, depth, height) * amount * _WeatheringStreaks;
        half3 stained = lerp(surface.albedo * 0.55, _WeatheringDirtColor.rgb * 0.7, 0.3);
        surface.albedo = lerp(surface.albedo, stained, saturate(streak * 1.6));
    }
}

/** Mottled roof grime with pooled dirt. */
void ApplyRoofWeathering(float3 positionOS, half amount, inout SurfaceData surface)
{
    float2 p = positionOS.xz * MOTTLE_PER_METRE;
    float mottle = ValueNoise(p) * 0.65 + ValueNoise(p * 3.7 + 17.0) * 0.35;
    // Water stands and dirt settles where the mottle is low.
    half pool = smoothstep(0.5, 0.8, 1.0 - mottle) * amount;
    surface.albedo *= 1.0 + (mottle - 0.5) * 0.9 * amount;
    surface.albedo = lerp(surface.albedo, surface.albedo * 0.5 + _WeatheringDirtColor.rgb * 0.15, saturate(pool * 1.5));
    surface.smoothness = saturate(surface.smoothness + (0.5 - mottle) * 0.2 * amount);
}

/** Weathers walls and roofs by their normal; teamMask keeps the owner's paint clean where it shows. */
void ApplyWeathering(float3 positionOS, float3 normalOS, half teamMask, inout SurfaceData surface)
{
    half amount = _WeatheringStrength * (1.0 - teamMask);
    half wall = WallWeight(normalOS) * amount;
    half roof = RoofWeight(normalOS) * amount * _WeatheringRoofMottle;
    if (wall > 0.0)
    {
        ApplyWallWeathering(positionOS, normalOS, wall, surface);
    }

    if (roof > 0.0)
    {
        ApplyRoofWeathering(positionOS, roof, surface);
    }
}

#endif
