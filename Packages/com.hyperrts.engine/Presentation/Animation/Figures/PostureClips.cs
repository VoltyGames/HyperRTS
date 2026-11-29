using System;
using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>Names of one bone clip for each posture.</summary>
[Serializable]
public struct PostureClips
{
    public string stand;
    public string crouch;
    public string prone;

    public readonly string For(Posture posture) => posture switch
    {
        Posture.Crouch => crouch,
        Posture.Prone => prone,
        _ => stand,
    };
}
