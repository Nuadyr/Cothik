namespace Cothik.Core;

/// <summary>One limited-use feature on the Play tab: how many uses, how many are spent, and when they return.</summary>
public sealed record ResourceStatus(string Id, string Name, int Max, int Used, string Refresh, string Note)
{
    public int Left => Math.Max(0, Max - Used);

    public string RefreshText => Refresh switch
    {
        "short" => "Short or Long Rest",
        "short1" => "1 per Short Rest, all on a Long Rest",
        _ => "Long Rest",
    };
}

public static class LimitedUse
{
    static string Slug(string name) => new string(name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');

    sealed record Def(string Name, int Max, string Refresh, string Note = "");

    static int Mod(Character c, Ability a) => Math.Max(1, Rules.AbilityBonus(c, a));

    static int Pb(Character c, string uses) =>
        uses.Equals("pb", StringComparison.OrdinalIgnoreCase) ? Rules.ProficiencyBonus(c.Level) : int.TryParse(uses, out var n) ? n : 1;

    static IEnumerable<Def> ClassDefs(Character c)
    {
        int lvl = c.Level;
        int X(string key) => Features.Attribute(c, key);
        switch (c.ClassName)
        {
            case "Barbarian":
                yield return new Def("Rage", X("rage_count"), "short1", $"Bonus Action, lasts 1 minute. Extra damage +{X("rage_damage_bonus")}.");
                break;
            case "Bard":
                yield return new Def("Bardic Inspiration", Mod(c, Ability.Cha), lvl >= 5 ? "short" : "long", $"Gives a d{X("bardic_inspiration_die")} to an ally.");
                break;
            case "Cleric":
                if (X("channel_divinity_charges") > 0) yield return new Def("Channel Divinity", X("channel_divinity_charges"), "short1");
                if (lvl >= 10) yield return new Def("Divine Intervention", 1, "long", "Cast a Cleric spell of level 5 or lower free.");
                break;
            case "Druid":
                if (X("wild_shape_uses") > 0) yield return new Def("Wild Shape", X("wild_shape_uses"), "short1");
                break;
            case "Fighter":
                yield return new Def("Second Wind", X("second_wind_uses"), "short1", $"Heal 1d10 + {lvl}.");
                if (X("action_surge_uses") > 0) yield return new Def("Action Surge", X("action_surge_uses"), "short");
                if (X("indomitable_uses") > 0) yield return new Def("Indomitable", X("indomitable_uses"), "long");
                break;
            case "Monk":
                if (X("focus_points") > 0) yield return new Def("Focus Points", X("focus_points"), "short");
                if (lvl >= 2) yield return new Def("Uncanny Metabolism", 1, "long");
                break;
            case "Paladin":
                yield return new Def("Lay On Hands", 5 * lvl, "long", "A pool of Hit Points. Spend as many as you like.");
                if (lvl >= 2) yield return new Def("Free Divine Smite", 1, "long");
                if (X("channel_divinity_charges") > 0) yield return new Def("Channel Divinity", X("channel_divinity_charges"), "short1");
                break;
            case "Ranger":
                yield return new Def("Free Hunter's Mark", X("favored_enemies"), "long");
                if (lvl >= 10) yield return new Def("Tireless", Mod(c, Ability.Wis), "long", "Temporary HP: 1d8 + Wisdom.");
                if (lvl >= 14) yield return new Def("Nature's Veil", Mod(c, Ability.Wis), "long");
                break;
            case "Rogue":
                if (lvl >= 20) yield return new Def("Stroke of Luck", 1, "short");
                break;
            case "Sorcerer":
                if (X("sorcery_points") > 0) yield return new Def("Sorcery Points", X("sorcery_points"), "long");
                yield return new Def("Innate Sorcery", 2, "long");
                break;
            case "Warlock":
                if (lvl >= 2) yield return new Def("Magical Cunning", 1, "long");
                foreach (int arcanum in new[] { 11, 13, 15, 17 })
                    if (lvl >= arcanum) yield return new Def($"Mystic Arcanum (level {6 + (arcanum - 11) / 2})", 1, "long");
                break;
            case "Wizard":
                yield return new Def("Arcane Recovery", 1, "long", $"Recover slots worth up to {(lvl + 1) / 2} levels on a Short Rest.");
                break;
        }
    }

    static IEnumerable<Def> SubclassDefs(Character c)
    {
        string sub = CharacterBuild.Subclass(c);
        int lvl = c.Level;
        if (sub == "Path of the Berserker" && lvl >= 14) yield return new Def("Intimidating Presence", 1, "long", "A Rage use restores it.");
        if (sub == "Circle of the Land" && lvl >= 6) yield return new Def("Natural Recovery (free circle spell)", 1, "long");
        if (sub == "Warrior of the Open Hand" && lvl >= 6) yield return new Def("Wholeness of Body", Mod(c, Ability.Wis), "long");
        if (sub == "Oath of Devotion" && lvl >= 20) yield return new Def("Holy Nimbus", 1, "long");
        if (sub == "Draconic Sorcery" && lvl >= 14) yield return new Def("Dragon Wings", 1, "long", "3 Sorcery Points restore it.");
        if (sub == "Fiend Patron" && lvl >= 6) yield return new Def("Dark One's Own Luck", Mod(c, Ability.Cha), "long");
        if (sub == "Fiend Patron" && lvl >= 14) yield return new Def("Hurl Through Hell", 1, "long", "A Pact slot restores it.");
    }

    static IEnumerable<Def> DataDefs(Character c)
    {
        var sp = Features.Species(c);
        if (sp != null)
            foreach (var r in sp.Resources)
            {
                if (r.Name == "Celestial Revelation" && c.Level < 3) continue;
                yield return new Def(r.Name, Pb(c, r.Uses), r.Refresh, SpeciesNote(c, r.Name));
            }
        foreach (var d in SpeciesExtras(c)) yield return d;
        foreach (var f in Features.AllFeatNames(c).Select(GameData.FindFeat).Where(f => f?.Effects.Resources != null))
            foreach (var r in f!.Effects.Resources!)
                yield return new Def(r.Name, Pb(c, r.Uses), r.Refresh);
    }

    static IEnumerable<Def> SpeciesExtras(Character c)
    {
        int pb = Rules.ProficiencyBonus(c.Level);
        if (c.Species == "Dwarf") yield return new Def("Stonecunning", pb, "long", "Bonus Action: Tremorsense 60 ft for 10 minutes while touching stone.");
        if (c.Species == "Dragonborn" && c.Level >= 5) yield return new Def("Draconic Flight", 1, "long", "Bonus Action: fly at your Speed for 10 minutes.");
        if (c.Species == "Goliath" && c.Level >= 5) yield return new Def("Large Form", 1, "long", "Bonus Action: Large for 10 minutes, +10 ft Speed, advantage on Strength checks.");
        if (c.Species == "Gnome" && c.SpeciesChoice == "Forest Gnome") yield return new Def("Speak with Animals", pb, "long", "Cast it without a spell slot.");
        foreach (var name in Effects.Granted(c))
            if (name != "Speak with Animals" && GameData.FindSpell(name) is { Level: > 0 })
                yield return new Def(FreeCastName(name), 1, "long", "From your species: cast it without a spell slot.");
    }

    static string SpeciesNote(Character c, string name)
    {
        // The Goliath counter has one name; the ability behind it is the chosen ancestry.
        if (name == "Giant Ancestry power") name = SpeciesData.Choice(c);
        string text = Effects.SpeciesUses(c).FirstOrDefault(u => u.Name == name)?.Text ?? "";
        if (name != "Breath Weapon") return text;
        var type = Features.Species(c)?.Choice?.Resistance?.GetValueOrDefault(c.SpeciesChoice ?? "");
        return type == null ? "Choose your draconic ancestry to set the damage type. " + text : $"{type} damage. " + text;
    }

    static string FreeCastName(string spell) => "Free " + spell;

    /// <summary>The counter that pays for casting a species spell without a slot.</summary>
    public static string FreeCastId(string spell) => Slug(spell == "Speak with Animals" ? spell : FreeCastName(spell));

    /// <summary>Every limited-use feature this character has right now, with uses left.</summary>
    public static List<ResourceStatus> For(Character c)
    {
        var list = new List<ResourceStatus>();
        foreach (var d in ClassDefs(c).Concat(SubclassDefs(c)).Concat(DataDefs(c)))
        {
            if (d.Max <= 0) continue;
            string id = Slug(d.Name);
            if (list.Any(r => r.Id == id)) continue;
            int used = Math.Clamp(c.ResourceUsed.GetValueOrDefault(id), 0, d.Max);
            list.Add(new ResourceStatus(id, d.Name, d.Max, used, d.Refresh, d.Note));
        }
        return list;
    }

    public static void Spend(Character c, string id, int n = 1)
    {
        var r = For(c).FirstOrDefault(x => x.Id == id);
        if (r == null) return;
        c.ResourceUsed[id] = Math.Min(r.Max, r.Used + Math.Max(0, n));
    }

    public static void Restore(Character c, string id, int n = 1)
    {
        var r = For(c).FirstOrDefault(x => x.Id == id);
        if (r == null) return;
        int left = r.Used - Math.Max(0, n);
        if (left <= 0) c.ResourceUsed.Remove(id); else c.ResourceUsed[id] = left;
    }
}
