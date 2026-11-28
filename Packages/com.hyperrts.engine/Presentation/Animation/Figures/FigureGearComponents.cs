using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>What a figure part draws while its figure does one <see cref="MemberAction"/>, by action. Baked.</summary>
[InternalBufferCapacity(5)]
public struct GearMesh : IBufferElementData
{
    /// <summary>The mesh's <c>MaterialMeshInfo.Mesh</c> index into the scene's render mesh array.</summary>
    public int Mesh;

    /// <summary>Draws nothing for this action.</summary>
    public bool Hidden;

    /// <summary>The bone that carries most of the mesh, whose skin puts it in the hand.</summary>
    public int Bone;

    /// <summary>The mesh's bounds in its bind pose, which a dropped copy draws with.</summary>
    public AABB Bounds;

    /// <summary>Sets a part to draw this entry; the caller turns its mesh on while nothing else hides it.</summary>
    public readonly void Draw(ref MaterialMeshInfo drawn, ref HiddenBy hidden)
    {
        if (!Hidden)
        {
            drawn.Mesh = Mesh;
        }

        hidden.Set(HideReason.Gear, Hidden);
    }

    /// <summary>Sets <paramref name="part"/> to draw this entry, outside a job.</summary>
    public readonly void Draw(EntityManager entities, Entity part)
    {
        var drawn = entities.GetComponentData<MaterialMeshInfo>(part);
        var hidden = entities.GetComponentData<HiddenBy>(part);
        Draw(ref drawn, ref hidden);
        entities.SetComponentData(part, drawn);
        entities.SetComponentData(part, hidden);
        entities.SetComponentEnabled<MaterialMeshInfo>(part, hidden.Reasons == 0);
    }
}

/// <summary>The action whose <see cref="GearMesh"/> a figure part draws now.</summary>
public struct GearShown : IComponentData
{
    public MemberAction Action;
}

/// <summary>A baking-only entity that puts one of a part's gear meshes into the render mesh array, so its index can be read back.</summary>
[TemporaryBakingType]
public struct GearMeshSource : IComponentData
{
    public Entity Part;
    public MemberAction Action;
    public int Bone;
    public AABB Bounds;
}
