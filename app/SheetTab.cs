using System;
using System.Collections.Generic;
using System.Linq;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

public partial class MainActivity
{
    const int DetailsPage = 7, AboutPage = 8, BagPage = 9, DeathSaveMax = 3, CountMax = 999999, CountMin = 0;
    const string Blank = "Choose…", Typed = "Other (type it)";

    string Value(string key) => _c.Sheet.GetValueOrDefault(key, "");

    void Put(string key, string value) { _c.Sheet[key] = value; Save(); }

    static string SheetTitle(int page) => page == DetailsPage ? "Sheet details" : page == AboutPage ? "About you" : "Equipment and coins";

    void TextField(LinearLayout g, string label, string key, string hint = "", bool long_ = false) =>
        Field(g, label, Edit(Value(key), hint, v => Put(key, v), multiline: long_));

    void Pick(LinearLayout g, string label, string key, IEnumerable<string> options) =>
        Field(g, label, DropOptional(options, Value(key), Blank, v => Put(key, v)));

    void Count(LinearLayout g, string label, string key, int max) =>
        AddTo(g, Stepper(label, () => int.TryParse(Value(key), out var n) ? n : 0, CountMin, max, v => Put(key, v.ToString())), Tokens.SpaceS);

    void Flag(LinearLayout g, string label, string key) =>
        AddTo(g, Tick(label, Value(key) == "1", on => Put(key, on ? "1" : "")), Tokens.SpaceXs);

    void Number(LinearLayout g, string label, string key) =>
        Field(g, label, Edit(Value(key), "0", v => Put(key, int.TryParse(v, out var n) ? Math.Clamp(n, 0, CountMax).ToString() : ""), number: true));

    /// <summary>Lineage, ancestry, size and other choices under the chosen species.</summary>
    void BuildSpeciesOptions(LinearLayout g)
    {
        var info = SpeciesData.Find(_c);
        if (info == null) return;
        var card = Card(g);
        AddTo(card, Tx(info.Traits), 0);

        if (info.Choices != null)
        {
            Field(card, info.ChoiceLabel, DropOptional(info.Choices.Select(x => x.Name), SpeciesData.Choice(_c), Blank, v => { Put("sp_choice", v); NormalizeHp(); Later(Refresh); }));
            var chosen = info.Choices.FirstOrDefault(x => x.Name == SpeciesData.Choice(_c));
            if (chosen.Name != null) AddTo(card, Tx(chosen.Gives), Tokens.SpaceXs);
        }
        var sizes = info.Sizes.Split(',');
        if (sizes.Length > 1) Pick(card, "Size", "size", sizes);
        if (_c.Species is "Elf" or "Gnome" or "Tiefling") Pick(card, "Spellcasting ability for species spells", "sp_ability", new[] { "Intelligence", "Wisdom", "Charisma" });
        var skills = SpeciesData.SkillOptions(_c);
        if (skills.Length > 0)
            Field(card, "Extra skill from your species", DropOptional(skills, Value("sp_skill"), Blank, v =>
            {
                if (Value("sp_added") == "1") _c.SkillProficiencies.Remove(Value("sp_skill"));
                bool add = v.Length > 0 && !Rules.HasSkill(_c, v);
                if (add) _c.SkillProficiencies.Add(v);
                _c.Sheet["sp_added"] = add ? "1" : "";
                Put("sp_skill", v);
            }));
        if (_c.Species == "Human") Pick(card, "Extra Origin feat", "sp_feat", SpeciesData.OriginFeats);
    }

    void ClearSpeciesChoices()
    {
        if (Value("sp_added") == "1") _c.SkillProficiencies.Remove(Value("sp_skill"));
        foreach (var key in new[] { "sp_choice", "sp_skill", "sp_added", "sp_feat", "sp_ability", "size" }) _c.Sheet.Remove(key);
    }

    void BuildSheetPage(LinearLayout g, int page)
    {
        if (page == AboutPage) BuildAbout(g);
        else if (page == BagPage) BuildBag(g);
        else BuildDetails(g);
    }

