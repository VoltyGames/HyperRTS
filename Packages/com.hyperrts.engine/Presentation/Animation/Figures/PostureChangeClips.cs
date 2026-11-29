using System;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The whole-body clips played once as a halted figure moves between postures.</summary>
[Serializable]
public struct PostureChangeClips
{
    public string standToCrouch;
    public string crouchToStand;

    [Tooltip("Played going prone from standing or crouching.")]
    public string toProne;

    [Tooltip("Played getting up from prone, standing or crouching.")]
    public string fromProne;
}
