using Unity.Collections;
using Unity.Mathematics;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// How far a squad's figures may differ in size, fabric tint and dust. Each figure's look is seeded from its squad's
/// spawn number and its index, so every client and a replay show the same soldiers.
/// </summary>
public struct FigureVariety
{
    /// <summary>Smallest and largest uniform scale.</summary>
    public float2 Scale;

    /// <summary>Most the fabric's value moves either way, as a share of it.</summary>
    public float ValueShift;

    /// <summary>Most the fabric's hue turns either way, 1 a full circle.</summary>
    public float HueShift;

    /// <summary>Least and most dust, the dust level of the LitTeam grime.</summary>
    public float2 Dust;

    /// <summary>
    /// The look of figure <paramref name="index"/>, drawing from <paramref name="pool"/> the first mesh after a seeded
    /// start that no earlier figure took (listed in <paramref name="taken"/>), or the start once the pool is spent.
    /// </summary>
    public readonly FigureLook Roll(int spawnNumber, int index, NativeArray<BodyMesh> pool, NativeList<int> taken)
    {
        var seed = math.hash(new int2(spawnNumber, index));
        var random = Random.CreateFromIndex(seed);
        var start = random.NextInt(int.MaxValue);
        return new FigureLook
        {
            Seed = seed,
            Pick = pool.Length > 0 ? Pick(start, pool, taken) : 0,
            Scale = random.NextFloat(Scale.x, Scale.y),
            Tint = new float2(random.NextFloat(-ValueShift, ValueShift), random.NextFloat(-HueShift, HueShift)),
            Dust = random.NextFloat(Dust.x, Dust.y),
        };
    }

    private static int Pick(int start, NativeArray<BodyMesh> pool, NativeList<int> taken)
    {
        for (var step = 0; step < pool.Length; step++)
        {
            var at = (start + step) % pool.Length;
            if (!taken.Contains(pool[at].Mesh))
            {
                taken.Add(pool[at].Mesh);
                return at;
            }
        }

        return start % pool.Length;
    }
}
