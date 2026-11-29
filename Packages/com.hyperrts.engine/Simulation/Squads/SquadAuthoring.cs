using System;
using System.Collections.Generic;
using HyperRTS.Simulation.Combat.Weapons;
using HyperRTS.Simulation.Common.Authoring;
using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Infantry;
using HyperRTS.Simulation.GameEntities;
using Unity.Entities;
using UnityEngine;

namespace HyperRTS.Simulation.Squads;

/// <summary>
/// Makes a unit a squad of soldiers who each carry one weapon and take their own hits, while the squad stays one
/// entity for orders, movement and capture. The unit's max health is shared evenly among the members.
/// </summary>
[AddComponentMenu(HyperRTSMenu.Entity + "Units/Squad")]
[Icon(HyperRTSIcons.SquadAuthoring)]
[HelpURL(HyperRTSDocs.Combat)]
[DisallowMultipleComponent]
[RequiresAuthoring(typeof(UnitAuthoring), "a Unit")]
[RequiresAuthoring(typeof(WeaponAuthoring), "a Weapon")]
public class SquadAuthoring : AuthoringBehaviour
{
    [Tooltip("The soldiers, in figure order. Each fires one shot per cycle with its weapon.")]
    public List<Member> members = [];

    /// <summary>One soldier of the squad.</summary>
    [Serializable]
    public class Member
    {
        [Tooltip("0 is the unit's primary weapon, 1 and up its extra weapons in order.")]
        [Min(0)]
        public int weapon;

        [Tooltip("The extra weapon it fires instead while that weapon is enabled, such as by research. Off keeps its own weapon.")]
        public bool hasUpgradedWeapon;

        [Tooltip("The upgraded weapon's mount index, as for Weapon.")]
        [Min(0)]
        public int upgradedWeapon;

        [Tooltip("The designation of the weapon it carries, shown on its card (M4A1, PKP). Empty for none.")]
        public string designation;

        [Header("Deployed")]
        [Tooltip("Stands at the crew place below while the unit's weapon is set up, instead of its slot in the squad.")]
        public bool takesCrewPlace;

        [Tooltip("Metres in the unit's frame, x to the right and y ahead, such as 0.6 behind the gun.")]
        public Vector2 crewOffset;

        [Tooltip("How it holds itself at the crew place. Fire and idle use the posture's clips.")]
        public Posture crewPosture = Posture.Prone;
    }

    /// <summary>Adds the members from their templates, with <paramref name="maxHealth"/> shared evenly, in a ring.</summary>
    public static void Add(EntityWriter writer, float maxHealth, IReadOnlyList<SquadMember> members)
    {
        var each = maxHealth / members.Count;
        writer.Add(default(Suppression));
        writer.Add(Pace.Normal);
        writer.AddDisabled<Reinforcing>();
        writer.AddDisabled<Retreating>();
        writer.AddDisabled<SquadWork>();
        var buffer = writer.AddBuffer<SquadMember>();
        foreach (var template in members)
        {
            var member = template;
            member.Health = each;
            member.MaxHealth = each;
            buffer.Add(member);
        }
    }

    public class Baker : Baker<SquadAuthoring>
    {
        public override void Bake(SquadAuthoring authoring)
        {
            var unit = GetComponent<UnitAuthoring>();
            var members = new List<SquadMember>();
            foreach (var member in authoring.members)
            {
                var weapon = (byte)member.weapon;
                members.Add(new SquadMember
                {
                    Weapon = weapon,
                    BaseWeapon = weapon,
                    UpgradedWeapon = member.hasUpgradedWeapon ? (byte)member.upgradedWeapon : weapon,
                    Designation = member.designation,
                    TakesCrewPlace = member.takesCrewPlace,
                    CrewOffset = member.crewOffset,
                    CrewPosture = member.crewPosture,
                });
            }

            Add(this.Writer(), unit.maxHealth, members);
        }
    }
}
