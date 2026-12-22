using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// The battle tracker on the Play tab: turns and rounds, movement, action, bonus action, reaction and effects.
public partial class MainActivity
{
    bool _showEffects;

    /// <summary>Changes the fight, saves it with the character and offers Undo with the message.</summary>
    void Fight(Func<BattleState, string> action) => Changed(() =>
    {
        var s = Battle.For(_c);
        string message = action(s);
        Battle.Store(_c, s);
        return message;
    });

    void BuildBattle(LinearLayout col)
    {
        var s = Battle.For(_c);
        if (!s.Active)
        {
            AddTo(col, Chip("Start a battle", () =>
            {
                Fight(x => { Battle.Begin(x); return "Battle started. Roll initiative, then tap It's my turn when you're up."; });
                Show(Advisor.Initiative(_c));
            }, true), Tokens.SpaceM);
            return;
        }

        SectionLabel(col, $"Battle · round {s.Round}");
        Grid(col, new List<QuickRoll>
        {
            new("It's my turn", "Start my turn", () => Fight(x => { Battle.MyTurn(x); return "Your turn. Everything is refreshed."; })),
            new("A round ended", "A round ended", () => Fight(x => { x.Round++; return "New round."; })),
        }, 2);

        var card = NewCard();
        AddTo(col, card, Tokens.SpaceS);
        AddTo(card, Tx("Attacks: " + Battle.AttackNote(s), Tokens.TextBody), 0);
        string dexSave = Battle.SaveNote(s, Ability.Dex, out bool fails);
        AddTo(card, Tx((fails ? "Strength and Dexterity saves: " : "Dexterity saves: ") + dexSave, Tokens.TextLabel, Dim), Tokens.SpaceXs);
        foreach (var name in s.Conditions.Concat(s.Effects))
        {
            string text = Battle.Effects.GetValueOrDefault(name) ?? Battle.Conditions.GetValueOrDefault(name) ?? "";
            if (text.Length > 0) AddTo(card, Tx($"{name}: {text}", Tokens.TextLabel, Accent), Tokens.SpaceXs);
        }

        BuildMovement(col, s);
        if (Battle.CanAct(s))
        {
            BuildActions(col, s);
            BuildBonusActions(col, s);
            BuildReaction(col, s);
        }
        else
            AddTo(col, Tx("You can't take actions or reactions right now.", Tokens.TextBody, Accent, true), Tokens.SpaceS);

        LeftChip(col, _showEffects ? "Hide spells and effects on me" : "A spell or effect on me", () => { _showEffects = !_showEffects; Later(Refresh); }, null, Tokens.SpaceM);
        if (_showEffects)
            foreach (var (name, summary) in Battle.Effects)
            {
                string effect = name;
                AddTo(col, Tick($"{name}\n{summary}", s.Effects.Contains(name), on => Fight(x =>
                {
                    x.Effects.Remove(effect);
                    if (on) x.Effects.Add(effect);
                    return "";
                })), Tokens.SpaceXs);
            }

        AddTo(col, Chip("The battle is over", () => Changed(() => { Battle.End(_c); return "Battle over."; })), Tokens.SpaceM);
    }

    void BuildMovement(LinearLayout col, BattleState s)
    {
        const int Step = 5, Rough = 10;
        SectionLabel(col, $"Movement: {Battle.MovementLeft(s)} ft left (speed {Battle.Speed(s)})");
        var moves = new List<QuickRoll>
        {
            new($"Move {Step} ft", $"Move {Step} feet", () => Move(Step, Step)),
            new($"Rough ground {Step} ft", $"Move {Step} feet over rough ground", () => Move(Rough, Step)),
        };
        if (s.Has("Prone") && !s.Has("Unconscious"))
            moves.Add(new("Stand up", "Stand up", () => Fight(x => Battle.StandUp(x) ? "You stood up." : "Not enough movement to stand.")));
        Grid(col, moves, 2);
    }

    void Move(int cost, int feet) => Fight(s =>
    {
        if (!Battle.CanMove(s, cost)) return "Not enough movement left.";
        s.Moved += cost;
        return $"Moved {feet} ft.";
    });

