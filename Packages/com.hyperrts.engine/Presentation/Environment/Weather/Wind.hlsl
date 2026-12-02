/**
 * Vegetation wind: trees sway by the wind data baked into their meshes, other plants lean about their origin, and
 * rotor downwash and blasts bend both. Include after URP's Core.hlsl.
 */
#ifndef HYPERRTS_WIND_INCLUDED
#define HYPERRTS_WIND_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Environment/Vegetation/Shading/VegetationMath.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/WindGlobals.hlsl"

/** Furthest a local gust leans a plant, in radians. */
#define GUST_MAX_BEND 1.1

/** The time and gust scroll one frame's wind is evaluated at; last frame's gives motion vectors. */
struct WindFrame
{
    float time;
    float2 gustOffset;
};

/** A tree vertex and its baked wind data, all in object space metres. */
struct TreeWindVertex
{
    float3 positionOS;
    /** Root of the branch the vertex is on. */
    float3 branchPivot;
    /** Centre of the leaf card the vertex is on. */
    float3 cardPivot;
    /** How far the branch bends at this vertex, 0 at its root to 1 at its tip. */
    float flex;
    /** 0 for a thin twig, 1 for a stiff limb: stiffer sways less and faster. */
    float stiffness;
    /** How much the leaf card turns on its own. */
    float flutter;
};

/** A tree's wind tuning from its material. Bark and leaves of one tree share it, or they drift apart. */
struct TreeWindSettings
{
    /** Tip travel per metre of height at full push. */
    float trunkSway;
    /** Sway frequency. */
    float speed;
    /** Radians a branch tip turns at full push. */
    float branchSway;
    /** Radians a leaf card turns. */
    float cardFlutter;
    /** Object space metres from the origin to the top. */
    float height;
    /** Multiplies all wind; 0 holds the tree still, as for a fallen one. */
    float scale;
};

WindFrame WindThisFrame()
{
    WindFrame frame;
    frame.time = _TimeParameters.x;
    frame.gustOffset = _HyperRTSWindGustOffset.xy;
    return frame;
}

WindFrame WindLastFrame()
{
    WindFrame frame;
    frame.time = _LastTimeParameters.x;
    frame.gustOffset = _HyperRTSWindGustOffset.zw;
    return frame;
}

TreeWindSettings CreateTreeWindSettings(float trunkSway, float speed, float branchSway, float cardFlutter, float height, float scale)
{
    TreeWindSettings s;
    s.trunkSway = trunkSway;
    s.speed = speed;
    s.branchSway = branchSway;
    s.cardFlutter = cardFlutter;
    s.height = height;
    s.scale = scale;
    return s;
}

/** The passing gust at a world point: -1 in a lull to 1 at its peak. */
float WindGust(float2 positionXZ, WindFrame frame)
{
    float2 uv = positionXZ * _HyperRTSWindGust.z - frame.gustOffset;
    return SAMPLE_TEXTURE2D_LOD(_HyperRTSWindGustMap, sampler_HyperRTSWindGustMap, uv, 0).r * 2.0 - 1.0;
}

/** Wind strength at a world point, scaled by the passing gust. */
float WindPush(float2 positionXZ, WindFrame frame)
{
    return _HyperRTSWindStrength * (1.0 + _HyperRTSWindGust.x * WindGust(positionXZ, frame));
}

/** Push away from nearby downwash and blasts, rippling outward, in units of the wind's strength. */
float2 LocalGust(float2 positionXZ, float time)
{
    float2 push = 0.0;
    int count = (int)_HyperRTSGustCount;
    for (int i = 0; i < count; i++)
    {
        float4 gust = _HyperRTSGusts[i];
        float2 away = positionXZ - gust.xy;
        float distance = length(away);
        float ripple = 0.8 + 0.2 * sin(time * 11.0 - distance * 1.3);
        push += away / max(distance, 0.05) * (gust.w * ripple * saturate(1.0 - distance / gust.z));
    }
    return push;
}

/** Leans a plant about its root by local gusts, keeping its length. */
float3 GustBend(float3 world, float3 origin, float scale, float time)
{
    float2 push = LocalGust(origin.xz, time) * scale;
    float amount = length(push);
    if (amount < 1e-3)
    {
        return world;
    }

    float2 d = push / amount;
    return Rotate(origin, world, float3(d.y, 0.0, -d.x), min(amount, 1.0) * GUST_MAX_BEND);
}

/** Leans a tree's trunk away from local gusts as wind of the same strength would. */
float3 TrunkGust(float3 p, TreeWindSettings s, float3 origin, WindFrame frame)
{
    float2 push = LocalGust(origin.xz, frame.time) * s.scale;
    float amount = min(length(push), 1.5);
    if (amount < 1e-3)
    {
        return p;
    }

    float3 away = SafeNormalize(TransformWorldToObjectDir(float3(push.x, 0.0, push.y), false));
    float along = max(p.y, 0.0) / max(s.height, 0.01);
    float3 bent = p + away * (amount * s.trunkSway * s.height * along * along);
    return SafeNormalize(bent) * length(p);
}

/** Back-and-forth on top of the push at half the turbulence, so the rolling gusts do most of the bending. */
float WindSwing(float time, float phase)
{
    float wave = sin(time + phase) * 0.6 + sin(time * 2.3 + phase + 1.7) * 0.4;
    return wave * 0.5 * _HyperRTSWindGust.y * _HyperRTSWindStrength;
}

