using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// Character-tab pages added for play: armour and items, languages and tools, features, feats and picks.
public partial class MainActivity
{
    string _newItem = "";
    string _newFeat = "";
    string _newFeatAbility = "";

    static int AmountOf(string text) => int.TryParse(text, out var n) ? Math.Max(0, n) : 0;

    // ------------------------------------------------------------------ Armour and items

    void BuildGearPage(LinearLayout g)
    {
        var (ac, how) = Gear.ArmorClass(_c);
        var summary = Card(g);
        AddTo(summary, Tx($"Armor Class {ac}", Tokens.TextTitle, Accent, true), 0);
        AddTo(summary, Tx(how, Tokens.TextLabel, Dim), Tokens.SpaceXs);
        foreach (var w in Gear.ArmorWarnings(_c)) AddTo(summary, Tx(w, Tokens.TextLabel, Accent), Tokens.SpaceXs);

        Field(g, "Armour you wear", DropOptional(Gear.BodyArmorNames, _c.Armor, "No armour", v => { _c.Armor = v; Save(); Later(Refresh); }));
        AddTo(g, Tick("I carry a Shield", _c.Shield, on => { _c.Shield = on; Save(); Later(Refresh); }), Tokens.SpaceS);
        AddTo(g, Stepper("Extra AC (magic items, spells)", () => _c.AcBonus, -5, 10, v => { _c.AcBonus = v; Save(); }), Tokens.SpaceS);
        AddTo(g, Stepper("Extra Speed in feet", () => _c.SpeedBonus, -30, 30, v => { _c.SpeedBonus = v; Save(); }), Tokens.SpaceS);

        SectionLabel(g, "Coins");
        Field(g, "Platinum (PP)", Edit(_c.Pp.ToString(), "0", v => { _c.Pp = AmountOf(v); Save(); }, number: true));
        Field(g, "Gold (GP)", Edit(_c.Gp.ToString(), "0", v => { _c.Gp = AmountOf(v); Save(); }, number: true));
        Field(g, "Electrum (EP)", Edit(_c.Ep.ToString(), "0", v => { _c.Ep = AmountOf(v); Save(); }, number: true));
        Field(g, "Silver (SP)", Edit(_c.Sp.ToString(), "0", v => { _c.Sp = AmountOf(v); Save(); }, number: true));
        Field(g, "Copper (CP)", Edit(_c.Cp.ToString(), "0", v => { _c.Cp = AmountOf(v); Save(); }, number: true));

        SectionLabel(g, "Your pack");
        if (_c.Inventory.Count == 0) AddTo(g, Tx("Nothing yet.", Tokens.TextBody, Dim), Tokens.SpaceS);
        foreach (var item in _c.Inventory.ToList())
        {
            var it = item;
            var card = NewCard();
            AddTo(g, card, Tokens.SpaceS);
            AddTo(card, Stepper(it.Name, () => it.Qty, 0, 999, v => { it.Qty = v; if (v == 0) _c.Inventory.Remove(it); Save(); }), 0);
            AddTo(card, Tick($"Attuned ({Gear.AttunedCount(_c)} of 3 attunement slots)", it.Attuned, on => Attune(it, on)), Tokens.SpaceXs);
        }
        Field(g, "Add an item", Edit(_newItem, "For example, Rope (50 ft)", v => _newItem = v));
        AddTo(g, Chip("Add to my pack", () =>
        {
            if (string.IsNullOrWhiteSpace(_newItem)) return;
            Gear.AddItem(_c, _newItem);
            _newItem = "";
            Save();
            Later(Refresh);
        }), Tokens.SpaceS);

        SectionLabel(g, "Starting gear");
        AddTo(g, Tx("Fills your pack from the starting equipment option you chose on the weapons page, sets the armour and shield it includes, and adds the gold. Tap one button, once. Tapping again adds it again.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        AddTo(g, Chip("Add my kit and background gear", () => Changed(() =>
        {
            Gear.ApplyStartingGear(_c);
            return "Starting gear added to your pack.";
        })), Tokens.SpaceS);
        AddTo(g, Chip("Add my kit, and take the background's gold", () => Changed(() =>
        {
            Gear.ApplyStartingGear(_c, backgroundItems: false);
            return "Starting gear added to your pack.";
        })), Tokens.SpaceS);
    }

    void Attune(InventoryItem item, bool on)
    {
        if (on && Gear.AttunedCount(_c) >= 3)
        {
            Offer("You can be attuned to three items at once.", () => { });
            Later(Refresh);
            return;
        }
        item.Attuned = on;
        Save();
        Later(Refresh);
    }

    // ------------------------------------------------------------------ Languages and tools

    void KnownList(LinearLayout g, List<string> list, string label, Action<string>? remover = null)
    {
        for (int i = 0; i < list.Count; i++)
        {
            string name = list[i];
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            row.AddView(Tx(name), new LinearLayout.LayoutParams(0, Wrap, 1f));
            var remove = Chip("Remove", () => { if (remover != null) remover(name); else list.Remove(name); Save(); Later(Refresh); });
            remove.ContentDescription = $"Remove {name} from {label}";
            row.AddView(remove);
            AddTo(g, row, Tokens.SpaceXs);
        }
    }

    void BuildTrainingPage(LinearLayout g)
    {
        var k = Features.Class(_c);
        var bg = GameData.FindBackground(_c.Background);
        var info = Card(g);
        AddTo(info, Tx("Trained from your class and background", Tokens.TextLabel, Dim), 0);
        if (k != null)
        {
            AddTo(info, Tx($"Armour: {k.ArmorTraining}", Tokens.TextBody), Tokens.SpaceXs);
            AddTo(info, Tx($"Weapons: {k.WeaponProficiencies}", Tokens.TextBody), Tokens.SpaceXs);
            if (!string.IsNullOrEmpty(k.ToolProficiencies)) AddTo(info, Tx($"Tools: {k.ToolProficiencies}", Tokens.TextBody), Tokens.SpaceXs);
        }
        if (bg != null && bg.ToolText().Length > 0) AddTo(info, Tx($"Background tool: {bg.ToolText()}", Tokens.TextBody), Tokens.SpaceXs);

        SectionLabel(g, "Languages");
        AddTo(g, Tx("You always know Common. Your book gives you two more to choose.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        KnownList(g, _c.Languages, "languages");
        var all = GameData.Equipment.StandardLanguages.Concat(GameData.Equipment.RareLanguages)
            .Where(l => l != "Common" && !_c.Languages.Contains(l)).ToList();
        Field(g, "Add a language", DropOptional(all, "", "Choose a language", v => { if (v.Length > 0) { _c.Languages.Add(v); Save(); Later(Refresh); } }));

        SectionLabel(g, "Tools");
        KnownList(g, _c.ToolProficiencies, "tools");
        var tools = GameData.Equipment.Tools.Where(t => !_c.ToolProficiencies.Contains(t)).ToList();
        Field(g, "Add a tool", DropOptional(tools, "", "Choose a tool", v => { if (v.Length > 0) { _c.ToolProficiencies.Add(v); Save(); Later(Refresh); } }));
    }

    // ------------------------------------------------------------------ Features

    void BuildFeaturesPage(LinearLayout g)
    {
        var res = Features.Resistances(_c);
        var sp = Features.Species(_c);
        var facts = new List<string>();
        if (res.Count > 0) facts.Add("Resistant to " + string.Join(" and ", res) + " damage.");
        int dv = sp?.Choice?.Darkvision != null && sp.Choice.Darkvision.TryGetValue(_c.SpeciesChoice ?? "", out var d) ? d : sp?.Darkvision ?? 0;
        if (dv > 0) facts.Add($"Darkvision {dv} ft.");
        if (facts.Count > 0) AddTo(Card(g), Tx(string.Join(" ", facts), Tokens.TextBody), 0);

        foreach (var section in Features.Sections(_c))
        {
            Heading(g, section.Title);
            foreach (var line in section.Lines)
            {
                var card = Card(g);
                AddTo(card, Tx(line.Level > 0 ? $"{line.Name} (level {line.Level})" : line.Name, Tokens.TextBody, Accent, true), 0);
                if (line.Summary.Length > 0) AddTo(card, Tx(line.Summary, Tokens.TextLabel), Tokens.SpaceXs);
            }
        }
        AddTo(g, Tx("These are short reminders in our own words. Your Player's Handbook has the full rules.", Tokens.TextLabel, Dim), Tokens.SpaceM);
    }

    // ------------------------------------------------------------------ Feats and picks

    void BuildClassPicks(LinearLayout g)
    {
        foreach (var pick in Picks.For(_c))
        {
            var p = pick;
            var chosen = Picks.Get(_c, p.Key);
            void Keep(IEnumerable<string> values) { Picks.Set(_c, p.Key, values); Save(); Later(Refresh); }

            if (p.AsList)
            {
                SectionLabel(g, p.Label);
                AddTo(g, Tx($"{chosen.Count} of {p.Count} chosen", Tokens.TextLabel, Dim), Tokens.SpaceXs);
                foreach (var option in p.Options)
                {
                    var o = option;
                    AddTo(g, Tick($"{o.Name}\n{o.Summary}", chosen.Contains(o.Name), on =>
                    {
                        var now = Picks.Get(_c, p.Key);
                        now.Remove(o.Name);
                        if (on && now.Count >= p.Count) Offer($"You can have {p.Count}. Untick one first.", () => { });
                        else if (on) now.Add(o.Name);
                        Keep(now);
                    }), Tokens.SpaceXs);
                }
                continue;
            }
            for (int i = 0; i < p.Count; i++)
            {
                int slot = i;
                string current = slot < chosen.Count ? chosen[slot] : "";
                var options = p.Options.Select(o => o.Name).Where(n => n == current || !chosen.Contains(n)).ToList();
                Field(g, p.Count > 1 ? $"{p.Label} {slot + 1}" : p.Label, DropOptional(options, current, "Choose one", v =>
                {
                    var now = Picks.Get(_c, p.Key);
                    if (slot < now.Count) now[slot] = v; else now.Add(v);
                    Keep(now);
                }));
                var about = p.Options.FirstOrDefault(o => o.Name == current)?.Summary;
                if (!string.IsNullOrEmpty(about)) AddTo(g, Tx(about, Tokens.TextLabel, Dim), Tokens.SpaceXs);
            }
        }
    }

    /// <summary>The choice inside a species (ancestry, lineage, legacy) and the Human's extra feat.</summary>
    void BuildSpeciesPicks(LinearLayout g)
    {
        var sp = Features.Species(_c);
        if (sp?.Choice != null)
            Field(g, sp.Choice.Label, DropOptional(sp.Choice.Options, _c.SpeciesChoice, "Choose one", v => { _c.SpeciesChoice = v; Save(); Later(Refresh); }));
        if (sp?.Effects.OriginFeat == true)
        {
            var origin = GameData.Feats.Where(f => f.Category == "Origin").Select(f => f.Name).ToList();
            Field(g, "Extra Origin feat (Human, Versatile)", DropOptional(origin, _c.SpeciesFeat, "Choose a feat", v => { _c.SpeciesFeat = v; Save(); Later(Refresh); }));
        }
    }

    void BuildChoicesPage(LinearLayout g)
    {
        BuildSpeciesPicks(g);
        BuildClassPicks(g);
        var bgFeat = GameData.FindBackground(_c.Background)?.Feat;
        if (!string.IsNullOrEmpty(bgFeat)) AddTo(g, Tx($"Origin feat from your background: {bgFeat}", Tokens.TextBody, null, true), Tokens.SpaceM);

        int styles = Features.FightingStylesAllowed(_c);
        if (styles > 0)
        {
            var options = GameData.Feats.Where(f => f.Category == "Fighting Style").Select(f => f.Name).ToList();
            var chosen = Features.FightingStyles(_c);
            for (int i = 0; i < styles; i++)
            {
                int slot = i;
                string current = slot < chosen.Count ? chosen[slot] : "";
                Field(g, styles > 1 ? $"Fighting Style {slot + 1}" : "Fighting Style", DropOptional(options, current, "Choose a style", v =>
                {
                    var list = Features.FightingStyles(_c);
                    while (list.Count <= slot) list.Add("");
                    list[slot] = v;
                    _c.FightingStyle = string.Join(";", list.Where(x => x.Length > 0));
                    Save();
                    Later(Refresh);
                }));
            }
            if (_c.ClassName == "Paladin" || _c.ClassName == "Ranger")
                AddTo(g, Tx("Blessed Warrior and Druidic Warrior (two cantrips instead of a style) are added on the Spells tab.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        }

        int masteries = Features.WeaponMasteryCount(_c);
        if (masteries > 0)
        {
            SectionLabel(g, "Weapon Mastery");
            AddTo(g, Tx($"{_c.WeaponMasteries.Count} of {masteries} chosen. A mastery adds a bonus effect when you attack with that weapon.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            foreach (var name in Gear.MasteryChoices(_c))
            {
                string weapon = name;
                bool on = _c.WeaponMasteries.Any(m => m.Equals(weapon, StringComparison.OrdinalIgnoreCase));
                string mastery = Gear.FindWeaponData(weapon)?.Mastery ?? "";
                AddTo(g, Tick($"{weapon}: {mastery}", on, now =>
                {
                    _c.WeaponMasteries.RemoveAll(m => m.Equals(weapon, StringComparison.OrdinalIgnoreCase));
                    if (now && _c.WeaponMasteries.Count >= masteries)
                        Offer($"You can have mastery with {masteries} weapon kinds. Untick one first.", () => { });
                    else if (now) _c.WeaponMasteries.Add(weapon);
                    Save();
                    Later(Refresh);
                }), Tokens.SpaceXs);
            }
        }

        int expertise = Rules.ExpertiseAllowed(_c);
        if (expertise > 0)
        {
            SectionLabel(g, "Expertise");
            AddTo(g, Tx($"{_c.Expertise.Count} of {expertise} chosen. Expertise doubles your proficiency bonus on a skill you are trained in.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            foreach (var skill in Rules.ExpertiseOptions(_c))
            {
                string name = skill;
                bool on = _c.Expertise.Any(m => m.Equals(name, StringComparison.OrdinalIgnoreCase));
                AddTo(g, Tick(name, on, now =>
                {
                    _c.Expertise.RemoveAll(m => m.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (now && _c.Expertise.Count >= expertise)
                        Offer($"You can have Expertise in {expertise} skills. Untick one first.", () => { });
                    else if (now) _c.Expertise.Add(name);
                    Save();
                    Later(Refresh);
                }), Tokens.SpaceXs);
            }
        }

        SectionLabel(g, "Feats you have taken");
        if (_c.Feats.Count == 0) AddTo(g, Tx("None yet. Level-ups add them for you.", Tokens.TextBody, Dim), Tokens.SpaceXs);
        KnownList(g, _c.Feats, "feats", f => LevelUp.RemoveFeat(_c, f));
        var names = GameData.Feats.Where(f => f.Category != "Fighting Style").Select(f => f.Name).ToList();
        AddTo(g, Tx("Joining at a higher level? Add the feats you already have. Change your scores on the Scores page: a feat's +1 is not added here.", Tokens.TextLabel, Dim), Tokens.SpaceS);
        Field(g, "Add a feat", DropOptional(names, _newFeat, "Choose a feat", v => { _newFeat = v; Later(Refresh); }));
        if (_newFeat.StartsWith("Resilient", StringComparison.OrdinalIgnoreCase))
            Field(g, "Resilient: which saving throw?", DropOptional(Abilities.All.Select(a => a.Name()), _newFeatAbility, "Choose an ability", v => { _newFeatAbility = v; Later(Refresh); }));
        if (_newFeat.Length > 0)
        {
            bool needsAbility = _newFeat.StartsWith("Resilient", StringComparison.OrdinalIgnoreCase);
            AddTo(g, Chip("Add this feat", () =>
            {
                if (needsAbility && _newFeatAbility.Length == 0) return;
                LevelUp.AddFeat(_c, needsAbility ? $"{_newFeat} ({_newFeatAbility})" : _newFeat);
                _newFeat = "";
                _newFeatAbility = "";
                Save();
                Later(Refresh);
            }), Tokens.SpaceS);
        }
    }
}
