using System.Collections.Generic;
using HyperRTS.Simulation.Combat.Damage;
using HyperRTS.Simulation.Common;
using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.GameEntities;
using HyperRTS.Simulation.Stats;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Simulation.Auras;

/// <summary>
/// An aura around this entity: stat bonuses, healing or damage for whoever is inside, plus a presence record games
/// read for their own effects (jamming, network links, air cover). Auras with the same name never stack.
/// </summary>
[AddComponentMenu(HyperRTSMenu.Entity + "Combat/Aura")]
[Icon(HyperRTSIcons.AuraAuthoring)]
[HelpURL(HyperRTSDocs.Auras)]
[DisallowMultipleComponent]
[RequiresAuthoring(typeof(GameEntityAuthoring), "a Unit or Building")]
public class AuraAuthoring : AuthoringBehaviour
{
    [Tooltip("Aura type; entities in several auras of one name are affected once. Games match it by AuraId.")]
    public string auraName = "Aura";

    [Tooltip("Radius.")]
    [Unit("m")]
    [Min(0.1f)]
    public float radius = 15f;

    [Tooltip("Who is affected: relations to the owner and entity kinds.")]
    public AuraTargets affects = AuraTargets.Friendly | AuraTargets.AllKinds;

    [Tooltip("Whoever it affects is unaffected while also inside a hostile aura of the same name, so opposing fields cancel where they overlap.")]
    public bool countered;

    [Tooltip("The owner's and allies' entities inside the radius, whatever Affects says, are left off the minimap of players hostile to the owner; the main view is unchanged.")]
    public bool coversMinimap;

    [Tooltip("Bonuses while inside; negative percents weaken (e.g. -0.3 Range for jamming).")]
    public List<StatBonus> bonuses = [];

    [Tooltip("Health restored while inside.")]
    [Unit("/s")]
    [Min(0f)]
    public float healPerSecond;

    [Tooltip("Damage dealt while inside.")]
    [Unit("/s")]
    [Min(0f)]
    public float damagePerSecond;

    [Tooltip("Damage type of the damage over time.")]
    public DamageType damageType;

    public int AuraId => EntityInfo.TypeIdFromName(auraName);

    public static void AddAura(EntityWriter writer, in Aura aura,
        IReadOnlyList<StatModifier> bonuses)
    {
        writer.Add(aura);
        var buffer = writer.AddBuffer<GrantedModifier>();
        foreach (var bonus in bonuses)
        {
            buffer.Add(new GrantedModifier { Modifier = bonus });
        }
    }

    public class Baker : Baker<AuraAuthoring>
    {
        public override void Bake(AuraAuthoring authoring)
        {
            var modifiers = StatBonus.ToModifiers(authoring.bonuses, StatSource.Aura(authoring.AuraId));
            var writer = this.Writer();
            AuraAuthoring.AddAura(writer, new Aura
            {
                AuraId = authoring.AuraId,
                Radius = authoring.radius,
                Affects = authoring.affects,
                HealPerSecond = authoring.healPerSecond,
                DamagePerSecond = authoring.damagePerSecond,
                Damage = DamageProfile.FromType(authoring.damageType),
                Countered = authoring.countered,
                CoversMinimap = authoring.coversMinimap,
            }, modifiers);
        }
    }
}
