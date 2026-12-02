using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Rendering;
using Unity.Scenes;
using Object = UnityEngine.Object;

namespace HyperRTS.Editor.Maps.Views;

/// <summary>
/// Streams the open scene's SubScenes into the editor world and ticks it until entities are loaded and drawing
/// has settled, so a capture shows them even when the editor is unfocused.
/// </summary>
public static class MapSubScenes
{
    /// <summary>Generous bound: streaming, spawning and render registration take a few dozen updates.</summary>
    private const int MaxUpdates = 600;

    /// <summary>Updates the drawn entity count must hold for before the map counts as settled.</summary>
    private const int SettledUpdates = 10;

    public static void Load()
    {
        var world = World.DefaultGameObjectInjectionWorld
            ?? throw new InvalidOperationException("HyperRTS: no editor world to stream the map's SubScene into.");
        var flags = SceneLoadFlags.BlockOnImport | SceneLoadFlags.BlockOnStreamIn;
        var subScenes = Object.FindObjectsByType<SubScene>();
        foreach (var subScene in subScenes)
        {
            SceneSystem.LoadSceneAsync(world.Unmanaged, subScene.SceneGUID, new SceneSystem.LoadParameters { Flags = flags });
        }

        using var unregistered = world.EntityManager.CreateEntityQuery(new EntityQueryDesc
        {
            All = [ComponentType.ReadOnly<MaterialMeshInfo>()],
            None = [ComponentType.ChunkComponentReadOnly<EntitiesGraphicsChunkInfo>()],
        });
        using var drawn = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<MaterialMeshInfo>());
        var (lastCount, steady) = (-1, 0);
        for (var i = 0; i < MaxUpdates; i++)
        {
            world.Update();
            var count = drawn.CalculateEntityCount();
            steady = count == lastCount ? steady + 1 : 0;
            lastCount = count;
            if (Unloaded(world.Unmanaged, subScenes).Count == 0 && unregistered.IsEmpty && steady >= SettledUpdates)
            {
                return;
            }
        }

        throw new InvalidOperationException(
            $"HyperRTS: after {MaxUpdates} editor world updates, {Stuck(world, subScenes, unregistered)}.");
    }

    /// <summary>The names of <paramref name="subScenes"/> that <paramref name="world"/> hasn't finished streaming in.</summary>
    public static List<string> Unloaded(WorldUnmanaged world, SubScene[] subScenes)
    {
        var names = new List<string>();
        foreach (var subScene in subScenes)
        {
            var scene = SceneSystem.GetSceneEntity(world, subScene.SceneGUID);
            if (scene == Entity.Null || !SceneSystem.IsSceneLoaded(world, scene))
            {
                names.Add(subScene.name);
            }
        }

        return names;
    }

    private static string Stuck(World world, SubScene[] subScenes, EntityQuery unregistered)
    {
        var waiting = Unloaded(world.Unmanaged, subScenes);
        if (waiting.Count > 0)
        {
            return $"SubScenes {string.Join(", ", waiting)} didn't load";
        }

        return unregistered.IsEmpty ? "the drawn entities kept changing" : "entity rendering didn't register every mesh";
    }
}
