using System;
using HyperRTS.Simulation.Common.Infantry;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The idle clips of each posture.</summary>
[Serializable]
public struct PostureIdles
{
    public IdleClips stand;
    public IdleClips crouch;
    public IdleClips prone;

    public readonly IdleClips For(Posture posture) => posture switch
    {
        Posture.Crouch => crouch,
        Posture.Prone => prone,
        _ => stand,
    };
}
