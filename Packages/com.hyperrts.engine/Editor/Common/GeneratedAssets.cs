using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HyperRTS.Editor.Common;

/// <summary>The <c>Generated</c> label on assets a tool writes from a source, so they show as never to be hand-edited.</summary>
public static class GeneratedAssets
{
    public const string Label = "Generated";

    public static void Mark(string path) => Mark(Load(path));

    public static void Mark(Object asset)
    {
        var labels = AssetDatabase.GetLabels(asset);
        if (!labels.Contains(Label))
        {
            AssetDatabase.SetLabels(asset, labels.Append(Label).ToArray());
        }
    }

    // Copies into the asset already at the path, so it stays the same object: replacing it would leave prefabs that
    // nest a figure holding a dead reference until they reimport.
    public static string Write(Object made, string path)
    {
        var asset = AssetDatabase.LoadMainAssetAtPath(path);
        if (asset != null && asset.GetType() == made.GetType())
        {
            var assetName = asset.name;
            EditorUtility.CopySerialized(made, asset);
            asset.name = assetName;
            EditorUtility.SetDirty(asset);
            Object.DestroyImmediate(made);
        }
        else
        {
            AssetDatabase.CreateAsset(made, path);
            asset = AssetDatabase.LoadMainAssetAtPath(path);
        }

        GeneratedAssets.Mark(asset);

        return path;
    }

    // Write copies into the loaded assets, which leaves their GPU copies at the old bake; unloading the saved meshes
    // and textures makes the next use read the new ones from disk.
    public static void ReloadDrawnAssets(IEnumerable<string> paths)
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

    public static bool IsMarked(string path) => AssetDatabase.GetLabels(Load(path)).Contains(Label);

    private static Object Load(string path) =>
        AssetDatabase.LoadMainAssetAtPath(path).OrThrow($"HyperRTS: no asset at {path}.");
}
