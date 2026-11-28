using HyperRTS.Presentation.Rendering.LitTeam;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>How one squad figure differs from the rest of its squad: its body mesh, size, fabric tint and dust, rolled once at spawn.</summary>
public struct FigureLook
{
    /// <summary>Index into each of the figure's <see cref="BodyMesh"/> pools; a shorter pool wraps.</summary>
    public int Pick;

    /// <summary>The figure's seed from its squad's spawn number and index, which its idle picks draw from.</summary>
    public uint Seed;

    /// <summary>Uniform scale of the figure's models, about their feet.</summary>
    public float Scale;

    public float2 Tint;
    public float Dust;

    public readonly int Mesh(DynamicBuffer<BodyMesh> pool) => pool[Pick % pool.Length].Mesh;

    public readonly FabricTint Fabric => FabricTint.Create(Tint.x, Tint.y);

    public readonly GrimeLevels Grime => new() { Value = new float4(Dust, 0f, 0f, 0f) };

    /// <summary>Gives a corpse's copy of a body renderer this look, since a copy from the squad's prefab starts without it.</summary>
    public readonly void Dress(EntityManager entities, Entity source, Entity copy)
    {
        if (!entities.HasBuffer<BodyMesh>(source))
        {
            return;
        }

        var mesh = entities.GetComponentData<MaterialMeshInfo>(copy);
        mesh.Mesh = Mesh(entities.GetBuffer<BodyMesh>(source));
        entities.SetComponentData(copy, mesh);
        entities.SetComponentData(copy, Fabric);
        entities.SetComponentData(copy, Grime);
    }
}
