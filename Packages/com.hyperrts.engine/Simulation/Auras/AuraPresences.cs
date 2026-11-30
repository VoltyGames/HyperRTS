using HyperRTS.Simulation.Common.Players;
using Unity.Collections;
using Unity.Entities;

namespace HyperRTS.Simulation.Auras;

/// <summary>
/// The auras reaching one entity, collapsed to one presence per aura id (lowest source index wins) and sorted by
/// id, so the result never depends on the order the hits were gathered in.
/// </summary>
public struct AuraPresences
{
    public FixedList512Bytes<AuraPresence> Items;

    public static AuraPresences Resolve(in NativeParallelMultiHashMap<Entity, AuraPresence> hits,
        in NativeParallelMultiHashMap<Entity, AuraPresence> coverage, in OwnerRelations relations, Entity entity)
    {
        var result = new AuraPresences();
        if (!hits.TryGetFirstValue(entity, out var hit, out var iterator))
        {
            return result;
        }

        do
        {
            if (!hit.Countered || !IsCancelled(coverage, relations, entity, hit))
            {
                result.Merge(hit);
            }
        } while (hits.TryGetNextValue(out hit, ref iterator));

        return result;
    }

    /// <summary>
    /// The owner of the lowest-index covering aura that reaches <paramref name="entity"/> and isn't cancelled by a
    /// hostile aura of its name; false when nothing covers it.
    /// </summary>
    public static bool TryResolveCover(in NativeParallelMultiHashMap<Entity, AuraPresence> covers,
        in NativeParallelMultiHashMap<Entity, AuraPresence> coverage, in OwnerRelations relations, Entity entity,
        out byte owner)
    {
        owner = 0;
        var found = false;
        var lowest = int.MaxValue;
        if (!covers.TryGetFirstValue(entity, out var cover, out var iterator))
        {
            return false;
        }

        do
        {
            var cancelled = cover.Countered && IsCancelled(coverage, relations, entity, cover);
            if (!cancelled && cover.Source.Index < lowest)
            {
                lowest = cover.Source.Index;
                owner = cover.SourceOwner;
                found = true;
            }
        } while (covers.TryGetNextValue(out cover, ref iterator));

        return found;
    }

    private static bool IsCancelled(in NativeParallelMultiHashMap<Entity, AuraPresence> coverage,
        in OwnerRelations relations, Entity entity, in AuraPresence hit)
    {
        if (!coverage.TryGetFirstValue(entity, out var other, out var iterator))
        {
            return false;
        }

        do
        {
            if (other.AuraId == hit.AuraId && relations.IsHostile(hit.SourceOwner, other.SourceOwner))
            {
                return true;
            }
        } while (coverage.TryGetNextValue(out other, ref iterator));

        return false;
    }

    public static bool Matches(DynamicBuffer<AuraPresence> previous, in FixedList512Bytes<AuraPresence> current)
    {
        if (previous.Length != current.Length)
        {
            return false;
        }

        for (var i = 0; i < current.Length; i++)
        {
            if (previous[i].AuraId != current[i].AuraId || previous[i].Source != current[i].Source)
            {
                return false;
            }
        }

        return true;
    }

    private void Merge(in AuraPresence hit)
    {
        var index = 0;
        while (index < Items.Length && Items[index].AuraId < hit.AuraId)
        {
            index++;
        }

        if (index < Items.Length && Items[index].AuraId == hit.AuraId)
        {
            if (hit.Source.Index < Items[index].Source.Index)
            {
                Items[index] = hit;
            }

            return;
        }

        if (Items.Length < Items.Capacity)
        {
            Items.InsertRangeWithBeginEnd(index, index + 1);
            Items[index] = hit;
        }
    }
}
