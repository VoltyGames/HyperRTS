using HyperRTS.Simulation.Auras;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Death;
using HyperRTS.Simulation.Movement;
using HyperRTS.Simulation.Navigation.Spatial;
using HyperRTS.Simulation.Stats;
using HyperRTS.Simulation.Vision;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Simulation.Tests.Auras;

/// <summary>Area auras: who they affect, presence, bonuses, healing, damage, no stacking.</summary>
public class AuraTests : SimulationFixture
{
    private Entity SpawnAura(byte owner, float3 position, string name, Aura aura, params StatModifier[] bonuses)
    {
        var source = World.SpawnBuilding(owner, position, new float2(2f, 2f));
        var id = EntityInfo.TypeIdFromName(name);
        for (var i = 0; i < bonuses.Length; i++)
        {
            bonuses[i].Source = StatSource.Aura(id);
        }

        var writer = World.Writer(source);
        aura.AuraId = id;
        aura.Radius = 10f;
        AuraAuthoring.AddAura(writer, aura, bonuses);
        return source;
    }

    [Test]
    public void FriendlyAura_HealsAndBoosts_OnlyAllies()
    {
        var speed = new StatModifier { Stat = Stat.MoveSpeed, Percent = 0.5f };
        SpawnAura(1, float3.zero, "Repair Zone", new Aura { Affects = AuraTargets.Friendly | AuraTargets.Units,
            HealPerSecond = 20f }, speed);
        var friend = World.SpawnUnit(1, new float3(3f, 0f, 0f), new TestUnit { Speed = 0f });
        World.Set(friend, new MovementSpeed { Value = 4f });
        World.Set(friend, new Health { Current = 50f, Max = 100f });
        var enemy = World.SpawnUnit(2, new float3(-3f, 0f, 0f), new TestUnit { Speed = 0f });
        World.Set(enemy, new Health { Current = 50f, Max = 100f });

        World.Run(1.05f);

        Assert.AreEqual(70f, World.Get<Health>(friend).Current, 1f);
        Assert.AreEqual(6f, World.Get<MovementSpeed>(friend).Value, 1e-3f);
        Assert.AreEqual(1, World.Buffer<AuraPresence>(friend).Length);
        Assert.AreEqual(50f, World.Get<Health>(enemy).Current, "enemies are excluded");
        Assert.AreEqual(0, World.Buffer<AuraPresence>(enemy).Length);
    }

    [Test]
    public void HostileAura_DamagesEnemies_AndCreditsSource()
    {
        var source = SpawnAura(1, float3.zero, "Radiation",
            new Aura { Affects = AuraTargets.Enemies | AuraTargets.AllKinds, DamagePerSecond = 40f });
        var enemy = World.SpawnUnit(2, new float3(4f, 0f, 0f), new TestUnit { Speed = 0f });

        World.Run(1.05f);

        Assert.AreEqual(60f, World.Get<Health>(enemy).Current, 1f);
        Assert.AreEqual(source, World.Get<LastAttacker>(enemy).Source);
    }

    [Test]
    public void SameNamedAuras_DoNotStack()
    {
        SpawnAura(1, new float3(-2f, 0f, 0f), "Radiation",
            new Aura { Affects = AuraTargets.Enemies | AuraTargets.Units, DamagePerSecond = 40f });
        SpawnAura(1, new float3(2f, 0f, 0f), "Radiation",
            new Aura { Affects = AuraTargets.Enemies | AuraTargets.Units, DamagePerSecond = 40f });
        var enemy = World.SpawnUnit(2, new float3(0f, 0f, 3f), new TestUnit { Speed = 0f });

        World.Run(1.05f);

        Assert.AreEqual(60f, World.Get<Health>(enemy).Current, 1f);
    }

    [TestCase(false, TestName = "LeavingAura_RemovesBonus")]
    [TestCase(true, TestName = "DestroyedLastAura_RemovesBonus")]
    public void EndingAura_RemovesBonus(bool destroySource)
    {
        var armor = new StatModifier { Stat = Stat.DamageTaken, Percent = -0.5f };
        var source = SpawnAura(1, float3.zero, "Shield",
            new Aura { Affects = AuraTargets.Friendly | AuraTargets.Units }, armor);
        var unit = World.SpawnUnit(1, new float3(3f, 0f, 0f), new TestUnit { Speed = 0f });
        World.Run(0.5f);
        Assert.AreEqual(1, World.Buffer<StatModifier>(unit).Length);

        if (destroySource)
        {
            World.EntityManager.DestroyEntity(source);
        }
        else
        {
            World.Set(unit, LocalTransform.FromPosition(new float3(50f, 0f, 0f)));
        }

        World.Run(0.5f);

        Assert.AreEqual(0, World.Buffer<StatModifier>(unit).Length);
        Assert.AreEqual(0, World.Buffer<AuraPresence>(unit).Length);
    }

