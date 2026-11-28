using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HyperRTS.Editor.Common;
using HyperRTS.Editor.Rendering;
using HyperRTS.Presentation.Animation.Bones;
using HyperRTS.Simulation.Common.Authoring;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HyperRTS.Editor.Animation.Bones;

/// <summary>
/// One rig, its clips and the meshes skinned to it, baked into a shared bone texture, clip table and part meshes
/// in <c>Generated/</c>. Each socket bakes as a bone of its own after the skeleton's.
/// </summary>
[CreateAssetMenu(menuName = HyperRTSMenu.Animation + "Bone Animation Set", fileName = "BoneAnimationSet")]
[HelpURL(HyperRTSDocs.Presentation)]
public class BoneAnimationSet : ScriptableObject, IAnimationSet
{
    internal const string GeneratedFolder = "Generated";

    [Serializable]
    public class Clip
    {
        [Tooltip("Name game code plays the clip by.")]
        public string name;

        [Tooltip("The animation clip to sample on the rig; a humanoid rig retargets clips from other humanoid models.")]
        public AnimationClip source;

        [Tooltip("Loops; off plays once and holds the last frame.")]
        public bool loop = true;

        [Tooltip("Removes the root bone's ground travel, so a clip with root motion plays on the spot; its height and sway stay. The table keeps that travel as the clip's ground speed.")]
        public bool inPlace;

        [Tooltip("Plays this many times faster; over 1 bakes fewer frames.")]
        [Min(0.1f)]
        public float speed = 1f;

        [Tooltip("Both hands hold the gear: every socket with a support swings its gear so the support meets the other hand. Off where a hand lets go, as in a reload, a throw or a fall.")]
        public bool bothHands;
    }

    [Serializable]
    public class Part
    {
        [Tooltip("Name of the mesh asset, after the set's: <Set>_<Part>.")]
        public string name;

        [Tooltip("The model holding the mesh; empty takes it from the rig.")]
        public GameObject model;

        [Tooltip("Nodes of the model merged into this one mesh, such as a soldier's body, head and gear: skinned meshes bound to the rig's skeleton, or plain meshes when Socket is set. They share one material.")]
        public List<string> nodes = [];

        [Tooltip("Empty for a skinned mesh. Else the socket a plain mesh, such as a weapon, sits at, its origin on the socket's node.")]
        public string socket;

        [Tooltip("Empty for none. Else the socket a plain mesh also bakes at, as <Set>_<Part>_Slung, where it rides while the hands hold action gear, such as a rifle slung on the back.")]
        public string sling;
    }

    [Serializable]
    public class Socket
    {
        [Tooltip("Name a part asks the socket by.")]
        public string name;

        [Tooltip("A node of the rig: a skeleton bone, or an empty under one where gear sits, such as a rifle's grip in the right hand. Gear follows the bone.")]
        public string node;

        [Tooltip("Empty for gear held in one hand. Else a node under Node where the other hand holds the gear, such as a rifle's handguard: in clips held in both hands the gear swings about Node so this node meets Support Hand.")]
        public string support;

        [Tooltip("The other hand's bone, which Support meets.")]
        public string supportHand;
    }

    /// <summary>A rig bone standing for one human body part.</summary>
    [Serializable]
    public struct HumanBone
    {
        public HumanBodyBones part;
        public string bone;
    }

    [Tooltip("The rig model: the skeleton, the socket nodes and the parts that name no model.")]
    public GameObject rig;

    [Tooltip("The node of the rig holding the skinned mesh whose bones and bind poses every skinned part shares.")]
    public string skeleton;

    public List<Part> parts = [];

    public List<Clip> clips = [];

    [Tooltip("Top bone of the skeleton, such as the hips, and its first bone. Clips play on its parent, in place clips lose its ground travel, and the upper body rides on it.")]
    public string rootBone;

    [Tooltip("Bone at the root of the upper body, which plays its own clip; the bones below it join it.")]
    public string upperRoot;

    public List<Socket> sockets = [];

    [Tooltip("Bodies a dying figure falls as, the root body first; empty for none. The context menu fills them from a humanoid avatar or Human Bones.")]
    public List<RagdollBodyEntry> ragdoll = [];

    [Tooltip("The rig bone for each human body part, for filling the ragdoll on a rig without a humanoid avatar.")]
    public List<HumanBone> humanBones = [];

    [Tooltip("When the ragdoll takes over from the fall clip, how blasts throw it and when it comes to rest.")]
    public RagdollTuning ragdollTuning = RagdollTuning.Default;

    [Tooltip("Frames per second sampled.")]
    [Min(1f)]
    public float fps = 30f;

    [Tooltip("Mesh LOD levels Unity generates below each part mesh, switched by the size rule (MeshLods); 0 for none. The vertices stay, so the bone texture still finds them.")]
    [Range(0, 8)]
    public int meshLods;

    public string Folder => $"{Path.GetDirectoryName(AssetDatabase.GetAssetPath(this))}/{GeneratedFolder}".Replace('\\', '/');

    public string TexturePath => $"{Folder}/{name}_Bones.asset";

    public string TablePath => $"{Folder}/{name}_Clips.asset";

    public string MeshPath(Part part) => $"{Folder}/{name}_{part.name}.asset";

    public string SlungMeshPath(Part part) => $"{Folder}/{name}_{part.name}_Slung.asset";

