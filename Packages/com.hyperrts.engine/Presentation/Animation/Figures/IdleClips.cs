using System;
using System.Collections.Generic;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>Names of the idle clips of one posture, by how alert the squad is. Each list holds one or more.</summary>
[Serializable]
public struct IdleClips
{
    [Tooltip("Played while the squad has not fought lately.")]
    public List<string> relaxed;

    [Tooltip("Played while the squad has fired or taken fire within the set's alert seconds.")]
    public List<string> alert;

    [Tooltip("Played while the squad's suppression is at or over the pinned level.")]
    public List<string> pinned;

    public readonly List<string> For(IdleState state) => state switch
    {
        IdleState.Alert => alert,
        IdleState.Pinned => pinned,
        _ => relaxed,
    };
}
