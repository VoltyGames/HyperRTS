using Unity.Entities;

namespace HyperRTS.Simulation.Common.Infantry;

/// <summary>
/// Multipliers a squad's state sets each frame on its speed, rate of fire and the damage it takes (1 is normal).
/// A speed of 0 freezes the squad where it stands and keeps its orders.
/// </summary>
public struct Pace : IComponentData
{
    public float Speed;
    public float FireRate;
    public float DamageTaken;

    public static Pace Normal => new() { Speed = 1f, FireRate = 1f, DamageTaken = 1f };
}
