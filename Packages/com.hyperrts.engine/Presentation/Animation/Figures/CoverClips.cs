using System;
using System.Collections.Generic;
using UnityEngine;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>The whole-body clips of a crouched member holding cover.</summary>
[Serializable]
public struct CoverClips
{
    [Tooltip("Loop in cover while its squad is under no fire; a figure picks one and picks again after a while.")]
    public List<string> idle;

    [Tooltip("Loops in cover while its squad is under fire, looking for the shooter.")]
    public string peek;
}
