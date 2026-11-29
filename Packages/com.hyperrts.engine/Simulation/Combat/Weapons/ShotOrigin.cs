using Unity.Mathematics;

namespace HyperRTS.Simulation.Combat.Weapons;

/// <summary>
/// Where one round leaves from and where its hit counts from for directional armor, in world space. It
/// <paramref name="AtMuzzle"/> when it leaves from a modelled point, a muzzle or a firing port, where the fire cue plays.
/// </summary>
public readonly record struct ShotOrigin(float3 Launch, float3 Hit, bool AtMuzzle)
{
    /// <summary>A round fired out of a container's port leaves from the port itself.</summary>
    public static ShotOrigin FromPort(float3 port) => new(port, port, true);
}
