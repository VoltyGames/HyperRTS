using HyperRTS.Simulation.Commands;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.Common.Players;
using HyperRTS.Simulation.Orders;
using HyperRTS.Simulation.Squads.Cover;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace HyperRTS.Simulation.Tests.Squads;

/// <summary>A right-click on cover work sends a squad behind it to take its spots; vehicles and enemy work get a plain move.</summary>
public class CoverOrderTests : SquadFixture
{
    private Entity Squad(float3 position) => World.SpawnArmedSquad(position, new byte[3]);

    /// <summary>A wall along X with three spots on each side, each facing across it.</summary>
    private Entity Wall(float3 at, byte owner = Owner.Neutral)
    {
        var manager = World.EntityManager;
        var wall = manager.CreateEntity(typeof(LocalTransform));
        manager.SetComponentData(wall, LocalTransform.FromPosition(at));
        manager.AddComponentData(wall, new Owner { Value = owner });
        var spots = manager.AddBuffer<CoverSpot>(wall);
        foreach (var side in new[] { -1f, 1f })
        {
            for (var x = -2f; x <= 2f; x += 2f)
            {
                spots.Add(new CoverSpot
                {
                    Position = new float3(x, 0f, side), Facing = new float2(0f, -side), Kind = CoverKind.Heavy,
                });
            }
        }

        return wall;
    }

    private void RightClick(Entity unit, Entity target) =>
        World.Command(1, new PlayerCommand
        {
            Type = CommandType.Smart, Unit = unit, Target = target, Position = World.GetPosition(target),
        });

    [Test]
    public void SmartOrderOnWall_SeatsTheSquadOnItsOwnSideCovered()
    {
        var wall = Wall(float3.zero);
        var squad = Squad(new float3(0f, 0f, -12f));

        RightClick(squad, wall);
        World.Run(10f);

        foreach (var member in World.Buffer<SquadMember>(squad))
        {
            Assert.IsTrue(member.HasSpot);
            Assert.AreEqual(wall, member.SpotEntity);
            Assert.Less(member.SpotIndex, 3, "the squad's own side, facing over the wall");
            Assert.AreEqual(CoverKind.Heavy, member.Cover);
        }
    }

    [Test]
    public void SmartOrderOnWall_IsATakeCoverMoveOnlyForSquadsAndNotOnEnemyWork()
    {
        var own = Wall(float3.zero);
        var enemy = Wall(new float3(30f, 0f, 0f), 2);
        var squad = Squad(new float3(0f, 0f, -12f));
        var other = Squad(new float3(30f, 0f, -12f));
        var vehicle = World.SpawnUnit(1, new float3(10f, 0f, -12f));

        RightClick(squad, own);
        RightClick(vehicle, own);
        RightClick(other, enemy);
        World.Tick();

        Assert.AreEqual(new float2(0f, 1f), World.Get<ActiveOrder>(squad).Value.Facing, "turned over the wall");
        Assert.AreEqual(float2.zero, World.Get<ActiveOrder>(vehicle).Value.Facing, "a plain move");
        Assert.AreEqual(float2.zero, World.Get<ActiveOrder>(other).Value.Facing, "a plain move");
    }
}
