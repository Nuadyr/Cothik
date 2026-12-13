using System;
using System.Collections.Generic;
using System.Linq;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

public partial class MainActivity
{
    const int MoveStep = 5, SpeedMin = 0, SpeedMax = 120, ExhaustionMax = 5, SurgeLevel = 2, SecondSurgeLevel = 17;
    BattleState? _fight;
    RollPrompt? _fightPrompt;
    string _fightNews = "";
    int _amount;
    bool _showConditions, _showEffects, _showSaves;

    BattleState Fight => _fight ??= Battle.Load(Book.GetString("battle", "") ?? "");

    void SaveFight() => Store("battle", new[] { Battle.Save(Fight) });

    /// <summary>Every table event goes through here so it saves, redraws and can be undone.</summary>
    void Event(string news, Action<BattleState> change)
    {
        var before = Battle.Save(Fight);
        var hp = _c.CurrentHp;
        var focus = Stored("focus");
        var sheet = new Dictionary<string, string>(_c.Sheet);
        var slotsUsed = Stored("used");
        _fightPrompt = null;
        _fightNews = news;
        change(Fight);
        SaveFight();
        Save();
        Offer(_fightNews, () => { _fight = Battle.Load(before); _c.CurrentHp = hp; _c.Sheet = sheet; Store("used", slotsUsed); Store("focus", focus); SaveFight(); _fightPrompt = null; _fightNews = ""; });
        Later(Refresh);
    }

    void Choices(LinearLayout parent, params (string Text, Action Do)[] options)
    {
        const int perRow = 2;
        foreach (var pair in options.Chunk(perRow))
        {
            var row = Row();
            foreach (var (text, act) in pair) AddW(row, Chip(text, act));
            AddTo(parent, row, Tokens.SpaceXs);
        }
    }

    void BuildBattle(LinearLayout col)
    {
        var s = Fight;
        s.Untrained = Cothik.Core.Effects.Untrained(_c);
        Heading(col, $"Battle · round {s.Round}", Tokens.TextHeadline);
        AddTo(col, Chip("It's my turn", () => Event("Your turn. Everything is refreshed.", f => Battle.StartTurn(f)), true), Tokens.SpaceS);
        AddTo(col, KeyVal("Armour Class", Cothik.Core.Effects.ArmourClass(_c, s).ToString()), Tokens.SpaceS);
        if (s.Untrained) AddTo(col, Tx("Untrained armour: disadvantage on Strength and Dexterity rolls, and no spells."), Tokens.SpaceXs);
        if (Cothik.Core.Effects.Has(_c, "Savage Attacker")) AddTo(col, Tx(Cothik.Core.Effects.FeatNotes["Savage Attacker"], Tokens.TextLabel, Dim), Tokens.SpaceXs);
        if (_fightNews.Length > 0) AddTo(Card(col), Tx(_fightNews, Tokens.TextTitle, null, true), 0);
        if (_fightPrompt != null) AddResult(col, _fightPrompt);
        foreach (var name in s.Conditions) AddTo(col, Tx($"{name}: {Battle.Conditions[name]}"), Tokens.SpaceS);
        foreach (var name in s.Effects) AddTo(col, Tx($"{name}: {Battle.Effects.GetValueOrDefault(name, "Ask the DM what it does.")}"), Tokens.SpaceS);

        var move = Card(col);
        AddTo(move, Tx($"Movement: {Battle.MovementLeft(s)} ft left (speed {Battle.Speed(s)})", Tokens.TextBody, null, true), 0);
        void Walk(int cost, string what)
        {
            if (cost <= Battle.MovementLeft(s)) { Event(what, f => f.Moved += cost); return; }
            _fightNews = "Not enough movement left.";
            Later(Refresh);
        }
        Choices(move,
            ($"Move {MoveStep} ft", () => Walk(MoveStep, $"Moved {MoveStep} ft.")),
            ($"Rough ground {MoveStep} ft", () => Walk(2 * MoveStep, $"Moved {MoveStep} ft over rough ground.")));
        if (s.Has("Prone") && !s.Has("Unconscious"))
            Choices(move, ("Stand up", () =>
            {
                int cost = Battle.Speed(s) / 2;
                if (cost == 0 || cost > Battle.MovementLeft(s)) { _fightNews = "Not enough movement to stand."; Later(Refresh); }
                else Event("You stood up.", f => { f.Moved += cost; f.Conditions.Remove("Prone"); });
            }));
        AddTo(move, Stepper("My speed", () => Fight.BaseSpeed, SpeedMin, SpeedMax, v => { Fight.BaseSpeed = v; SaveFight(); }), Tokens.SpaceXs);

        if (Battle.CanAct(s)) { BuildActions(col, s); BuildExtras(col, s); }
        else AddTo(Card(col), Tx(Rules.CurrentHp(_c) == 0 ? "You can't act. Make a death save on your turn." : "You can't take actions or reactions right now.", Tokens.TextBody, null, true), 0);
        if (Rules.CurrentHp(_c) == 0) BuildDeathSaves(col);
        BuildSpeciesUses(col);
        BuildEvents(col, s);
    }

