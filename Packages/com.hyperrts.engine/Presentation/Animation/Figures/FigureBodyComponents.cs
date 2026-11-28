using Unity.Entities;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>One mesh a figure's body renderer may draw, as its <c>MaterialMeshInfo.Mesh</c> index into the scene's render mesh array. Baked.</summary>
[InternalBufferCapacity(4)]
public struct BodyMesh : IBufferElementData
{
    public int Mesh;
}

/// <summary>A baking-only entity that puts one of a body's meshes into the render mesh array, so its index can be read back.</summary>
[TemporaryBakingType]
public struct BodyMeshSource : IComponentData
{
    public Entity Body;

    /// <summary>The mesh's place in the body's <see cref="BodyMesh"/> buffer.</summary>
    public int Index;
}
