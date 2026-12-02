/**
 * Vertex animation for units: rigid pieces moved by a baked clip texture (VAT), or bone skinning, plus cloth waving,
 * build reveal, track bend and crater sink.
 */
#ifndef HYPERRTS_LIT_TEAM_DEFORM_INCLUDED
#define HYPERRTS_LIT_TEAM_DEFORM_INCLUDED

#include "Packages/com.hyperrts.engine/Presentation/Rendering/LitTeam/LitTeamInput.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Ground/Craters/CraterSink.hlsl"
#include "Packages/com.hyperrts.engine/Presentation/Environment/Weather/ClothWave.hlsl"

/**
 * The build order input, UV3, which passes take as a separate input because no URP Attributes struct uses TEXCOORD3.
 * x is the piece's turn in the build and y marks it as a build piece.
 */
#ifdef _BUILD
#define BUILD_ORDER_INPUT , float2 buildOrder : TEXCOORD3
#else
#define BUILD_ORDER_INPUT
#endif

/**
 * -1 while the piece's turn hasn't come, else the metres it still has to fall. A material sets how far and over how
 * much progress, so a one-piece wall panel can be lowered across the build where a hall's pieces drop in quickly.
 */
float BuildPieceDrop(float order, float progress)
{
    float reach = order * (1.0 - _BuildDropSlice);
    if (progress < reach)
    {
        return -1.0;
    }

    // Slabs and beds are laid where they stand; only what is lifted into place drops.
    if (order < _BuildDropFrom)
    {
        return 0.0;
    }

    float fall = 1.0 - saturate((progress - reach) / _BuildDropSlice);
    return _BuildDropHeight * fall * fall;
}

/** Whether the piece is drawn in place: the build is done, or the vertex isn't a build piece. */
bool BuildShowsWhole(float2 buildOrder)
{
    return _BuildProgress >= 1.0 || buildOrder.y < 0.5;
}

/** Drops a piece into place. Pieces not yet reached collapse to the object origin, so they draw nothing in any pass. */
void ApplyBuild(float2 buildOrder, inout float3 positionOS, inout float3 normalOS)
{
    if (BuildShowsWhole(buildOrder))
    {
        return;
    }

    float drop = BuildPieceDrop(buildOrder.x, _BuildProgress);
    if (drop < 0.0)
    {
        // Shadow bias offsets along the normal, so hidden pieces share one to stay degenerate.
        positionOS = float3(0.0, 0.0, 0.0);
        normalOS = float3(0.0, 1.0, 0.0);
        return;
    }

    positionOS -= float3(0.0, drop, 0.0);
}

/**
 * Cloth waving for flags, pennants and banners modelled into a mesh: a ripple running out from the hoist edge. Nothing
 * moves at or behind the hoist, so a pole on the same material stays put; the ripple grows to the fly end.
 */
void ApplyCloth(float time, inout float3 positionOS, inout float3 normalOS)
{
    float3 along = _ClothAlong.xyz;
    float length2 = max(dot(along, along), 1e-6);
    float reach = saturate(dot(positionOS - _ClothHoist.xyz, along) / length2);
    float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
    ClothWave wave = WaveCloth(reach, TWO_PI * _ClothWaves, _ClothSpeed, _ClothAmplitude, reach, origin, time);
    float3 side = normalize(_ClothSide.xyz);
    positionOS += side * wave.offset;
    // The ripple's slope per metre along the cloth tips the normal toward the direction it runs.
    float slope = wave.slope / sqrt(length2);
    normalOS = normalize(normalOS - dot(normalOS, side) * slope * along / sqrt(length2));
}

/** Lift in metres at one of the 8 stations along a track. */
float TrackStationLift(int station)
{
    return station < 4 ? _TrackLift0[station] : _TrackLift1[station - 4];
}

/** Lifts a track's lower run with the road wheels; the lift fades out above the axle so the top run stays put. */
float3 BendTrack(float3 positionOS)
{
    if (_TrackSpan.x == _TrackSpan.y)
    {
        return positionOS;
    }

    float station = saturate((positionOS.z - _TrackSpan.x) / (_TrackSpan.y - _TrackSpan.x)) * 7.0;
    int lower = (int)min(station, 6.0);
    float lift = lerp(TrackStationLift(lower), TrackStationLift(lower + 1), station - lower);
    positionOS.y += lift * (1.0 - saturate((positionOS.y - _TrackSpan.z) / _TrackSpan.w));
    return positionOS;
}

/**
 * Runs the belt: V is metres along it, increasing toward the back, so the tread moves back as the travel grows. Applied
 * to the mesh UV before the base map's tiling, so the tiling scales it.
 */
#define SCROLL_TRACK_UV(uv) uv.y -= _TrackTravel;

