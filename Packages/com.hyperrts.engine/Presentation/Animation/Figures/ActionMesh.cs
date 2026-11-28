using System;
using HyperRTS.Simulation.Common.Infantry;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The mesh a figure renderer draws while its figure does one action.</summary>
[Serializable]
public struct ActionMesh
{
    public MemberAction action;

    [Tooltip("The part mesh drawn while the figure does the action, such as a tool in the hand or the weapon slung on the back.")]
    public Mesh mesh;
}
