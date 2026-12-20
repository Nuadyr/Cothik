namespace Cothik.Core;

/// <summary>Class tables by level (spell slots, Rage uses, Martial Arts die and so on), from data/progression.json.</summary>
public static class Progression
{
    /// <summary>The row for a class (or a third-caster subclass name) at a level, or null if the table has none.</summary>
    public static LevelRow? Row(string key, int level) =>
        GameData.Progression.TryGetValue(key, out var rows) && rows.Count > 0 ? rows[Math.Clamp(level, 1, rows.Count) - 1] : null;

    public static int Extra(string cls, int level, string key) =>
        Row(cls, level)?.Extra.GetValueOrDefault(key) ?? 0;
}

/// <summary>What a character's class, species, feats and subclass add up to. Numbers only; the book has the full wording.</summary>
public static class Features
{
    public static ClassInfo? Class(Character c) => GameData.FindClass(c.ClassName);

    /// <summary>Class features gained up to the character's level.</summary>
    public static List<ClassFeature> ClassFeatures(Character c) =>
        Class(c)?.Features?.Where(f => f.Level <= c.Level).ToList() ?? new List<ClassFeature>();

    /// <summary>Features of the chosen subclass, for the levels reached. Empty when the subclass is not in the data.</summary>
    public static List<ClassFeature> SubclassFeatures(Character c)
    {
        var sub = CharacterBuild.Subclass(c);
        var dict = Class(c)?.SubclassFeatures;
        if (sub.Length == 0 || dict == null) return new List<ClassFeature>();
        var hit = dict.FirstOrDefault(kv => string.Equals(kv.Key, sub, StringComparison.OrdinalIgnoreCase));
        return hit.Value?.Where(f => f.Level <= c.Level).ToList() ?? new List<ClassFeature>();
    }

    public static bool HasClassFeature(Character c, string name) =>
        ClassFeatures(c).Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static bool HasSubclassFeature(Character c, string name) =>
        SubclassFeatures(c).Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // ---- Feats

