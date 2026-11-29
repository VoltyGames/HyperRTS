using System;
using HyperRTS.Simulation.Common.Infantry;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The whole-body clip a member plays while it does an action.</summary>
[Serializable]
public struct ActionClip
{
    public MemberAction action;

    [Tooltip("Name of the bone clip.")]
    public string clip;
}
