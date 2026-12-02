using HyperRTS.Simulation.Common;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HyperRTS.Presentation.Quality;

/// <summary>
/// The terrain shader's detail level, as global keywords, and the water's as one global float. No keyword and an unset
/// float mean Ultra, so edit mode and map view captures, which run without the game, render the full ground.
/// </summary>
public static partial class TerrainDetail
{
    /// <summary>Low: one sample per layer texture, no far sample.</summary>
    public const string SimpleKeyword = "_TERRAIN_SIMPLE";

    /// <summary>Medium: hex tiling without the far sample.</summary>
    public const string NoFarKeyword = "_TERRAIN_NO_FAR";

    /// <summary>High: hex tiling, far sample, micro detail and triplanar slopes, without parallax.</summary>
    public const string NoParallaxKeyword = "_TERRAIN_NO_PARALLAX";

    private static readonly GlobalKeyword Simple = GlobalKeyword.Create(SimpleKeyword);
    private static readonly GlobalKeyword NoFar = GlobalKeyword.Create(NoFarKeyword);
    private static readonly GlobalKeyword NoParallax = GlobalKeyword.Create(NoParallaxKeyword);

    // Water drops its bank foam and pier wakes at Low, the same level the terrain goes simple.
    private static readonly int GroundSimpleId = Shader.PropertyToID("_HyperRTSGroundSimple");

    /// <summary>Sets the one keyword <paramref name="level"/> needs and clears the others.</summary>
    internal static void SetKeywords(TerrainQuality level)
    {
        var keyword = KeywordFor(level);
        Shader.SetKeyword(Simple, keyword == SimpleKeyword);
        Shader.SetKeyword(NoFar, keyword == NoFarKeyword);
        Shader.SetKeyword(NoParallax, keyword == NoParallaxKeyword);
        Shader.SetGlobalFloat(GroundSimpleId, keyword == SimpleKeyword ? 1f : 0f);
    }

    /// <summary>The one keyword a level sets, or null for Ultra, which is the shader's full path.</summary>
    public static string KeywordFor(TerrainQuality level) => level switch
    {
        TerrainQuality.Low => SimpleKeyword,
        TerrainQuality.Medium => NoFarKeyword,
        TerrainQuality.High => NoParallaxKeyword,
        TerrainQuality.Ultra => null,
        _ => throw new System.ArgumentOutOfRangeException(nameof(level), level, "HyperRTS: unknown ground level."),
    };

    // Global keywords outlive Play mode in the editor.
    [OnEnteringPlayMode]
    private static void ResetKeywords() => SetKeywords(PresentationQuality.Default.Ground);
}
