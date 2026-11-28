using HyperRTS.Presentation.Rendering.Parts;
using HyperRTS.Simulation.Common.Infantry;
using Unity.Collections;
using Unity.Entities;
using Unity.Rendering;

namespace HyperRTS.Presentation.Animation.Figures;

/// <summary>
/// The gear of the figure parts in one chunk. A part redraws only when its figure's action changes, so a chunk
/// without gear, or with the action unchanged, writes nothing.
/// </summary>
internal struct FigureGearChunk
{
    [ReadOnly] public BufferTypeHandle<GearMesh> Meshes;
    public ComponentTypeHandle<GearShown> Shown;
    public ComponentTypeHandle<MaterialMeshInfo> Drawn;
    public ComponentTypeHandle<HiddenBy> Hidden;

    /// <summary>Draws part <paramref name="index"/> of <paramref name="chunk"/> for <paramref name="action"/>.</summary>
    public void Show(in ArchetypeChunk chunk, int index, MemberAction action)
    {
        if (!chunk.Has(ref Meshes))
        {
            return;
        }

        var shown = chunk.GetNativeArray(ref Shown);
        if (shown[index].Action == action)
        {
            return;
        }

        shown[index] = new GearShown { Action = action };
        var drawn = chunk.GetNativeArray(ref Drawn);
        var hiddenBy = chunk.GetNativeArray(ref Hidden);
        var mesh = drawn[index];
        var hidden = hiddenBy[index];
        chunk.GetBufferAccessor(ref Meshes)[index][(int)action].Draw(ref mesh, ref hidden);
        drawn[index] = mesh;
        hiddenBy[index] = hidden;
        chunk.SetComponentEnabled(ref Drawn, index, hidden.Reasons == 0);
    }
}
