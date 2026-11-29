using System;
using HyperRTS.Presentation.Animation.Bones;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The clips and bone texture of one bone-animated renderer, to read the skinning matrices it draws on the CPU.</summary>
internal readonly struct PartPose
{
    private static readonly int BoneTextureId = Shader.PropertyToID("_BoneTex");
    private static readonly int FadeTimeId = Shader.PropertyToID("_BoneFadeTime");

    private readonly BoneTexture _bones;
    private readonly float _fadeTime;
    private readonly LowerClip _lower;
    private readonly UpperClip _upper;
    private readonly LowerFade _lowerFade;
    private readonly UpperFade _upperFade;

    public PartPose(EntityManager entities, Entity part)
    {
        var meshInfo = entities.GetComponentData<MaterialMeshInfo>(part);
        var material = entities.GetSharedComponent<RenderMeshArray>(part).GetMaterial(meshInfo);
        if (material == null || material.GetTexture(BoneTextureId) is not Texture2D texture)
        {
            throw new InvalidOperationException(
                $"Part '{entities.GetName(part)}' has no material with a bone texture to take its pose from.");
        }

        _bones = new BoneTexture(texture);
        _fadeTime = material.GetFloat(FadeTimeId);
        _lower = entities.GetComponentData<LowerClip>(part);
        _upper = entities.GetComponentData<UpperClip>(part);
        _lowerFade = entities.GetComponentData<LowerFade>(part);
        _upperFade = entities.GetComponentData<UpperFade>(part);
    }

    /// <summary>Seconds between the rows of the lower clip.</summary>
    public float Step => _lower.Clip.FrameStep;

    /// <summary>Every bone's skinning matrix at clock time <paramref name="time"/>.</summary>
    public NativeArray<float4x4> Skins(ref Ragdoll ragdoll, float time)
    {
        var skins = new NativeArray<float4x4>(ragdoll.BoneCount, Allocator.Temp);
        ragdoll.Skins(_bones, Lower(time), Upper(time), skins);
        return skins;
    }

    /// <summary>One bone's skinning matrix at clock time <paramref name="time"/>.</summary>
    public float4x4 Skin(ref Ragdoll ragdoll, int bone, float time) =>
        ragdoll.Skin(bone, _bones, Lower(time), Upper(time));

    private BoneSide Lower(float time) => BoneSide.At(_lower.Clip, _lowerFade.Fade, time, _fadeTime);

    private BoneSide Upper(float time) => BoneSide.At(_upper.Clip, _upperFade.Fade, time, _fadeTime);
}
