using UnityEngine;

namespace HyperRTS.Editor.Animation.Bones;

/// <summary>
/// A socket or a part's muzzle baked as a bone: its name, the rig node it swings with, the skeleton bone carrying it
/// and, for gear held in both hands, where the other hand holds it. A muzzle sits at <see cref="Local"/> in its
/// socket node's frame, where the part's mesh coordinates are; a socket's is the identity.
/// </summary>
internal readonly record struct SocketBone(
    string Name, Transform Node, int Carrier, Transform Support, Transform Hand, Matrix4x4 Local, Matrix4x4 Bind)
{
    /// <summary>The node's world matrix, swung about its origin so the support points at the other hand when both hands hold the gear.</summary>
    public Matrix4x4 Placed(bool bothHands)
    {
        var placed = Node.localToWorldMatrix * Local;
        if (!bothHands || Support == null)
        {
            return placed;
        }

        var grip = Node.position;
        var swing = Quaternion.FromToRotation(Support.position - grip, Hand.position - grip);
        return Matrix4x4.Translate(grip) * Matrix4x4.Rotate(swing) * Matrix4x4.Translate(-grip) * placed;
    }
}