    void BuildDetails(LinearLayout g)
    {
        Field(g, "Experience points", Edit(_c.Xp.ToString(), "0", v => { _c.Xp = int.TryParse(v, out var n) ? Math.Clamp(n, 0, CountMax) : 0; Save(); }, number: true));
        Flag(g, "Heroic Inspiration", "inspiration");
        Number(g, "Armour Class", "ac");
        Flag(g, "Using a shield", "shield");
        var info = SpeciesData.Find(_c);
        AddTo(g, KeyVal("Speed", $"{SpeciesData.Speed(_c)} ft"), Tokens.SpaceS);
        AddTo(g, KeyVal("Size", Value("size").Length > 0 ? Value("size") : info?.Sizes.Split(',')[0] ?? "Choose a species"), Tokens.SpaceXs);
        AddTo(g, Stepper("Temporary Hit Points", () => Fight.TempHp, 0, 999, v => { Fight.TempHp = v; SaveFight(); }), Tokens.SpaceS);
        Count(g, $"Hit Dice spent (of {_c.Level})", "hd_spent", _c.Level);
        Count(g, "Death save successes", "ds_ok", DeathSaveMax);
        Count(g, "Death save failures", "ds_fail", DeathSaveMax);

        Heading(g, "Features and feats");
        foreach (var f in GameData.FindClass(_c.ClassName)?.Features?.Where(f => f.Level <= _c.Level) ?? Enumerable.Empty<ClassFeature>())
            AddTo(g, Tx($"{f.Name}: {f.Summary}"), Tokens.SpaceXs);
        var feats = _c.Feats.Append(Value("sp_feat")).Where(x => x.Length > 0).ToList();
        AddTo(g, Tx(feats.Count > 0 ? "Feats: " + string.Join(", ", feats) : "Feats: none recorded", Tokens.TextBody, Dim), Tokens.SpaceS);

        Heading(g, "Training and proficiencies");
        foreach (var name in new[] { "Light armour", "Medium armour", "Heavy armour", "Shields" }) Flag(g, name, "train_" + name);
        TextField(g, "Weapon proficiencies", "prof_weapons", "For example, simple and martial", true);
        TextField(g, "Tool proficiencies", "prof_tools", "For example, thieves' tools", true);
        TextField(g, "Other class features and notes", "features", "Anything your class gave you", true);
    }

    void BuildAbout(LinearLayout g)
    {
        Pick(g, "Alignment", "alignment", new[] { "Lawful Good", "Neutral Good", "Chaotic Good", "Lawful Neutral", "Neutral", "Chaotic Neutral", "Lawful Evil", "Neutral Evil", "Chaotic Evil", "Unaligned" });

        var gods = new[] { "None", "Bahamut", "Chauntea", "Corellon", "Garl Glittergold", "Gruumsh", "Helm", "Ilmater", "Kelemvor", "Lathander", "Lolth", "Mielikki", "Moradin", "Mystra", "Oghma", "Selûne", "Shar", "Silvanus", "Tempus", "Tiamat", "Tymora", "Tyr", "Yondalla", Typed };
        var god = Value("deity");
        bool typed = god == Typed || (god.Length > 0 && !gods.Contains(god));
        Field(g, "Religion or deity (ask your DM which gods exist)", DropOptional(gods, typed ? Typed : god, Blank, v => { Put("deity", v); Later(Refresh); }));
        if (typed) Field(g, "Deity or faith name", Edit(god == Typed ? "" : god, "Type the name", v => Put("deity", v.Length > 0 ? v : Typed)));

        Heading(g, "Languages");
        AddTo(g, Tx("You know Common plus two more. Others come from features.", Tokens.TextLabel, Dim), 0);
        foreach (var name in new[] { "Common", "Common Sign Language", "Draconic", "Dwarvish", "Elvish", "Giant", "Gnomish", "Goblin", "Halfling", "Orc", "Abyssal", "Celestial", "Deep Speech", "Druidic", "Infernal", "Primordial", "Sylvan", "Thieves' Cant", "Undercommon" })
            Flag(g, name, "lang_" + name);

        TextField(g, "Appearance", "appearance", "What people see", true);
        TextField(g, "Personality", "personality", "How you behave", true);
        Field(g, "Backstory and notes", Edit(_c.Notes, "Where you came from", v => { _c.Notes = v; Save(); }, multiline: true));
    }

    void BuildBag(LinearLayout g)
    {
        TextField(g, "Equipment", "equipment", "One item per line", true);
        Heading(g, "Coins");
        foreach (var (label, key) in new[] { ("Copper (CP)", "cp"), ("Silver (SP)", "sp"), ("Electrum (EP)", "ep"), ("Gold (GP)", "gp"), ("Platinum (PP)", "pp") })
            Number(g, label, "coin_" + key);
        Heading(g, "Magic item attunement (up to 3)");
        for (int i = 1; i <= 3; i++) TextField(g, $"Attuned item {i}", "attune" + i);
    }
}
