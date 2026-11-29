using HyperRTS.Simulation.Common.Combat;
using HyperRTS.Simulation.Common.Infantry;
using UnityEngine.UIElements;

namespace HyperRTS.Presentation.HUD.Panels;

/// <summary>One soldier of a selected squad: its weapon, health, and the cover it holds or its posture. A dead one is greyed.</summary>
public sealed class SquadMemberCard
{
    private readonly Label _weapon;
    private readonly HUDBar _health;
    private readonly Label _state;
    private (bool Alive, Posture Posture, CoverKind Cover, MemberAction Action)? _shownState;

    public SquadMemberCard(VisualTreeAsset template)
    {
        Root = template.CloneRoot();
        _weapon = Root.Require<Label>("weapon");
        _health = Root.Require<HUDBar>("health");
        _state = Root.Require<Label>("state");
    }

    public VisualElement Root { get; }

    /// <summary>Shows <paramref name="member"/> carrying <paramref name="weapon"/>, the designation baked on its squad.</summary>
    public void Show(in SquadMember member, string weapon)
    {
        if (_weapon.text != weapon)
        {
            _weapon.text = weapon;
        }

        _health.Fraction = member.MaxHealth > 0f ? member.Health / member.MaxHealth : 0f;
        Root.EnableInClassList("hud-member--dead", !member.Alive);
        // Every dead member shows one state, whatever it held when it fell.
        var state = member.Alive ? (true, member.Posture, member.Cover, member.Action) : default;
        if (state != _shownState)
        {
            _shownState = state;
            _state.text = HUDText.Text(StateKey(member));
        }
    }

    // Work shows over cover and cover over posture: a soldier behind a wall is described by the wall.
    private static string StateKey(in SquadMember member)
    {
        if (!member.Alive)
        {
            return "squad.dead";
        }

        if (member.Action != MemberAction.None)
        {
            return HUDText.Key("work", member.Action.ToString());
        }

        return member.Cover == CoverKind.None
            ? HUDText.Key("squad", member.Posture.ToString())
            : HUDText.Key("squad", member.Cover + "Cover");
    }
}