/** The rigid VAT column input, UV1, which passes whose Attributes lack TEXCOORD1 take as a separate input. */
#ifdef _VAT_RIGID
#define VAT_INDEX_INPUT , float2 vatIndex : TEXCOORD1
#else
#define VAT_INDEX_INPUT
#endif

/** The frames a clip is between at a time: x frame, y next frame, z blend. Mirrors VATClip.FrameAt. */
float3 VATFrameAt(float4 clip, float time)
{
    float frames = max(clip.y, 1.0);
    float position = max(time - clip.w, 0.0) * abs(clip.z);
    bool loops = clip.z > 0.0;
    float frame = loops ? fmod(position, frames) : min(position, frames - 1.0);
    float first = floor(frame);
    float next = loops ? fmod(first + 1.0, frames) : min(first + 1.0, frames - 1.0);
    return float3(clip.x + first, clip.x + next, frame - first);
}

/** Rigid VAT piece positions and rotations: a column per piece, a row per frame, row 0 the rest pose. */
TEXTURE2D(_VATPositions);
TEXTURE2D(_VATRotations);
/** The clip clock, in seconds. */
float _ClipTime;
/** The clip clock a frame ago, for the motion vector pass. */
float _LastClipTime;

#include "Packages/com.hyperrts.engine/Presentation/Rendering/LitTeam/LitTeamBones.hlsl"

/** Rotates a vector by a quaternion. */
float3 VATRotate(float4 q, float3 v)
{
    return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

/** Moves a rigid piece's vertex from where row 0 rests it to where the clip's frame has it; normals only turn. */
void ApplyRigidVAT(float2 vatIndex, float time, inout float3 positionOS, inout float3 normalOS)
{
    float3 frame = VATFrameAt(_VATClip, time);
    uint column = floor(vatIndex.x * _VATPositions_TexelSize.z);
    float3 rest = LOAD_TEXTURE2D_LOD(_VATPositions, uint2(column, 0), 0).xyz;
    float3 position = lerp(LOAD_TEXTURE2D_LOD(_VATPositions, uint2(column, frame.x), 0).xyz,
        LOAD_TEXTURE2D_LOD(_VATPositions, uint2(column, frame.y), 0).xyz, frame.z);
    float4 rotation = normalize(lerp(LOAD_TEXTURE2D_LOD(_VATRotations, uint2(column, frame.x), 0),
        LOAD_TEXTURE2D_LOD(_VATRotations, uint2(column, frame.y), 0), frame.z));
    positionOS = position + VATRotate(rotation, positionOS - rest);
    normalOS = VATRotate(rotation, normalOS);
}

/**
 * Bends a track mesh over its wheels, then sinks the object into any crater under it, as far as _CraterSink lets
 * it.
 */
float3 DeformObject(float3 positionOS)
{
    float3 bent = BendTrack(positionOS);
    return lerp(bent, SinkObjectIntoCrater(bent, _SinkRadius), _CraterSink);
}

/** Poses vertices by rigid VAT or bones, whichever the material uses. */
#if defined(_VAT_RIGID)
    #define LIT_TEAM_POSE(vatIndex, positionOS, normalOS, time) ApplyRigidVAT(vatIndex, time, positionOS, normalOS);
#elif defined(_BONES)
    #define LIT_TEAM_POSE(vatIndex, positionOS, normalOS, time) ApplyBones(boneIndex, boneWeight, time, positionOS, normalOS);
#else
    #define LIT_TEAM_POSE(vatIndex, positionOS, normalOS, time)
#endif

#ifdef _CLOTH
    #define LIT_TEAM_CLOTH(positionOS, normalOS, time) ApplyCloth(time, positionOS, normalOS);
#else
    #define LIT_TEAM_CLOTH(positionOS, normalOS, time)
#endif

#ifdef _BUILD
    #define LIT_TEAM_BUILD(positionOS, normalOS) ApplyBuild(buildOrder, positionOS, normalOS);
#else
    #define LIT_TEAM_BUILD(positionOS, normalOS)
#endif

/**
 * Every LitTeam pass moves its vertices through this, so all agree on depth. Reads the buildOrder, boneIndex and
 * boneWeight inputs. The _AT form poses the clips at another time, as the motion vector pass does for last frame.
 * Cloth waves before the build reveal, so a piece not yet built still collapses to the origin.
 */
#define LIT_TEAM_DEFORM_AT(vatIndex, positionOS, normalOS, time) \
    LIT_TEAM_POSE(vatIndex, positionOS, normalOS, time) \
    LIT_TEAM_CLOTH(positionOS, normalOS, time) \
    LIT_TEAM_BUILD(positionOS, normalOS) \
    positionOS = DeformObject(positionOS);
#define LIT_TEAM_DEFORM(vatIndex, positionOS, normalOS) LIT_TEAM_DEFORM_AT(vatIndex, positionOS, normalOS, _ClipTime)

#endif