    [Test]
    public void LeavingAura_KeepsOtherSourcesWithTheSameId()
    {
        var armor = new StatModifier { Stat = Stat.DamageTaken, Percent = -0.5f };
        SpawnAura(1, float3.zero, "Shield", new Aura { Affects = AuraTargets.Friendly | AuraTargets.Units }, armor);
        var unit = World.SpawnUnit(1, new float3(3f, 0f, 0f), new TestUnit { Speed = 0f });
        var upgrade = StatSource.Upgrade(EntityInfo.TypeIdFromName("Shield"));
        World.Buffer<StatModifier>(unit)
            .Add(new StatModifier { Stat = Stat.MaxHealth, Add = 50f, Source = upgrade });
        World.Run(0.5f);

        World.Set(unit, LocalTransform.FromPosition(new float3(50f, 0f, 0f)));
        World.Run(0.5f);

        var modifiers = World.Buffer<StatModifier>(unit);
        Assert.AreEqual(1, modifiers.Length, "an upgrade sharing the aura's id survives");
        Assert.AreEqual(upgrade, modifiers[0].Source);
        Assert.AreEqual(150f, World.Get<Health>(unit).Max, 1e-3f);
    }

    [TestCase(0f, true, 0, TestName = "CounteredAura_CancelsInOpposingOverlap")]
    [TestCase(-12f, true, 1, TestName = "CounteredAura_StillAffectsOutsideTheOpposingField")]
    [TestCase(0f, false, 1, TestName = "PlainAura_IgnoresOpposingField")]
    public void CounteredAura_CancelsOnlyInsideAHostileAuraOfTheSameName(float x, bool countered, int expected)
    {
        var jam = new Aura { Affects = AuraTargets.Enemies | AuraTargets.Units, Countered = countered };
        var slow = new StatModifier { Stat = Stat.MoveSpeed, Percent = -0.4f };
        SpawnAura(1, new float3(-4f, 0f, 0f), "Jam", jam, slow);
        SpawnAura(2, new float3(4f, 0f, 0f), "Jam", jam, slow);
        var unit = World.SpawnUnit(2, new float3(x, 0f, 0f), new TestUnit { Speed = 0f });

        World.Run(0.5f);

        Assert.AreEqual(expected, World.Buffer<AuraPresence>(unit).Length);
        Assert.AreEqual(expected, World.Buffer<StatModifier>(unit).Length);
    }

    [Test]
    public void MinimapCover_FollowsTheAura_AndHidesOnlyFromHostilePlayers()
    {
        SpawnAura(1, float3.zero, "Cloak",
            new Aura { Affects = AuraTargets.Enemies | AuraTargets.Units, CoversMinimap = true });
        var unit = World.SpawnUnit(1, new float3(3f, 0f, 0f), new TestUnit { Speed = 0f });
        var enemy = World.SpawnUnit(2, new float3(-3f, 0f, 0f), new TestUnit { Speed = 0f });
        World.Run(0.5f);

        var entityManager = World.EntityManager;
        Assert.IsTrue(entityManager.IsComponentEnabled<MinimapCover>(unit), "the owner's side, though Affects is Enemies");
        Assert.IsFalse(entityManager.IsComponentEnabled<MinimapCover>(enemy));
        using var query = World.Query(typeof(OwnerRelations));
        var relations = query.GetSingleton<OwnerRelations>();
        var cover = World.Get<MinimapCover>(unit);
        Assert.IsTrue(cover.HidesFrom(relations, 2));
        Assert.IsFalse(cover.HidesFrom(relations, 1));

        World.Set(unit, LocalTransform.FromPosition(new float3(50f, 0f, 0f)));
        World.Run(0.5f);

        Assert.IsFalse(entityManager.IsComponentEnabled<MinimapCover>(unit));
    }

    [Test]
    public void MinimapCover_IsCancelledByAHostileCounteredAura()
    {
        var cloak = new Aura { Affects = AuraTargets.Enemies | AuraTargets.Units, CoversMinimap = true, Countered = true };
        SpawnAura(1, new float3(-4f, 0f, 0f), "Cloak", cloak);
        SpawnAura(2, new float3(4f, 0f, 0f), "Cloak", cloak);
        var overlap = World.SpawnUnit(1, float3.zero, new TestUnit { Speed = 0f });
        var clear = World.SpawnUnit(1, new float3(-12f, 0f, 0f), new TestUnit { Speed = 0f });

        World.Run(0.5f);

        Assert.IsFalse(World.EntityManager.IsComponentEnabled<MinimapCover>(overlap));
        Assert.IsTrue(World.EntityManager.IsComponentEnabled<MinimapCover>(clear));
    }

    [Test]
    public void Auras_AffectUnitsAndBuildings_ButNotScenery()
    {
        var collector = new AuraCollector
        {
            Affects = AuraTargets.Own | AuraTargets.AllKinds,
            Presence = new AuraPresence { SourceOwner = 1 },
        };
        Assert.IsTrue(collector.Reaches(new SpatialEntry { Owner = 1, IsUnit = true }));
        Assert.IsTrue(collector.Reaches(new SpatialEntry { Owner = 1, IsBuilding = true }));
        Assert.IsFalse(collector.Reaches(new SpatialEntry { Owner = 1 }), "scenery");
    }
}