    void AddDeathSave(string key, int count) =>
        _c.Sheet[key] = Math.Min(DeathSaveMax, (int.TryParse(Value(key), out var n) ? n : 0) + count).ToString();

    void BuildDeathSaves(LinearLayout col)
    {
        var card = Card(col);
        int ok = int.TryParse(Value("ds_ok"), out var a) ? a : 0, bad = int.TryParse(Value("ds_fail"), out var b) ? b : 0;
        AddTo(card, Tx($"Death saves: {ok} passed, {bad} failed", Tokens.TextTitle, null, true), 0);
        if (bad >= DeathSaveMax) AddTo(card, Tx("Three failures: your character has died. Tell the DM."), Tokens.SpaceXs);
        else if (ok >= DeathSaveMax) AddTo(card, Tx("Three successes: you're stable, but still unconscious."), Tokens.SpaceXs);
        else Choices(card,
            ("How to roll", () => { _fightPrompt = Advisor.DeathSave(); Later(Refresh); }),
            ("10 or higher", () => Event("Death save passed.", _ => AddDeathSave("ds_ok", 1))),
            ("9 or lower", () => Event("Death save failed.", _ => AddDeathSave("ds_fail", 1))),
            ("Rolled a 1", () => Event("Two failures.", _ => AddDeathSave("ds_fail", 2))),
            ("Rolled a 20", () => Event("You're up with 1 Hit Point.", f => { _c.CurrentHp = 1; f.Conditions.Remove("Unconscious"); })));
    }

    int UsedUp(string name) => int.TryParse(Value("use:" + name), out var n) ? n : 0;

    void BuildSpeciesUses(LinearLayout col)
    {
        var list = Cothik.Core.Effects.SpeciesUses(_c);
        if (list.Count == 0) return;
        var card = Card(col);
        AddTo(card, Tx("Species abilities", Tokens.TextTitle, null, true), 0);
        foreach (var ability in list)
        {
            var item = ability;
            int left = Math.Max(0, item.Uses - UsedUp(item.Name));
            AddTo(card, Tx($"{item.Name}: {left} of {item.Uses} left. {item.Text}"), Tokens.SpaceS);
            bool endurance = item.Name == "Relentless Endurance";
            if (left > 0 && (!endurance || Rules.CurrentHp(_c) == 0))
                Choices(card, ($"Use {item.Name}", () => UseAbility(item)));
        }
        Choices(card, ("Short rest", () => RestAbilities(list, false)), ("Long rest", () => RestAbilities(list, true)));
    }

    void UseAbility(Cothik.Core.Effects.Limited item)
    {
        if (Fight.Active)
        {
            bool blocked = item.Name != "Relentless Endurance" && (!Battle.CanAct(Fight)
                || (item.Kind == "bonus" && Fight.BonusUsed) || (item.Kind == "reaction" && Fight.ReactionUsed)
                || (item.Kind is "action" or "attack" && Fight.ActionsUsed > Fight.ExtraActions));
            if (blocked) { _fightNews = $"You can't use {item.Name} right now."; Later(Refresh); return; }
        }
        Event($"{item.Name}: {item.Text}", f =>
        {
            _c.Sheet["use:" + item.Name] = (UsedUp(item.Name) + 1).ToString();
            if (item.Name == "Relentless Endurance")
            {
                _c.CurrentHp = 1;
                f.Conditions.Remove("Unconscious");
                f.Conditions.Remove("Prone");
            }
            if (item.Name == "Adrenaline Rush") f.TempHp = Math.Max(f.TempHp, Rules.ProficiencyBonus(_c.Level));
            if (!f.Active) return;
            if (item.Kind == "bonus") f.BonusUsed = true;
            if (item.Kind == "reaction") f.ReactionUsed = true;
            if (item.Kind == "action") f.ActionsUsed++;
            if (item.Kind == "attack" && ++f.Attacks >= Battle.AttacksPerAction(_c)) { f.Attacks = 0; f.ActionsUsed++; }
            if (item.Name == "Adrenaline Rush") f.Dashes++;
            if (item.Name == "Large Form" && !f.Has("Large Form")) f.Effects.Add("Large Form");
        });
    }

