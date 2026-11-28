using HyperRTS.Presentation.Animation.Bones;
using NUnit.Framework;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Tests.Animation.Bones;

/// <summary>How a fade between two bone poses moves a joint.</summary>
public class BoneBlendTests
{
    [Test]
    public void FadeBetweenTurnedPoses_KeepsTheJointOnTheLineBetweenThem()
    {
        var pivot = new float3(0f, 1f, 0.5f);
        var from = new float4x4(quaternion.RotateX(0f), new float3(0.2f, 0f, 0f));
        var to = new float4x4(quaternion.RotateX(math.radians(150f)), new float3(0.2f, 1f, 0f));

        var middle = BoneTexture.BlendRigid(from, to, 0.5f, pivot);

        var expected = (math.transform(from, pivot) + math.transform(to, pivot)) * 0.5f;
        Assert.AreEqual(0f, math.distance(expected, math.transform(middle, pivot)), 1e-4f);
    }
}