    /// <summary>The background's Origin feat plus every feat the player took, and the Fighting Style.</summary>
    public static List<string> AllFeatNames(Character c)
    {
        var list = new List<string>();
        var bg = GameData.FindBackground(c.Background)?.Feat;
        if (!string.IsNullOrWhiteSpace(bg)) list.Add(bg);
        if (!string.IsNullOrWhiteSpace(c.SpeciesFeat)) list.Add(c.SpeciesFeat);
        list.AddRange(c.Feats.Where(f => !string.IsNullOrWhiteSpace(f)));
        list.AddRange(FightingStyles(c));
        return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The Fighting Style feats the character has (one, or two for a Champion).</summary>
    public static List<string> FightingStyles(Character c) =>
        (c.FightingStyle ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>How many Fighting Style feats the class has earned: Fighter 1, Paladin and Ranger from 2, Champion a second at 7.</summary>
    public static int FightingStylesAllowed(Character c)
    {
        int n = HasClassFeature(c, "Fighting Style") ? 1 : 0;
        if (HasSubclassFeature(c, "Additional Fighting Style")) n++;
        return n;
    }

    public static bool HasFeat(Character c, string name) =>
        AllFeatNames(c).Any(f => f.Equals(name, StringComparison.OrdinalIgnoreCase) ||
                                  f.StartsWith(name + " (", StringComparison.OrdinalIgnoreCase));

    static IEnumerable<FeatEffects> FeatEffectList(Character c) =>
        AllFeatNames(c).Select(GameData.FindFeat).Where(f => f != null).Select(f => f!.Effects);

    public static int FeatSum(Character c, Func<FeatEffects, int> pick) => FeatEffectList(c).Sum(pick);

    public static bool FeatAny(Character c, Func<FeatEffects, bool> pick) => FeatEffectList(c).Any(pick);

    // ---- Hit points

    /// <summary>Extra Hit Points per level from the species (Dwarven Toughness) and feats (Tough).</summary>
    public static int HpPerLevelBonus(Character c) =>
        (GameData.FindSpecies(c.Species)?.Effects.HpPerLevel ?? 0) + FeatSum(c, e => e.HpPerLevel);

    // ---- Class numbers

    public static int Attribute(Character c, string key) => Progression.Extra(c.ClassName, c.Level, key);

    /// <summary>Attacks per Attack action: Extra Attack and its upgrades.</summary>
    public static int AttacksPerAction(Character c)
    {
        if (HasClassFeature(c, "Three Extra Attacks")) return 4;
        if (HasClassFeature(c, "Two Extra Attacks")) return 3;
        // College of Valor gains Extra Attack from its subclass.
        return HasClassFeature(c, "Extra Attack") || HasSubclassFeature(c, "Extra Attack") ? 2 : 1;
    }

    public static int SneakAttackDice(Character c) => c.ClassName == "Rogue" ? Attribute(c, "sneak_attack_dice") : 0;

    public static int RageDamage(Character c) => c.ClassName == "Barbarian" ? Attribute(c, "rage_damage_bonus") : 0;

    /// <summary>The Monk's Martial Arts die size (6, 8, 10 or 12), or 0 for other classes.</summary>
    public static int MartialArtsDie(Character c) => c.ClassName == "Monk" ? Attribute(c, "martial_arts_die") : 0;

    public static bool JackOfAllTrades(Character c) => c.ClassName == "Bard" && c.Level >= 2;

    /// <summary>How many weapon kinds the class can have Weapon Mastery with.</summary>
    public static int WeaponMasteryCount(Character c) => Attribute(c, "weapon_mastery");

    // ---- Species

    public static SpeciesInfo? Species(Character c) => GameData.FindSpecies(c.Species);

    /// <summary>Damage resistances from the species and its lineage or ancestry choice.</summary>
    public static List<string> Resistances(Character c)
    {
        var sp = Species(c);
        var list = new List<string>();
        if (sp == null) return list;
        if (sp.Effects.Resistances != null) list.AddRange(sp.Effects.Resistances);
        var map = sp.Choice?.Resistance;
        if (map != null && map.TryGetValue(c.SpeciesChoice ?? "", out var r)) list.Add(r);
        return list.Distinct().ToList();
    }

    /// <summary>One plain line for each species trait we know the effect of. Written by us, not copied.</summary>
    static readonly Dictionary<string, string> TraitText = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Darkvision"] = "You see in dim light and darkness out to your Darkvision range.",
        ["Brave"] = "Advantage on saves against being Frightened.",
        ["Halfling Nimbleness"] = "You can move through the space of a larger creature.",
        ["Luck"] = "Reroll a 1 on the d20 of a D20 Test.",
        ["Naturally Stealthy"] = "You can hide behind a creature one size larger than you.",
        ["Dwarven Resilience"] = "Resistance to Poison damage and advantage on saves against being Poisoned.",
        ["Dwarven Toughness"] = "+1 Hit Point per level (already counted in your HP).",
        ["Stonecunning"] = "Bonus Action: Tremorsense for a short time while on stone.",
        ["Fey Ancestry"] = "Advantage on saves against being Charmed.",
        ["Keen Senses"] = "Proficiency in Insight, Perception or Survival.",
        ["Trance"] = "You do not sleep. A Long Rest takes 4 hours.",
        ["Elven Lineage"] = "Your lineage gives you spells and a bonus. It also sets Speed for Wood Elves.",
        ["Gnomish Cunning"] = "Advantage on Intelligence, Wisdom and Charisma saves.",
        ["Gnomish Lineage"] = "Your lineage gives you cantrips or a spell.",
        ["Giant Ancestry"] = "A boon from your giant ancestry, used a few times per Long Rest.",
        ["Large Form"] = "From level 5, grow to Large for a short time.",
        ["Powerful Build"] = "Advantage to escape a grapple, and you count as larger for carrying.",
        ["Resourceful"] = "You gain Heroic Inspiration after every Long Rest.",
        ["Skillful"] = "One extra skill proficiency of your choice.",
        ["Versatile"] = "An extra Origin feat of your choice.",
        ["Adrenaline Rush"] = "Dash as a Bonus Action and gain temporary HP. Uses equal to your proficiency bonus.",
        ["Relentless Endurance"] = "Once per Long Rest, drop to 1 HP instead of 0.",
        ["Draconic Ancestry"] = "Your dragon type sets your Breath Weapon and resistance.",
        ["Breath Weapon"] = "Replace an attack with a breath of energy. Uses equal to your proficiency bonus.",
        ["Damage Resistance"] = "Resistance to the damage type of your ancestry.",
        ["Draconic Flight"] = "From level 5, sprout wings and fly for a short time.",
        ["Fiendish Legacy"] = "Your legacy gives you resistance and spells.",
        ["Otherworldly Presence"] = "You know the Thaumaturgy cantrip.",
        ["Celestial Resistance"] = "Resistance to Necrotic and Radiant damage.",
        ["Healing Hands"] = "Touch to heal a creature. Once per Long Rest.",
        ["Light Bearer"] = "You know the Light cantrip.",
        ["Celestial Revelation"] = "From level 3, transform for a short time. Once per Long Rest.",
    };

    public static string TraitSummary(string trait) => TraitText.TryGetValue(trait, out var t) ? t : "";

    // ---- The whole picture, for the Features page

    public sealed record FeatureLine(string Name, string Summary, int Level);

    public sealed record FeatureSection(string Title, List<FeatureLine> Lines);

    public static List<FeatureSection> Sections(Character c)
    {
        var list = new List<FeatureSection>();
        var cls = ClassFeatures(c).Select(f => new FeatureLine(f.Name, f.Summary, f.Level)).ToList();
        if (cls.Count > 0) list.Add(new FeatureSection($"{c.ClassName} features", cls));

        var sub = CharacterBuild.Subclass(c);
        if (sub.Length > 0)
        {
            var sf = SubclassFeatures(c).Select(f => new FeatureLine(f.Name, f.Summary, f.Level)).ToList();
            if (sf.Count == 0) sf.Add(new FeatureLine("See your Player's Handbook", $"The {sub} features are not in Cothik's data yet.", 0));
            else if (Class(c)?.UnverifiedSubclasses?.Contains(sub, StringComparer.OrdinalIgnoreCase) == true)
                sf.Add(new FeatureLine("Check these in your book", "These features were written from memory of the rules and have not been read against the book. Check the wording and numbers.", 0));
            list.Add(new FeatureSection(sub, sf));
        }

        var sp = Species(c);
        if (sp != null)
        {
            var lines = sp.Traits.Select(t => new FeatureLine(t, TraitSummary(t), 0)).ToList();
            if (!string.IsNullOrWhiteSpace(c.SpeciesChoice) && sp.Choice != null)
                lines.Insert(0, new FeatureLine($"{sp.Choice.Label}: {c.SpeciesChoice}", "", 0));
            list.Add(new FeatureSection(sp.Name, lines));
        }

        var feats = AllFeatNames(c).Select(n =>
        {
            var info = GameData.FindFeat(n);
            return new FeatureLine(n, info?.Effects.Tip ?? FeatEffectText(info), 0);
        }).ToList();
        if (feats.Count > 0) list.Add(new FeatureSection("Feats", feats));
        return list;
    }

    static string FeatEffectText(FeatInfo? f)
    {
        if (f == null) return "";
        var e = f.Effects;
        var bits = new List<string>();
        if (e.InitiativePb) bits.Add("Add your proficiency bonus to Initiative.");
        if (e.HpPerLevel > 0) bits.Add($"+{e.HpPerLevel} Hit Points per level (already counted).");
        if (e.Speed > 0) bits.Add($"+{e.Speed} ft Speed (already counted).");
        if (e.RangedAttack > 0) bits.Add($"+{e.RangedAttack} to ranged attack rolls (already counted).");
        if (e.AcWithArmor > 0) bits.Add($"+{e.AcWithArmor} AC while wearing armour (already counted).");
        if (e.OneHandDamage > 0) bits.Add($"+{e.OneHandDamage} damage with one one-handed melee weapon and nothing in the other hand.");
        if (e.ThrownDamage > 0) bits.Add($"+{e.ThrownDamage} damage with thrown weapons.");
        return string.Join(" ", bits);
    }
}