    void BuildActions(LinearLayout col, BattleState s)
    {
        int per = Features.AttacksPerAction(_c);
        string attacks = s.Attacks > 0 ? $" · attack {s.Attacks + 1} of {per} next" : "";
        SectionLabel(col, $"Action: {Battle.ActionsLeft(s)} left{attacks}");

        var actions = new List<QuickRoll>();
        foreach (var w in Rules.PlayWeapons(_c))
        {
            var weapon = w;
            actions.Add(new($"Attack: {w.Name}", $"Attack with {w.Name}", () =>
            {
                bool used = false;
                Fight(x => (used = Battle.UseAttack(x, per)) ? "Attack made." : "No action left.");
                if (used) Show(Advisor.WeaponAttack(_c, weapon));
            }));
        }
        QuickRoll Act(string label, string done, Action<BattleState>? also = null) => new(label, label, () => Fight(x =>
        {
            if (!Battle.UseAction(x)) return "No action left.";
            also?.Invoke(x);
            return done;
        }));
        actions.Add(Act("Cast a spell", "Action used for a spell. Pick it on the Spells tab."));
        actions.Add(Act("Dash", "Dash: extra movement equal to your speed.", x => x.Dashes++));
        actions.Add(Act("Disengage", "Disengaged until your next turn.", x => { if (!x.Effects.Contains("Disengaged")) x.Effects.Add("Disengaged"); }));
        actions.Add(Act("Dodge", "Dodging until your next turn.", x => { if (!x.Effects.Contains("Dodging")) x.Effects.Add("Dodging"); }));
        actions.Add(Act("Help", "Help: give an ally advantage on their next check or attack."));
        actions.Add(Act("Hide", "Hide: make a Stealth check, DC 15."));
        actions.Add(Act("Ready", "Ready: tell the DM your trigger. It uses your reaction later."));
        actions.Add(Act("Something else", "Tell the DM what you try. They'll name the roll."));

        var surge = LimitedUse.For(_c).FirstOrDefault(r => r.Id == "action-surge");
        if (surge is { Left: > 0 } && s.SurgeUsed == 0)
            actions.Add(new($"Action Surge ({surge.Left})", "Action Surge, one extra action", () => Fight(x =>
            {
                LimitedUse.Spend(_c, surge.Id);
                x.ExtraActions++;
                x.SurgeUsed = 1;
                return "Action Surge: one more action, but not a spell.";
            })));
        Grid(col, actions, 2);
    }

    // Features that take a Bonus Action. The number is how many counter uses the tap spends (Lay On Hands is a pool).
    static readonly (string Id, int Cost)[] BonusFeatures =
    {
        ("rage", 1), ("second-wind", 1), ("bardic-inspiration", 1), ("wild-shape", 1), ("lay-on-hands", 0), ("innate-sorcery", 1),
        ("free-hunter-s-mark", 1), ("adrenaline-rush", 1), ("large-form", 1), ("stonecunning", 1), ("draconic-flight", 1),
        ("celestial-revelation", 1),
    };

    void BuildBonusActions(LinearLayout col, BattleState s)
    {
        SectionLabel(col, s.BonusUsed ? "Bonus action: used" : "Bonus action: ready");
        if (s.BonusUsed) return;

        QuickRoll Bonus(string label, string done, Action<BattleState>? also = null) => new(label, label, () => Fight(x =>
        {
            x.BonusUsed = true;
            also?.Invoke(x);
            return done;
        }));
        var list = new List<QuickRoll>();
        foreach (var r in LimitedUse.For(_c))
        {
            var feature = BonusFeatures.FirstOrDefault(b => b.Id == r.Id);
            if (feature.Id == null || r.Left == 0) continue;
            string id = r.Id, name = r.Name;
            list.Add(Bonus($"{name} ({r.Left})", $"Bonus action: {name}.", x =>
            {
                if (feature.Cost > 0) LimitedUse.Spend(_c, id, feature.Cost);
                if (id == "adrenaline-rush")
                {
                    x.Dashes++;
                    PlayState.GiveTempHp(_c, Rules.ProficiencyBonus(_c.Level));
                }
                if (id == "large-form" && !x.Effects.Contains("Large Form")) x.Effects.Add("Large Form");
            }));
        }
        if (_c.ClassName == "Rogue" && _c.Level >= 2) list.Add(Bonus("Cunning Action", "Cunning Action: Dash, Disengage or Hide."));
        if (_c.ClassName == "Monk") list.Add(Bonus("Unarmed strike", "Bonus action: Unarmed Strike."));
        list.Add(Bonus("Second weapon (Light)", "Bonus action: second Light weapon."));
        list.Add(Bonus("Bonus action spell", "Bonus action used for a spell."));
        list.Add(Bonus("Healing potion", "You drank a potion. Roll its dice, then tap Heal."));
        Grid(col, list, 2);
    }

    void BuildReaction(LinearLayout col, BattleState s)
    {
        bool slowed = s.Has("Slow");
        string state = slowed ? "not available" : s.ReactionUsed ? "used" : "ready";
        SectionLabel(col, $"Reaction: {state}");
        if (slowed || s.ReactionUsed) return;
        Grid(col, new List<QuickRoll>
        {
            new("Enemy left my reach", "Opportunity attack", () => Fight(x => { x.ReactionUsed = true; return "Opportunity attack: one melee attack. Tap your weapon under Attack below."; })),
            new("Other reaction", "Other reaction", () => Fight(x => { x.ReactionUsed = true; return "Reaction used."; })),
        }, 2);
    }
}
