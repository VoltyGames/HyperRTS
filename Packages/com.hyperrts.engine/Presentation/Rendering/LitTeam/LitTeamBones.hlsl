/**
 * Skeletal animation for units: each vertex follows up to four bones read from a bone texture (_BoneTex). Upper-body
 * bones (negative weight) play their own clip over the lower body's; _PoseSlot picks a live ragdoll pose.
 */
#ifndef HYPERRTS_LIT_TEAM_BONES_INCLUDED
#define HYPERRTS_LIT_TEAM_BONES_INCLUDED

/** Extra vertex inputs a pass takes for skinning: up to four bone indices and their weights. */
#ifdef _BONES
#define BONE_INPUT , float4 boneIndex : TEXCOORD6, float4 boneWeight : TEXCOORD7
#else
#define BONE_INPUT
#endif

#ifdef _BONES

TEXTURE2D(_BoneTex);

#ifdef UNITY_DOTS_INSTANCING_ENABLED
/** Bones per live pose slot, three float4 rows each. Matches PoseSlots.MostBones. */
#define POSE_SLOT_BONES 128
/** Live ragdoll poses, one slot per posed entity. */
StructuredBuffer<float4> _PoseSlots;

/** A bone's skinning matrix from a live pose slot. */
float3x4 SlotSkin(uint slot, uint bone)
{
    uint at = (slot * POSE_SLOT_BONES + bone) * 3;
    return float3x4(_PoseSlots[at], _PoseSlots[at + 1], _PoseSlots[at + 2]);
}

/** Skins a vertex by the live pose in a slot. */
void ApplyLivePose(uint slot, float4 boneIndex, float4 boneWeight, inout float3 positionOS, inout float3 normalOS)
{
    float3 position = 0.0;
    float3 normal = 0.0;
    [unroll] for (uint i = 0; i < 4; i++)
    {
        float3x4 pose = SlotSkin(slot, (uint)(boneIndex[i] + 0.5));
        float weight = abs(boneWeight[i]);
        position += weight * mul(pose, float4(positionOS, 1.0));
        normal += weight * mul((float3x3)pose, normalOS);
    }
    positionOS = position;
    normalOS = normalize(normal);
}
#endif

/** The frames one body half blends, and how much of its clip shows over the pose it fades out of. */
struct BoneSide
{
    /** Clip frame, next frame and blend between them, as VATFrameAt gives. */
    float3 frame;
    /** The same for the pose being faded out. */
    float3 old;
    /** 0 to 1 over _BoneFadeTime since the clip switched. */
    float shown;
};

/** A body half's blend state for a clip and its fade at a time. */
BoneSide BoneSideAt(float4 clip, float4 fade, float time)
{
    BoneSide side;
    side.frame = VATFrameAt(clip, time);
    side.old = fade.xyz;
    side.shown = saturate((time - fade.w) / max(_BoneFadeTime, 0.0001));
    return side;
}

/** A bone's skinning matrix between two frames of the bone texture. */
float3x4 BoneMatrixAt(uint bone, float3 frame)
{
    float3x4 matrices;
    [unroll] for (uint row = 0; row < 3; row++)
    {
        matrices[row] = lerp(LOAD_TEXTURE2D_LOD(_BoneTex, uint2(bone * 3 + row, frame.x), 0),
            LOAD_TEXTURE2D_LOD(_BoneTex, uint2(bone * 3 + row, frame.y), 0), frame.z);
    }
    return matrices;
}

/** The rotation of a rigid skinning matrix as a quaternion (x, y, z, w). */
float4 RotationQuaternion(float3x4 m)
{
    float trace = m._m00 + m._m11 + m._m22;
    if (trace > 0.0)
    {
        float s = sqrt(trace + 1.0) * 2.0;
        return float4(m._m21 - m._m12, m._m02 - m._m20, m._m10 - m._m01, 0.25 * s * s) / s;
    }
    if (m._m00 > m._m11 && m._m00 > m._m22)
    {
        float s = sqrt(1.0 + m._m00 - m._m11 - m._m22) * 2.0;
        return float4(0.25 * s * s, m._m01 + m._m10, m._m02 + m._m20, m._m21 - m._m12) / s;
    }
    if (m._m11 > m._m22)
    {
        float s = sqrt(1.0 + m._m11 - m._m00 - m._m22) * 2.0;
        return float4(m._m01 + m._m10, 0.25 * s * s, m._m12 + m._m21, m._m02 - m._m20) / s;
    }
    float s = sqrt(1.0 + m._m22 - m._m00 - m._m11) * 2.0;
    return float4(m._m02 + m._m20, m._m12 + m._m21, 0.25 * s * s, m._m10 - m._m01) / s;
}