    /// <summary>Samples every clip on the rig and writes the generated assets; returns their paths.</summary>
    [ContextMenu("Bake")]
    public List<string> Bake()
    {
        Check();
        var plans = clips.Select(clip => new ClipFrames(clip, fps)).ToList();
        var frames = plans.Sum(plan => plan.Count);
        if (frames > AnimationSetBake.MaxTextureSize)
        {
            throw new InvalidOperationException($"Bone set '{name}' needs {frames} rows, over the {AnimationSetBake.MaxTextureSize} texture limit.");
        }

        Directory.CreateDirectory(Folder);
        using var posed = new BoneRig(rig, skeleton, upperRoot, rootBone, sockets);
        var slung = parts.Where(part => !string.IsNullOrEmpty(part.sling)).ToList();
        var paths = parts.Select(MeshPath).Concat(slung.Select(SlungMeshPath)).ToList();
        var meshes = parts.Select(part => MakeMesh(posed, part, part.socket))
            .Concat(slung.Select(part => MakeMesh(posed, part, part.sling))).ToList();
        var bones = posed.BoneNames();
        var pose = BoneFrames.Sample(posed, plans);

        var table = MakeTable(posed, plans, bones, pose.Bounds(meshes));
        new RagdollBake(name, ragdoll, ragdollTuning).Write(posed, table);
        var written = new List<string>
        {
            Write(pose.Texture(posed.BindPoses()), TexturePath),
            Write(table, TablePath),
        };
        for (var i = 0; i < meshes.Count; i++)
        {
            meshes[i].name = Path.GetFileNameWithoutExtension(paths[i]);
            written.Add(Write(meshes[i], paths[i]));
        }

        AssetDatabase.SaveAssets();
        ReloadDrawnAssets(written);
        return written;
    }

    // Write copies into the loaded assets, which leaves their GPU copies at the old bake; unloading the saved meshes
    // and textures makes the next use read the new ones from disk.
    private static void ReloadDrawnAssets(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset is Mesh or Texture)
            {
                Resources.UnloadAsset(asset);
            }
        }
    }

    /// <summary>Replaces the ragdoll with eleven bodies on a humanoid rig's pelvis, spine, head, arms and legs.</summary>
    [ContextMenu("Fill ragdoll from rig")]
    public void FillRagdoll()
    {
        var bodies = new HumanRagdoll(this).Build();
        Undo.RecordObject(this, "Fill ragdoll from rig");
        ragdoll = bodies;
        EditorUtility.SetDirty(this);
    }

    private Mesh MakeMesh(BoneRig posed, Part part, string socketName)
    {
        var model = part.model != null ? part.model : rig;
        Func<string, Mesh> build = node => posed.Meshes.SkinnedMesh(model, node);
        if (!string.IsNullOrEmpty(socketName))
        {
            var socket = sockets.Find(candidate => candidate.name == socketName)
                ?? throw new InvalidOperationException($"Bone set '{name}' part '{part.name}' names socket '{socketName}', which the set lacks.");
            build = node => posed.Meshes.AttachedMesh(model, node, socket.node);
        }

        var mesh = BoneMesh.Merge(part.nodes.Select(build).ToList());
        if (meshLods > 0)
        {
            MeshLodUtility.GenerateMeshLods(mesh, default, meshLods);
            MeshLods.UseSizeRule(mesh);
        }

        return mesh;
    }

    private BoneClipTable MakeTable(BoneRig posed, List<ClipFrames> plans, List<string> bones, Bounds bounds)
    {
        var table = CreateInstance<BoneClipTable>();
        table.bones = bones;
        table.frames = plans.Sum(plan => plan.Count);
        table.boundsMin = bounds.min;
        table.boundsMax = bounds.max;
        var start = 0;
        foreach (var plan in plans)
        {
            var ground = plan.Clip.inPlace ? posed.GroundSpeed(plan.Clip.source, plan.Clip.speed) : 0f;
            table.clips.Add(plan.AsClip(start, fps, ground));
            start += plan.Count;
        }

        return table;
    }

    private void RequirePiece(bool present, string piece)
    {
        if (!present)
        {
            throw new InvalidOperationException($"Bone set '{name}' needs {piece}.");
        }
    }

    private void Check()
    {
        RequirePiece(rig != null, "a rig");
        RequirePiece(!string.IsNullOrEmpty(skeleton), "a skeleton node");
        RequirePiece(parts.Count > 0, "parts");
        RequirePiece(clips.Count > 0, "clips");
        RequirePiece(!string.IsNullOrEmpty(upperRoot), "an upper root bone");
        RequirePiece(!string.IsNullOrEmpty(rootBone), "a root bone");

        var empty = parts.Find(part => string.IsNullOrEmpty(part.name) || part.nodes.Count == 0);
        if (empty != null)
        {
            throw new InvalidOperationException($"Bone set '{name}' has a part without a name or nodes.");
        }

        var loose = parts.Find(part => !string.IsNullOrEmpty(part.sling) && string.IsNullOrEmpty(part.socket));
        if (loose != null)
        {
            throw new InvalidOperationException($"Bone set '{name}' part '{loose.name}' has a sling but no socket: only gear on a socket slings.");
        }

        var missing = clips.Find(clip => clip.source == null || string.IsNullOrEmpty(clip.name));
        if (missing != null)
        {
            throw new InvalidOperationException($"Bone set '{name}' has a clip without a name or a source clip.");
        }
    }

    // Copies into the asset already at the path, so it stays the same object: replacing it would leave prefabs that
    // nest a figure holding a dead reference until they reimport.
    private static string Write(Object made, string path)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset != null && asset.GetType() == made.GetType())
        {
            var assetName = asset.name;
            EditorUtility.CopySerialized(made, asset);
            asset.name = assetName;
            EditorUtility.SetDirty(asset);
            DestroyImmediate(made);
        }
        else
        {
            AssetDatabase.CreateAsset(made, path);
            asset = AssetDatabase.LoadMainAssetAtPath(path);
        }

        GeneratedAssets.Mark(asset);

        return path;
    }
}
