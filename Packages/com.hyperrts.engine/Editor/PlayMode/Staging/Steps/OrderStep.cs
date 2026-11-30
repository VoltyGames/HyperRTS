using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Orders;
using HyperRTS.Simulation.Production;
using HyperRTS.Simulation.Resources;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace HyperRTS.Editor.PlayMode.Staging.Steps;

/// <summary>Gives a group a command through its player, the way input and AI do.</summary>
internal sealed class OrderStep : StagingStep
{
    public string units;
    public float[] move;
    public string attack;
    public float[] attackGround;
    public string ability;
    public string place;
    public string produce;
    public JsonNode command;
    public bool? stop;
    public int? argument;
    public float[] at;
    public string target;

    private CommandType _type;
    private float2? _point;
    private string _target;
    private int _argument;
    private string _prefab;

    public override IEnumerable<string> Uses => _target == null ? [units] : [units, _target];

    public override void Check()
    {
        Need(units, "units");
        var action = OneOf(
            ("move", move != null),
            ("attack", attack != null),
            ("attackGround", attackGround != null),
            ("ability", ability != null),
            ("place", place != null),
            ("produce", produce != null),
            ("command", command != null),
            ("stop", stop != null));
        RejectExtras(action);
        if (!CheckAction(action))
        {
            CheckRaw(action == "ability");
        }
    }

    // The actions that map to one engine command; false for abilities and raw commands.
    private bool CheckAction(string action)
    {
        switch (action)
        {
            case "move":
                _type = CommandType.Move;
                _point = Point(move, action);
                return true;
            case "attackGround":
                _type = CommandType.FireMission;
                _point = Point(attackGround, action);
                return true;
            case "attack":
                _type = CommandType.Attack;
                _target = attack;
                return true;
            case "stop":
                _type = stop == true ? CommandType.Stop : throw new InvalidOperationException("has 'stop' false; leave the key out instead");
                return true;
            case "place":
                _type = CommandType.PlaceBuilding;
                _prefab = place;
                _point = at != null ? Point(at, "at") : throw new InvalidOperationException("has 'place' without 'at'");
                return true;
            case "produce":
                _type = CommandType.Produce;
                _prefab = produce;
                return true;
            default:
                return false;
        }
    }

    // Abilities go by the hash of their name, as the command card sends them.
    private void CheckRaw(bool isAbility)
    {
        _type = isAbility ? CommandType.UseAbility : ReadCommand();
        _argument = isAbility ? EntityInfo.TypeIdFromName(ability) : argument ?? 0;
        _point = at == null ? null : Point(at, "at");
        _target = target;
    }

    // Only abilities and raw commands take a point, a target or an argument beside their action; a placement takes a point.
    private void RejectExtras(string action)
    {
        var hasExtras = action == "place" ? target != null || argument != null : at != null || target != null || argument != null;
        if (hasExtras && action is not ("ability" or "command"))
        {
            throw new InvalidOperationException($"has 'at', 'target' or 'argument', which '{action}' doesn't take");
        }
    }

    public override void Run(StagingRun run)
    {
        var entityManager = run.World;
        var live = run.LiveUnits(units, "order");

        var owner = run.FindGroup(units).Owner;
        var player = run.FindPlayer(owner);
        var command = new PlayerCommand { Type = _type, Argument = _argument };
        if (_prefab != null)
        {
            command.Prefab = SpawnStep.FindPrefab(entityManager, _prefab);
        }

        if (_type == CommandType.Produce)
        {
            CheckPurchase(entityManager, live, player, owner, command.Prefab);
        }

        if (_point.HasValue)
        {
            command.Position = run.GroundPoint(_point.Value);
        }

        if (_target == null)
        {
            using var listed = new NativeArray<Entity>(live.ToArray(), Allocator.Temp);
            PlayerCommands.Address(ref command, entityManager.GetBuffer<PlayerCommandSubject>(player), listed);
            entityManager.GetBuffer<PlayerCommand>(player).Add(command);
            return;
        }

        CommandEachAtTarget(run, live, player, command);
    }

    // One command per unit, spread over the target group in turn.
    private void CommandEachAtTarget(StagingRun run, List<Entity> live, Entity player, PlayerCommand command)
    {
        // The target lookup can change the world's structure, which drops a buffer taken before it.
        var targets = run.LiveUnits(_target, "target");
        var commands = run.World.GetBuffer<PlayerCommand>(player);
        for (var i = 0; i < live.Count; i++)
        {
            var each = command;
            each.Unit = live[i];
            each.Target = targets[i % targets.Count];
            commands.Add(each);
        }
    }

    // The production system drops a refused purchase without a word, so the staging names why first.
    private void CheckPurchase(EntityManager entityManager, List<Entity> producers, Entity player, byte owner, Entity prefab)
    {
        if (!producers.Exists(producer => Producer.CanQueue(entityManager, producer, owner, prefab)))
        {
            throw new InvalidOperationException($"has none of '{units}' able to queue '{_prefab}': unfinished, queue full or not one of its options");
        }

        var stock = new Stockpile(entityManager.GetBuffer<ResourceStock>(player, true));
        var refusal = new BuyerQueries(entityManager).Snapshot(entityManager, player).FindRefusal(entityManager, prefab, stock);
        if (refusal != PurchaseRefusal.None)
        {
            throw new InvalidOperationException($"can't buy '{_prefab}' for '{units}': {refusal}");
        }
    }

    // A name of an engine command, or the number of a game's own.
    private CommandType ReadCommand()
    {
        var advice = $"give a CommandType name or a game command number from {(int)CommandType.GameFirst}";
        var kind = command.GetValueKind();
        if (kind == JsonValueKind.Number)
        {
            var number = (int)command.GetValue<double>();
            return IsGameCommand(number) ? (CommandType)number : throw new InvalidOperationException($"has a 'command' of {number}: {advice}");
        }

        var name = kind == JsonValueKind.String ? (string)command : string.Empty;
        var parsed = CommandType.None;
        var named = name.Length > 0 && Enum.TryParse(name, true, out parsed) && !char.IsDigit(name[0]);
        return named && parsed != CommandType.None ? parsed : throw new InvalidOperationException($"has a 'command' of '{name}': {advice}");
    }

    private static bool IsGameCommand(int number) => number >= (int)CommandType.GameFirst && number <= byte.MaxValue;
}