/** The bone's joint in mesh rest space: the first texel of the texture's last row, after the clip rows. */
float3 RestJoint(uint bone)
{
    uint width, height;
    _BoneTex.GetDimensions(width, height);
    return LOAD_TEXTURE2D_LOD(_BoneTex, uint2(bone * 3, height - 1), 0).xyz;
}

/**
 * Blends two rigid skinning matrices: rotations by normalized lerp the short way round, and the bone's rest joint
 * along the line between where the two poses put it, so limbs keep their length mid-fade as a matrix lerp would not.
 */
float3x4 BlendRigid(float3x4 from, float3x4 to, float t, float3 pivot)
{
    float4 a = RotationQuaternion(from);
    float4 b = RotationQuaternion(to);
    float4 q = normalize(lerp(a, dot(a, b) < 0.0 ? -b : b, t));
    float xx = q.x * q.x, yy = q.y * q.y, zz = q.z * q.z;
    float xy = q.x * q.y, xz = q.x * q.z, yz = q.y * q.z;
    float wx = q.w * q.x, wy = q.w * q.y, wz = q.w * q.z;
    float3x3 turn = float3x3(
        1.0 - 2.0 * (yy + zz), 2.0 * (xy - wz), 2.0 * (xz + wy),
        2.0 * (xy + wz), 1.0 - 2.0 * (xx + zz), 2.0 * (yz - wx),
        2.0 * (xz - wy), 2.0 * (yz + wx), 1.0 - 2.0 * (xx + yy));
    float3 joint = lerp(mul(from, float4(pivot, 1.0)), mul(to, float4(pivot, 1.0)), t);
    float3 moved = joint - mul(turn, pivot);
    return float3x4(
        float4(turn[0], moved.x),
        float4(turn[1], moved.y),
        float4(turn[2], moved.z));
}

/** A bone's skinning matrix for one body half, blended from the pose it fades out of. */
float3x4 BonePose(uint bone, BoneSide side)
{
    float3x4 pose = BoneMatrixAt(bone, side.frame);
    if (side.shown < 1.0)
    {
        pose = BlendRigid(BoneMatrixAt(bone, side.old), pose, side.shown, RestJoint(bone));
    }
    return pose;
}

/** Applies outer after inner, as 4x4 affine matrices. */
float3x4 Compose(float3x4 outer, float3x4 inner)
{
    float3x3 turn = (float3x3)outer;
    float3x3 turned = mul(turn, (float3x3)inner);
    float3 moved = mul(turn, float3(inner._m03, inner._m13, inner._m23)) + float3(outer._m03, outer._m13, outer._m23);
    return float3x4(float4(turned[0], moved.x), float4(turned[1], moved.y), float4(turned[2], moved.z));
}

/** Skins a vertex by its bones, or by the live pose when _PoseSlot is set. */
void ApplyBones(float4 boneIndex, float4 boneWeight, float time, inout float3 positionOS, inout float3 normalOS)
{
#ifdef UNITY_DOTS_INSTANCING_ENABLED
    if (_PoseSlot >= 0.0)
    {
        ApplyLivePose((uint)_PoseSlot, boneIndex, boneWeight, positionOS, normalOS);
        return;
    }
#endif
    BoneSide lower = BoneSideAt(_LowerClip, _LowerFade, time);
    BoneSide upper = BoneSideAt(_UpperClip, _UpperFade, time);
    float3x4 hips = BonePose(0, lower);
    float3 position = 0.0;
    float3 normal = 0.0;
    [unroll] for (uint i = 0; i < 4; i++)
    {
        float weight = boneWeight[i];
        if (weight == 0.0)
        {
            continue;
        }
        uint bone = (uint)(boneIndex[i] + 0.5);
        float3x4 pose;
        if (weight < 0.0)
        {
            pose = Compose(hips, BonePose(bone, upper));
        }
        else
        {
            pose = BonePose(bone, lower);
        }
        position += abs(weight) * mul(pose, float4(positionOS, 1.0));
        normal += abs(weight) * mul((float3x3)pose, normalOS);
    }
    positionOS = position;
    normalOS = normalize(normal);
}

#endif

#endif
