using HyperRTS.Editor.Common;
using HyperRTS.Editor.Validation.Issues;
using HyperRTS.Simulation.Air;
using HyperRTS.Simulation.Buildings;
using HyperRTS.Simulation.Production;
using UnityEngine;

namespace HyperRTS.Editor.Validation.Rules.Buildings;

/// <summary>Ground units spawn clear of the producing building. Aircraft fly over it, so they may start inside.</summary>
public sealed class ProducerRule : AuthoringRule<ProducerAuthoring>
{
    protected override void Check(ProducerAuthoring producer, ValidationIssues issues)
    {
        CheckSpawnPoint(producer, issues);
    }

    private static void CheckSpawnPoint(ProducerAuthoring producer, ValidationIssues issues)
    {
        if (!producer.TryGetComponent(out BuildingAuthoring building) || !BuildsGroundUnits(producer))
        {
            return;
        }

        var half = building.footprint * 0.5f;
        var insideX = Mathf.Abs(producer.spawnOffset.x) < half.x;
        var insideZ = Mathf.Abs(producer.spawnOffset.z) < half.y;
        if (!insideX || !insideZ)
        {
            return;
        }

        issues.Warn(producer, "Spawn offset is inside the footprint; units will spawn blocked.", "Move Outside",
            () => EditorUndo.Record(producer, "Move Spawn Point",
                () => producer.spawnOffset = new Vector3(0f, 0f, -(half.y + 1.5f))));
    }

    private static bool BuildsGroundUnits(ProducerAuthoring producer)
    {
        foreach (var unit in producer.productionOptions)
        {
            if (unit != null && !unit.TryGetComponent(out FlightAuthoring _))
            {
                return true;
            }
        }

        return false;
    }
}
