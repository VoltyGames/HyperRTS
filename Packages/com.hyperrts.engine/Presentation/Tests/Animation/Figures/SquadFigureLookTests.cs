using System.Linq;
using HyperRTS.Presentation.Animation.Figures;
using HyperRTS.Presentation.Rendering.LitTeam;
using HyperRTS.Simulation.Common;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace HyperRTS.Presentation.Tests.Animation.Figures;

/// <summary>Each figure's body mesh, size, fabric tint and dust, seeded from its squad's spawn number.</summary>
public class SquadFigureLookTests : SquadFigureFixture
{
    private static readonly FigureVariety Variety = new()
    {
        Scale = new float2(0.9f, 1.1f), ValueShift = 0.1f, HueShift = 0.05f, Dust = new float2(0.1f, 0.5f),
    };

    [Test]
    public void Looks_TheSameSpawnNumberGivesTheSameSquad()
    {
        Dress(_squad, _figures, 12);
        var first = _figures;
        var second = Squad(4);
        Dress(second, _figures, 12);

        RunLooks();

        for (var i = 0; i < first.Length; i++)
        {
            Assert.AreEqual(Mesh(first[i]), Mesh(_figures[i]), $"member {i} mesh");
            Assert.AreEqual(Scale(first[i]), Scale(_figures[i]), $"member {i} scale");
            Assert.AreEqual(Tint(first[i]), Tint(_figures[i]), $"member {i} tint");
            Assert.AreEqual(Dust(first[i]), Dust(_figures[i]), $"member {i} dust");
            Assert.That(Scale(first[i]), Is.InRange(0.9f, 1.1f));
            Assert.That(math.abs(Tint(first[i]).x), Is.LessThanOrEqualTo(0.1f));
        }

        Assert.IsFalse(_em.IsComponentEnabled<NewFigures>(second), "a squad takes its looks once");
    }

    [TestCase(4, 4)]
    [TestCase(2, 2)]
    [TestCase(1, 1)]
    public void Looks_MembersDrawDifferentMeshesWhileThePoolAllows(int poolSize, int distinct)
    {
        Dress(_squad, _figures, poolSize);

        RunLooks();

        var meshes = _figures.Select(Mesh).ToArray();
        Assert.AreEqual(distinct, meshes.Distinct().Count());
        Assert.That(meshes, Is.All.InRange(-poolSize, -1), "every mesh is from the pool");
    }

    [Test]
    public void Looks_WaitForTheSpawnNumber()
    {
        Dress(_squad, _figures, 4);
        _em.SetComponentData(_squad, new SpawnNumber());

        RunLooks();

        Assert.IsTrue(_em.IsComponentEnabled<NewFigures>(_squad));
        Assert.AreEqual(1f, Scale(_figures[0]));
    }

    // Each figure's part as a body drawing one of poolSize meshes, numbered -1 down as render mesh array indices are.
    private void Dress(Entity squad, Entity[] figures, int poolSize)
    {
        var setup = _em.GetComponentData<SquadFigures>(squad);
        setup.Variety = Variety;
        _em.SetComponentData(squad, setup);
        foreach (var figure in figures)
        {
            var pool = _em.AddBuffer<BodyMesh>(figure);
            for (var i = 1; i <= poolSize; i++)
            {
                pool.Add(new BodyMesh { Mesh = -i });
            }

            _em.AddComponentData(figure, new FabricTint());
            _em.AddComponentData(figure, new GrimeLevels());
        }
    }

    private void RunLooks()
    {
        _kit.World.GetOrCreateSystem<SquadFigureLookSystem>().Update(_kit.World.Unmanaged);
        _em.CompleteAllTrackedJobs();
    }

    private int Mesh(Entity part) => _em.GetComponentData<MaterialMeshInfo>(part).Mesh;

    private float Scale(Entity part) => _em.GetComponentData<LocalTransform>(part).Scale;

    private float2 Tint(Entity part) => _em.GetComponentData<FabricTint>(part).Value;

    private float Dust(Entity part) => _em.GetComponentData<GrimeLevels>(part).Value.x;
}
