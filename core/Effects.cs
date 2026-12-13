namespace Cothik.Core;

/// <summary>What feats, species magic and armour actually change.</summary>
public static class Effects
{
    static readonly Dictionary<string, string> BackgroundFeats = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Acolyte"] = "Magic Initiate (Cleric)", ["Artisan"] = "Crafter", ["Charlatan"] = "Skilled", ["Criminal"] = "Alert",
        ["Entertainer"] = "Musician", ["Farmer"] = "Tough", ["Guard"] = "Alert", ["Guide"] = "Magic Initiate (Druid)",
        ["Hermit"] = "Healer", ["Merchant"] = "Lucky", ["Noble"] = "Skilled", ["Sage"] = "Magic Initiate (Wizard)",
        ["Sailor"] = "Tavern Brawler", ["Scribe"] = "Skilled", ["Soldier"] = "Savage Attacker", ["Wayfarer"] = "Lucky",
    };

    public static readonly Dictionary<string, string> FeatNotes = new()
    {
        ["Alert"] = "Proficiency Bonus added to initiative. You may swap initiative with a willing ally.",
        ["Crafter"] = "20% off non-magical items. Craft simple gear on a long rest.",
        ["Healer"] = "Use a Healer's Kit to let someone spend a Hit Die. Reroll 1s on healing dice.",
        ["Lucky"] = "Spend a Luck Point for advantage, or to give an attacker disadvantage.",
        ["Magic Initiate"] = "Two cantrips and one level 1 spell, added to your spells.",
        ["Musician"] = "After a rest, give allies Heroic Inspiration.",
        ["Savage Attacker"] = "Once per turn, roll weapon damage twice and use either.",
        ["Skilled"] = "Three extra skill or tool proficiencies.",
        ["Tavern Brawler"] = "Unarmed Strike does 1d4 + STR. Reroll 1s. You can push 5 ft.",
        ["Tough"] = "+2 Hit Points per level.",
    };

    public static List<string> Feats(Character c) => c.Feats
        .Append(BackgroundFeats.GetValueOrDefault(c.Background.Trim(), ""))
        .Append(c.Species == "Human" ? c.Sheet.GetValueOrDefault("sp_feat", "") : "")
        .Where(f => f.Length > 0).Distinct().ToList();

    public static bool Has(Character c, string feat) => Feats(c).Any(f => f.StartsWith(feat, StringComparison.OrdinalIgnoreCase));

    static (string, int)[] Ladder(string cantrip, string third, string fifth) => new[] { (cantrip, 1), (third, 3), (fifth, 5) };

    public static List<string> SpeciesSpells(Character c)
    {
        var list = new List<(string Name, int Level)>();
        if (c.Species == "Aasimar") list.Add(("Light", 1));
        if (c.Species == "Tiefling") list.Add(("Thaumaturgy", 1));
        var choice = SpeciesData.Choice(c);
        list.AddRange((c.Species, choice) switch
        {
            ("Elf", "Drow") => Ladder("Dancing Lights", "Faerie Fire", "Darkness"),
            ("Elf", "High Elf") => Ladder("Prestidigitation", "Detect Magic", "Misty Step"),
            ("Elf", "Wood Elf") => Ladder("Druidcraft", "Longstrider", "Pass without Trace"),
            ("Gnome", "Forest Gnome") => new[] { ("Minor Illusion", 1), ("Speak with Animals", 1) },
            ("Gnome", "Rock Gnome") => new[] { ("Mending", 1), ("Prestidigitation", 1) },
            ("Tiefling", "Abyssal") => Ladder("Poison Spray", "Ray of Sickness", "Hold Person"),
            ("Tiefling", "Chthonic") => Ladder("Chill Touch", "False Life", "Ray of Enfeeblement"),
            ("Tiefling", "Infernal") => Ladder("Fire Bolt", "Hellish Rebuke", "Darkness"),
            _ => Array.Empty<(string, int)>(),
        });
        return list.Where(x => c.Level >= x.Level).Select(x => x.Name).ToList();
    }

    public static List<string> Granted(Character c) => SpeciesSpells(c)
        .Concat(Has(c, "Magic Initiate") ? new[] { "mi_c1", "mi_c2", "mi_s" }.Select(k => c.Sheet.GetValueOrDefault(k, "")) : Array.Empty<string>())
        .Where(n => n.Length > 0).Distinct().ToList();

    // Base AC, most Dexterity that counts, Strength needed, training category.
    public static readonly Dictionary<string, (int Base, int Dex, int Str, string Kind)> Armour = new()
    {
        ["Padded"] = (11, 99, 0, "Light"), ["Leather"] = (11, 99, 0, "Light"), ["Studded Leather"] = (12, 99, 0, "Light"),
        ["Hide"] = (12, 2, 0, "Medium"), ["Chain Shirt"] = (13, 2, 0, "Medium"), ["Scale Mail"] = (14, 2, 0, "Medium"),
        ["Breastplate"] = (14, 2, 0, "Medium"), ["Half Plate"] = (15, 2, 0, "Medium"), ["Ring Mail"] = (14, 0, 0, "Heavy"),
        ["Chain Mail"] = (16, 0, 13, "Heavy"), ["Splint"] = (17, 0, 15, "Heavy"), ["Plate"] = (18, 0, 15, "Heavy"),
    };

    static bool TrainedIn(Character c, string kind) =>
        (GameData.FindClass(c.ClassName)?.ArmorTraining?.ToString() is string t && t.Contains(kind, StringComparison.OrdinalIgnoreCase))
        || c.Sheet.GetValueOrDefault(kind == "Shield" ? "train_Shields" : $"train_{kind} armour", "") == "1";

    static string Worn(Character c) => c.Sheet.GetValueOrDefault("armor", "");

    public static bool Untrained(Character c) => Armour.TryGetValue(Worn(c), out var a) && !TrainedIn(c, a.Kind);

    public static int SpeedPenalty(Character c) => Armour.TryGetValue(Worn(c), out var a) && c.Get(Ability.Str) < a.Str ? 10 : 0;

    public static int ArmourClass(Character c, BattleState s)
    {
        int Mod(Ability a) => Rules.AbilityMod(c.Get(a));
        bool shield = c.Sheet.GetValueOrDefault("shield", "") == "1";
        int ac;
        if (Armour.TryGetValue(Worn(c), out var worn)) ac = worn.Base + Math.Min(Mod(Ability.Dex), worn.Dex);
        else
        {
            ac = 10 + Mod(Ability.Dex);
            if (c.ClassName == "Barbarian") ac += Mod(Ability.Con);
            if (c.ClassName == "Monk" && !shield) ac += Mod(Ability.Wis);
            if (c.ClassName == "Sorcerer" && CharacterBuild.Subclass(c) == "Draconic Sorcery") ac = Math.Max(ac, 10 + Mod(Ability.Dex) + Mod(Ability.Cha));
            if (s.Has("Mage Armor")) ac = Math.Max(ac, 13 + Mod(Ability.Dex));
        }
        if (shield && TrainedIn(c, "Shield")) ac += 2;
        if (s.Has("Shield of Faith")) ac += 2;
        if (s.Has("Haste")) ac += 2;
        if (s.Has("Slow")) ac -= 2;
        return ac;
    }
}