    void RestAbilities(List<Cothik.Core.Effects.Limited> list, bool longRest) =>
        Event(longRest ? "Long rest: abilities and spell slots restored." : "Short rest: short-rest abilities restored.", f =>
        {
            foreach (var item in list.Where(x => longRest || x.ShortRest)) _c.Sheet.Remove("use:" + item.Name);
            if (!longRest) return;
            foreach (var key in _c.Sheet.Keys.Where(k => k.StartsWith("free:") || k == "luck_spent").ToList()) _c.Sheet.Remove(key);
            Store("used", Array.Empty<string>());
        });

    void BuildActions(LinearLayout col, BattleState s)
    {
        var card = Card(col);
        int attacks = Battle.AttacksPerAction(_c);
        int allowed = 1 + s.ExtraActions;
        AddTo(card, Tx($"Action: {Math.Max(0, allowed - s.ActionsUsed)} left", Tokens.TextBody, null, true), 0);
        if (s.ActionsUsed < allowed)
        {
            AddTo(card, Tx(attacks > 1 ? $"Attack {s.Attacks + 1} of {attacks}" : "Attack", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            Choices(card, Rules.PlayWeapons(_c).Select(w => (w.Name, (Action)(() =>
            {
                Event(Battle.AttackNote(Fight), f =>
                {
                    if (++f.Attacks < attacks) return;
                    f.Attacks = 0;
                    f.ActionsUsed++;
                });
                _fightPrompt = Advisor.WeaponAttack(_c, w);
            }))).ToArray());
            void Act(string news, Action<BattleState>? more = null) => Event(news, f => { f.ActionsUsed++; f.Attacks = 0; more?.Invoke(f); });
            Choices(card,
                ("Cast a spell", () => { Act("Action used for a spell."); _tab = SpellsTab; }),
                ("Dash", () => Act("Dash: extra movement equal to your speed.", f => f.Dashes++)),
                ("Disengage", () => Act("Disengaged until your next turn.", f => f.Effects.Add("Disengaged"))),
                ("Dodge", () => Act("Dodging until your next turn.", f => f.Effects.Add("Dodging"))),
                ("Help", () => Act("Help: give an ally advantage on their next check or attack.")),
                ("Hide", () => Act("Hide: make a Stealth check, DC 15.")),
                ("Ready", () => Act("Ready: tell the DM your trigger. It uses your reaction later.")),
                ("Something else", () => Act("Tell the DM what you try. They'll name the roll.")));
        }
        int surges = _c.ClassName != "Fighter" || _c.Level < SurgeLevel ? 0 : _c.Level >= SecondSurgeLevel ? 2 : 1;
        if (surges > s.SurgeUsed)
            Choices(card, ("Action Surge (extra action)", () => Event("Action Surge: one more action, but not a spell.", f => { f.ExtraActions++; f.SurgeUsed++; })));
        else if (surges > 0)
            Choices(card, ("I rested: restore Action Surge", () => Event("Action Surge restored.", f => f.SurgeUsed = 0)));
    }

    void BuildExtras(LinearLayout col, BattleState s)
    {
        var card = Card(col);
        AddTo(card, Tx($"Bonus action: {(s.BonusUsed ? "used" : "ready")}", Tokens.TextBody, null, true), 0);
        if (!s.BonusUsed)
        {
            var bonus = new List<string> { "Drink a healing potion", "Second weapon (Light)", "Bonus action spell" };
            var classBonus = _c.ClassName switch
            {
                "Barbarian" => "Rage",
                "Bard" => "Bardic Inspiration",
                "Druid" when _c.Level >= 2 => "Wild Shape",
                "Fighter" => "Second Wind",
                "Monk" => "Unarmed strike",
                "Paladin" => "Lay On Hands",
                "Ranger" => "Hunter's Mark",
                "Rogue" when _c.Level >= 2 => "Cunning Action",
                "Sorcerer" => "Innate Sorcery",
                _ => null,
            };
            if (classBonus != null) bonus.Insert(0, classBonus);
            Choices(card, bonus.Select(b => (b, (Action)(() => Event($"Bonus action: {b}.", f => f.BonusUsed = true)))).ToArray());
        }
        bool noReaction = s.ReactionUsed || s.Has("Slow");
        AddTo(card, Tx($"Reaction: {(noReaction ? "not available" : "ready")}", Tokens.TextBody, null, true), Tokens.SpaceM);
        if (!noReaction)
            Choices(card,
                ("Enemy left my reach", () => Event($"Opportunity attack: one melee attack. {Battle.AttackNote(s)}", f => f.ReactionUsed = true)),
                ("Other reaction", () => Event("Reaction used.", f => f.ReactionUsed = true)));
    }

    void BuildEvents(LinearLayout col, BattleState s)
    {
        var card = Card(col);
        AddTo(card, Tx("What just happened?", Tokens.TextTitle, null, true), 0);
        Field(card, $"Amount (temporary HP: {s.TempHp})", Edit(_amount.ToString(), "Number the DM said", v => _amount = int.TryParse(v, out var n) ? Math.Clamp(n, 0, 1000) : 0, number: true));
        Choices(card,
            ("I took damage", () => Event("", f =>
            {
                var focus = Stored("focus").FirstOrDefault();
                if (Rules.CurrentHp(_c) == 0 && _amount > f.TempHp) AddDeathSave("ds_fail", 1);
                _fightNews = Battle.Damage(_c, f, _amount, focus, out bool lost);
                if (lost) Store("focus", Array.Empty<string>());
            })),
            ("I was healed", () => Event($"Healed {_amount}.", f =>
            {
                if (_amount <= 0) return;
                _c.CurrentHp = Math.Min(Rules.MaxHp(_c), Rules.CurrentHp(_c) + _amount);
                f.Conditions.Remove("Unconscious");
            })),
            ("Temporary HP", () => Event($"Temporary HP: {Math.Max(s.TempHp, _amount)}.", f => f.TempHp = Math.Max(f.TempHp, _amount))),
            ("A round ended", () => Event("New round.", f => f.Round++)));

        Choices(card, ($"DM asked for a saving throw {(_showSaves ? "▴" : "▾")}", () => { _showSaves = !_showSaves; Later(Refresh); }));
        if (_showSaves)
            Choices(card, Abilities.All.Select(a => (a.Name(), (Action)(() =>
            {
                _fightNews = Battle.SaveNote(Fight, a, out bool fails);
                _fightPrompt = fails ? null : Advisor.SavingThrow(_c, a);
                Later(Refresh);
            }))).ToArray());

        void Toggles(string title, bool open, Action flip, IEnumerable<string> names, List<string> active)
        {
            Choices(card, ($"{title} {(open ? "▴" : "▾")}", () => { flip(); Later(Refresh); }));
            if (!open) return;
            Choices(card, names.Select(n => ($"{(active.Contains(n) ? "✓ " : "")}{n}", (Action)(() =>
                Event(active.Contains(n) ? $"{n} ended." : $"You have {n}.", f =>
                {
                    var list = Battle.Conditions.ContainsKey(n) ? f.Conditions : f.Effects;
                    if (!list.Remove(n)) list.Add(n);
                    if (!Battle.CanAct(f)) Store("focus", Array.Empty<string>());
                })))).ToArray());
        }
        Toggles("A condition", _showConditions, () => _showConditions = !_showConditions, Battle.Conditions.Keys, s.Conditions);
        Toggles("A spell or effect on me", _showEffects, () => _showEffects = !_showEffects, Battle.Effects.Keys, s.Effects);
        AddTo(card, Stepper("Exhaustion", () => Fight.Exhaustion, 0, ExhaustionMax, v => { Fight.Exhaustion = v; SaveFight(); Later(Refresh); }), Tokens.SpaceS);
        Choices(card, ("The battle is over", () => Event("Battle over.", f =>
        {
            Battle.StartTurn(f);
            f.Active = false;
            f.Round = 1;
        })));
    }
}
