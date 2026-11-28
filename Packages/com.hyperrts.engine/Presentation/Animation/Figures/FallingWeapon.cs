using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// A weapon that left its dead figure's hand, drawn as one rigid piece: it flies from the hand to a landing a short
/// way aside, spinning to lie flat, then stays. Client only, with no physics; it is a pure function of the
/// figure's look seed and the handover.
/// </summary>
public struct FallingWeapon : IComponentData
{
    private const float Gravity = 9.81f;
    private const float FullTurn = 2f * math.PI;

    /// <summary>Clock time it left the hand.</summary>
    public float Since;

    /// <summary>Seconds it flies.</summary>
    public float Flight;

    /// <summary>World place of the mesh's centre as it leaves the hand, and where it lands.</summary>
    public float3 Start;

    public float3 Land;

    /// <summary>Upward speed it leaves the hand at.</summary>
    public float Lift;

    /// <summary>Rotation it lies in, a turn about the vertical.</summary>
    public quaternion Flat;

    /// <summary>The turn it undoes in flight, from its pose in the hand to <see cref="Flat"/>.</summary>
    public float3 SpinAxis;

    public float SpinAngle;

    /// <summary>The mesh's centre in its bind pose, which it turns about, and the figure's uniform scale.</summary>
    public float3 Pivot;

    public float Scale;

    /// <summary>True once it lies still, so it costs nothing more.</summary>
    public bool Landed;

    /// <summary>
    /// A weapon leaving the hand of a figure standing at <paramref name="figure"/>, carried by the bone whose skin is
    /// <paramref name="skin"/>, to a landing at the figure's ground level to one side of it.
    /// </summary>
    public static FallingWeapon Create(in float4x4 figure, in float4x4 skin, in AABB bounds, uint seed, float now)
    {
        var hand = math.mul(figure, skin);
        var scale = math.length(figure.c0.xyz);
        var side = math.normalizesafe(figure.c0.xz, new float2(1f, 0f));
        var random = Random.CreateFromIndex(seed);
        var rotation = quaternion.LookRotationSafe(math.normalize(hand.c2.xyz), math.normalize(hand.c1.xyz));
        var start = math.transform(hand, bounds.Center);
        var toss = random.NextFloat(0.4f, 0.9f) * (random.NextBool() ? 1f : -1f);
        var weapon = new FallingWeapon
        {
            Since = now,
            Start = start,
            Lift = random.NextFloat(0.5f, 1.5f),
            Flat = quaternion.RotateY(random.NextFloat(0f, FullTurn)),
            Pivot = bounds.Center,
            Scale = scale,
        };
        weapon.Land = new float3(start.x + side.x * toss, figure.c3.y + bounds.Extents.y * scale, start.z + side.y * toss);
        var drop = math.max(0f, 2f * Gravity * (start.y - weapon.Land.y));
        weapon.Flight = (weapon.Lift + math.sqrt(weapon.Lift * weapon.Lift + drop)) / Gravity;
        weapon.Spin(rotation, random.NextBool() ? 1 : 0);
        return weapon;
    }

    // The turn from the pose in the hand to lying flat, with a whole extra turn when asked.
    private void Spin(quaternion inHand, int extraTurns)
    {
        var turn = math.mul(inHand, math.conjugate(Flat)).value;
        turn = turn.w < 0f ? -turn : turn;
        var half = math.acos(math.clamp(turn.w, -1f, 1f));
        var sine = math.sin(half);
        SpinAxis = sine > 1e-4f ? turn.xyz / sine : math.up();
        SpinAngle = 2f * half + extraTurns * FullTurn;
    }

    /// <summary>The place <paramref name="now"/> puts the mesh at, as the transform of the entity that draws it.</summary>
    public LocalTransform Place(float now)
    {
        var t = math.clamp(now - Since, 0f, Flight);
        var u = Flight > 0f ? t / Flight : 1f;
        var center = Lands(now)
            ? Land
            : new float3(math.lerp(Start.x, Land.x, u), Start.y + Lift * t - 0.5f * Gravity * t * t, math.lerp(Start.z, Land.z, u));
        var rotation = math.mul(quaternion.AxisAngle(SpinAxis, SpinAngle * (1f - u)), Flat);
        return new LocalTransform { Position = center - math.mul(rotation, Pivot * Scale), Rotation = rotation, Scale = Scale };
    }

    public readonly bool Lands(float now) => now - Since >= Flight;
}
