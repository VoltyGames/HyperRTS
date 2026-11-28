using System.Collections.Generic;
using HyperRTS.Presentation.Animation.Bones;
using UnityEngine;

namespace HyperRTS.Editor.Animation.Bones;

/// <summary>
/// The skin matrices of every bone for every baked frame: the bone texture's pixels and the all-frame bounds. An
/// upper-body bone is written relative to the root bone (bone 0) of its own frame, so the shader can set the upper
/// body on the hips of whatever clip the legs play.
/// </summary>
internal sealed class BoneFrames
{
    private const int TexelsPerBone = 3;

    private readonly List<Matrix4x4[]> _frames = [];
    private bool[] _upper;

    /// <summary>Poses the rig at every frame of every plan, in order.</summary>
    public static BoneFrames Sample(BoneRig rig, List<ClipFrames> plans)
    {
        var frames = new BoneFrames { _upper = rig.UpperBones() };
        foreach (var plan in plans)
        {
            for (var i = 0; i < plan.Count; i++)
            {
                frames._frames.Add(rig.Pose(plan.Clip.source, plan.StepTime(i), plan.Clip.inPlace, plan.Clip.bothHands));
            }
        }

        return frames;
    }

    /// <summary>
    /// Half-float RGBA, a row per frame and three texels a bone holding the matrix's top three rows; upper-body bones
    /// relative to the root bone. One last row follows the frames, whose first texel per bone holds the bone's rest
    /// joint in mesh space (xyz), which the shader blends clips about.
    /// </summary>
    public Texture2D Texture(Matrix4x4[] binds)
    {
        var bones = binds.Length;
        var texture = new Texture2D(bones * TexelsPerBone, _frames.Count + 1, TextureFormat.RGBAHalf, false, true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
        };
        var pixels = new Color[bones * TexelsPerBone * (_frames.Count + 1)];
        for (var bone = 0; bone < bones; bone++)
        {
            var joint = binds[bone].inverse.MultiplyPoint3x4(Vector3.zero);
            pixels[(_frames.Count * bones + bone) * TexelsPerBone] = new Color(joint.x, joint.y, joint.z, 0f);
        }

        for (var frame = 0; frame < _frames.Count; frame++)
        {
            var onRoot = _frames[frame][0].inverse;
            for (var bone = 0; bone < bones; bone++)
            {
                var m = _upper[bone] ? onRoot * _frames[frame][bone] : _frames[frame][bone];
                for (var k = 0; k < TexelsPerBone; k++)
                {
                    pixels[(frame * bones + bone) * TexelsPerBone + k] = new Color(m[k, 0], m[k, 1], m[k, 2], m[k, 3]);
                }
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, false);
        return texture;
    }

    /// <summary>Where the meshes reach over every frame, skinned as the shader does.</summary>
    public Bounds Bounds(IEnumerable<Mesh> meshes)
    {
        var bounds = new Bounds();
        var first = true;
        var indices = new List<Vector4>();
        var weights = new List<Vector4>();
        foreach (var mesh in meshes)
        {
            var vertices = mesh.vertices;
            mesh.GetUVs(BoneAnimatedAuthoring.IndexChannel, indices);
            mesh.GetUVs(BoneAnimatedAuthoring.WeightChannel, weights);
            foreach (var pose in _frames)
            {
                for (var v = 0; v < vertices.Length; v++)
                {
                    var point = Skinned(pose, vertices[v], indices[v], weights[v]);
                    if (first)
                    {
                        bounds = new Bounds(point, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(point);
                    }
                }
            }
        }

        return bounds;
    }

    private static Vector3 Skinned(Matrix4x4[] pose, Vector3 vertex, Vector4 indices, Vector4 weights)
    {
        var point = Vector3.zero;
        for (var i = 0; i < 4; i++)
        {
            var weight = Mathf.Abs(weights[i]);
            if (weight > 0f)
            {
                point += weight * pose[(int)indices[i]].MultiplyPoint3x4(vertex);
            }
        }

        return point;
    }
}