/** Turns a leaf card about a random axis through its centre. */
float3 CardFlutter(float3 p, TreeWindVertex v, TreeWindSettings s, float push, WindFrame frame, float3 origin)
{
    float3 seed = v.cardPivot + origin;
    float3 axis = SafeNormalize(float3(Random(seed) - 0.5, 0.3, Random(seed.zxy) - 0.5));
    float frequency = s.speed * lerp(6.0, 10.0, v.stiffness);
    float wave = sin(frame.time * frequency + Random(seed.yzx) * TWO_PI);
    float angle = v.flutter * s.cardFlutter * saturate(push * 2.0) * wave;
    return Rotate(v.cardPivot, p, axis, angle);
}

/** Swings a branch about its root, across the wind. */
float3 BranchSway(float3 p, TreeWindVertex v, TreeWindSettings s, float3 downwind, WindFrame frame)
{
    float3 pivotWS = TransformObjectToWorld(v.branchPivot);
    float push = WindPush(pivotWS.xz, frame) * s.scale;
    float frequency = s.speed * lerp(1.0, 3.0, v.stiffness);
    float swing = WindSwing(frame.time * frequency, Random(pivotWS) * TWO_PI) * s.scale;
    float amplitude = s.branchSway * lerp(1.0, 0.5, v.stiffness);
    float3 axis = SafeNormalize(cross(float3(0.0, 1.0, 0.0), downwind));
    return Rotate(v.branchPivot, p, axis, v.flex * amplitude * (push + swing));
}

/** Bends the trunk downwind, more towards the top, keeping each point's distance from the root. */
float3 TrunkBend(float3 p, TreeWindSettings s, float3 downwind, float push, WindFrame frame, float3 origin)
{
    float swing = WindSwing(frame.time * s.speed * 0.6, Random(origin) * TWO_PI) * s.scale;
    float along = max(p.y, 0.0) / max(s.height, 0.01);
    float3 bent = p + downwind * ((push + swing) * s.trunkSway * s.height * along * along);
    float reach = length(p);
    return SafeNormalize(bent) * reach;
}

/** A tree vertex swayed by as much wind detail as the quality allows, then by local gusts. */
float3 TreeWindPosition(TreeWindVertex v, TreeWindSettings s, WindFrame frame)
{
    float3 p = v.positionOS;
    float3 origin = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
    UNITY_BRANCH
    if (_HyperRTSWindDetail >= 0.5)
    {
        float3 downwindWS = float3(_HyperRTSWindDirection.x, 0.0, _HyperRTSWindDirection.z);
        float3 downwind = SafeNormalize(TransformWorldToObjectDir(downwindWS, false));
        float push = WindPush(origin.xz, frame) * s.scale;
        UNITY_BRANCH
        if (_HyperRTSWindDetail >= 3.0)
        {
            p = CardFlutter(p, v, s, push, frame, origin);
        }
        UNITY_BRANCH
        if (_HyperRTSWindDetail >= 2.0)
        {
            p = BranchSway(p, v, s, downwind, frame);
        }
        p = TrunkBend(p, s, downwind, push, frame, origin);
    }
    // Downwash and blasts bend even vegetation the climate keeps still.
    return TrunkGust(p, s, origin, frame);
}

/**
 * Sways a tree mesh vertex in object space. Its wind data: branch pivot in TEXCOORD2.xy and TEXCOORD3.x, card pivot
 * in TEXCOORD3.y and TEXCOORD4.xy, and flex, stiffness and flutter in the colour's g, b and a.
 */
float3 TreeWindFromMesh(float3 positionOS, float2 uv2, float2 uv3, float2 uv4, half4 color, TreeWindSettings settings,
    WindFrame frame)
{
    TreeWindVertex v;
    v.positionOS = positionOS;
    v.branchPivot = float3(uv2.xy, uv3.x);
    v.cardPivot = float3(uv3.y, uv4.xy);
    v.flex = color.g;
    v.stiffness = color.b;
    v.flutter = color.a;
    return TreeWindPosition(v, settings, frame);
}

/**
 * Metres a plant without wind data leans downwind per metre of height, or none when wind detail is off. Computed
 * once per vertex for PlantWindPosition and PlantWindNormal.
 */
float PlantWindLean(float3 origin, float sway, float speed, float scale, WindFrame frame)
{
    if (_HyperRTSWindDetail < 0.5)
    {
        return 0.0;
    }

    float push = WindPush(origin.xz, frame);
    float swing = WindSwing(frame.time * speed, Random(origin) * TWO_PI);
    return (push + swing) * sway * scale;
}

/** Tilts a plant's normal with its lean, so a gust's sheen rolls across a field. */
half3 PlantWindNormal(half3 normal, float lean)
{
    if (_HyperRTSWindDetail < 0.5)
    {
        return normal;
    }

    return normalize(normal + (half3)float3(_HyperRTSWindDirection.x, 0.0, _HyperRTSWindDirection.z) * lean);
}

/** Sways a plant without wind data about its origin, more with height, leaning by PlantWindLean. */
float3 PlantWindPosition(float3 world, float3 origin, float lean, float flutter, float scale, WindFrame frame)
{
    float3 moved = world;
    UNITY_BRANCH
    if (_HyperRTSWindDetail >= 0.5)
    {
        float height = max(0.0, world.y - origin.y);
        float push = WindPush(origin.xz, frame) * scale;
        moved.xz += _HyperRTSWindDirection.xz * (lean * height);
        UNITY_BRANCH
        if (_HyperRTSWindDetail >= 3.0)
        {
            float wave = sin(frame.time * 7.0 + dot(world, float3(1.9, 2.3, 1.7)));
            moved += float3(wave, wave * 0.5, -wave) * (flutter * saturate(height * 0.5) * saturate(push * 2.0));
        }
    }
    return GustBend(moved, origin, scale, frame.time);
}

#endif
