using Unity.Entities;
using Unity.Mathematics;
using Unity.Netcode;

namespace HyperRTS.Simulation.Common.Infantry;

/// <summary>How hard incoming fire keeps a squad's heads down.</summary>
public enum SuppressionLevel : byte
{
    Steady,
    Suppressed,
    Pinned,
}

/// <summary>
/// A squad's suppression from 0 to 1: it rises with the fire that lands on the squad and falls once the fire has
/// stopped for <see cref="SquadRules.DecayDelay"/> seconds. <see cref="SquadRules"/> turns it into a level.
/// </summary>
public struct Suppression : IComponentData
{
    [GhostField(Quantization = 100)] public float Value;

    /// <summary>Server only: seconds since the last fire landed.</summary>
    [GhostField(SendData = false)] public float Quiet;

    public void Add(float amount)
    {
        Value = math.saturate(Value + amount);
        Quiet = 0f;
    }

    public void Decay(in SquadRules rules, float deltaTime)
    {
        Quiet += deltaTime;
        if (Quiet > rules.DecayDelay)
        {
            Value = math.max(0f, Value - rules.DecayRate * deltaTime);
        }
    }

    public void Clear()
    {
        Value = 0f;
        Quiet = 0f;
    }
}
