namespace Cothik.Core;

/// <summary>Numbers and formulas from the 2024 Player's Handbook (printed page refs in comments).</summary>
public static class Rules
{
    /// <summary>Ability Modifiers table, p.10: score 10-11 = +0; every 2 points up or down moves it by 1.</summary>
    public static int AbilityMod(int score) => (int)Math.Floor((score - 10) / 2.0);

    /// <summary>+2 at levels 1-4, +3 at 5-8, +4 at 9-12, +5 at 13-16, +6 at 17-20 (p.13, p.41).</summary>
    public static int ProficiencyBonus(int level) => 2 + (Math.Clamp(level, 1, 20) - 1) / 4;

    /// <summary>Character Advancement table, p.41: XP needed to reach each level 1..20.</summary>
    public static readonly int[] XpForLevel =
    {
        0, 300, 900, 2700, 6500, 14000, 23000, 34000, 48000, 64000,
        85000, 100000, 120000, 140000, 165000, 195000, 225000, 265000, 305000, 355000,
    };

    public static int LevelForXp(int xp)
    {
        int lvl = 1;
        for (int i = 0; i < XpForLevel.Length; i++) if (xp >= XpForLevel[i]) lvl = i + 1;
        return lvl;
    }

    /// <summary>Skill list with governing abilities, p.14.</summary>
    public static readonly (string Name, Ability Ability)[] Skills =
    {
        ("Acrobatics", Ability.Dex), ("Animal Handling", Ability.Wis), ("Arcana", Ability.Int),
        ("Athletics", Ability.Str), ("Deception", Ability.Cha), ("History", Ability.Int),
        ("Insight", Ability.Wis), ("Intimidation", Ability.Cha), ("Investigation", Ability.Int),
        ("Medicine", Ability.Wis), ("Nature", Ability.Int), ("Perception", Ability.Wis),
        ("Performance", Ability.Cha), ("Persuasion", Ability.Cha), ("Religion", Ability.Int),
        ("Sleight of Hand", Ability.Dex), ("Stealth", Ability.Dex), ("Survival", Ability.Wis),
    };

    public static Ability? SkillAbility(string skill)
    {
        foreach (var (name, ability) in Skills)
            if (string.Equals(name, skill, StringComparison.OrdinalIgnoreCase)) return ability;
        return null;
    }

    /// <summary>Fixed Hit Points by Class table, p.42: half the Hit Point Die rounded up, i.e. die/2 + 1.</summary>
    public static int FixedHpPerLevel(int hitDie) => hitDie / 2 + 1;

    /// <summary>Level 1: the die's maximum + Con modifier (p.40). Later levels: the physical roll the player entered,
    /// or the fixed value, plus Con modifier (p.42).</summary>
    public static int MaxHp(Character c)
    {
        int die = GameData.FindClass(c.ClassName)?.HitDie ?? 8;
        int con = AbilityMod(c.Get(Ability.Con));
        int hp = die + con;
        for (int lvl = 2; lvl <= c.Level; lvl++)
        {
            int idx = lvl - 2;
            int gain = idx < c.HpRolls.Count ? c.HpRolls[idx] : FixedHpPerLevel(die);
            hp += gain + con;
        }
        return Math.Max(hp, 1) + CharacterBuild.BonusHp(c);
    }

    /// <summary>Current HP kept within 0..max. A character that has never been set starts at full.</summary>
    public static int CurrentHp(Character c)
    {
        int max = MaxHp(c);
        return Math.Clamp(c.CurrentHp ?? max, 0, max);
    }

    public static int AbilityBonus(Character c, Ability a) => AbilityMod(c.Get(a));

    public static int SaveBonus(Character c, Ability a)
    {
        var k = GameData.FindClass(c.ClassName);
        bool prof = k != null && k.SavingThrows.Any(s => Abilities.FromName(s) == a);
        return AbilityBonus(c, a) + (prof ? ProficiencyBonus(c.Level) : 0) + Effects.MagicProtection(c);
    }

    public static bool HasSkill(Character c, string skill) =>
        c.SkillProficiencies.Any(s => string.Equals(s, skill, StringComparison.OrdinalIgnoreCase));

    public static int SkillBonus(Character c, string skill)
    {
        var a = SkillAbility(skill);
        int baseMod = a == null ? 0 : AbilityBonus(c, a.Value);
        return baseMod + (HasSkill(c, skill) ? ProficiencyBonus(c.Level) : 0);
    }

    /// <summary>To-hit bonus for a weapon: Strength or Dexterity modifier, plus proficiency if trained.</summary>
    public static int WeaponAttackBonus(Character c, Weapon w) =>
        AbilityBonus(c, w.UsesDex ? Ability.Dex : Ability.Str) + (w.Proficient ? ProficiencyBonus(c.Level) : 0);

    /// <summary>Initiative is a Dexterity check (p.23).</summary>
    public static int InitiativeBonus(Character c) => AbilityBonus(c, Ability.Dex) + (Effects.Has(c, "Alert") ? ProficiencyBonus(c.Level) : 0);

    /// <summary>10 + the Perception bonus (App. C, p.372).</summary>
    public static int PassivePerception(Character c) => 10 + SkillBonus(c, "Perception");

    public static Ability? SpellcastingAbility(Character c) =>
        CharacterBuild.IsThirdCaster(c) ? Ability.Int
        : Abilities.FromName(GameData.FindClass(c.ClassName)?.SpellcastingAbility);

    /// <summary>Highest spell level a class can use at a character level (class only, no subclasses).</summary>
    public static int MaxSpellLevel(string className, int level)
    {
        const int top = 9, halfCasterStep = 4;
        bool half = className.Equals("Paladin", StringComparison.OrdinalIgnoreCase) ||
                    className.Equals("Ranger", StringComparison.OrdinalIgnoreCase);
        return half ? (level - 1) / halfCasterStep + 1 : Math.Min(top, (level + 1) / 2);
    }

    /// <summary>8 + spellcasting modifier + Proficiency Bonus (p.238).</summary>
    public static int? SpellSaveDc(Character c)
    {
        var a = SpellcastingAbility(c);
        return a == null ? null : 8 + AbilityBonus(c, a.Value) + ProficiencyBonus(c.Level);
    }

    /// <summary>Spellcasting modifier + Proficiency Bonus (p.238).</summary>
    public static int? SpellAttackBonus(Character c)
    {
        var a = SpellcastingAbility(c);
        return a == null ? null : AbilityBonus(c, a.Value) + ProficiencyBonus(c.Level);
    }

    /// <summary>Con save, DC 10 or half the damage (rounded down), whichever is higher, max 30 (App. C, p.363).</summary>
    public static int ConcentrationDc(int damage) => Math.Min(30, Math.Max(10, damage / 2));

    /// <summary>Species in the 2024 Player's Handbook (Chapter 4).</summary>
    public static readonly string[] Species =
    {
        "Aasimar", "Dragonborn", "Dwarf", "Elf", "Gnome", "Goliath", "Halfling", "Human", "Orc", "Tiefling",
    };

    /// <summary>Backgrounds in the 2024 Player's Handbook (Chapter 4).</summary>
    public static readonly string[] Backgrounds =
    {
        "Acolyte", "Artisan", "Charlatan", "Criminal", "Entertainer", "Farmer", "Guard", "Guide",
        "Hermit", "Merchant", "Noble", "Sage", "Sailor", "Scribe", "Soldier", "Wayfarer",
    };

    /// <summary>Damage dice choices for the weapon form. "1" is a flat 1 (Unarmed Strike, Blowgun).</summary>
    public static readonly string[] DamageDice = { "1", "1d4", "1d6", "1d8", "1d10", "1d12", "2d6" };

    public sealed record WeaponTemplate(string Name, string Dice, bool Martial, bool Finesse, bool Ranged)
    {
        /// <summary>Finesse and ranged weapons start on Dexterity; the player can still change it.</summary>
        public bool UsesDexByDefault => Finesse || Ranged;
    }

    /// <summary>Weapons table (2024 Player's Handbook, Equipment chapter): damage die only, no rules text.</summary>
    public static readonly WeaponTemplate[] WeaponList =
    {
        new("Unarmed Strike", "1", false, false, false),
        new("Club", "1d4", false, false, false),
        new("Dagger", "1d4", false, true, false),
        new("Greatclub", "1d8", false, false, false),
        new("Handaxe", "1d6", false, false, false),
        new("Javelin", "1d6", false, false, false),
        new("Light Hammer", "1d4", false, false, false),
        new("Mace", "1d6", false, false, false),
        new("Quarterstaff", "1d6", false, false, false),
        new("Sickle", "1d4", false, false, false),
        new("Spear", "1d6", false, false, false),
        new("Dart", "1d4", false, true, true),
        new("Light Crossbow", "1d8", false, false, true),
        new("Shortbow", "1d6", false, false, true),
        new("Sling", "1d4", false, false, true),
        new("Battleaxe", "1d8", true, false, false),
        new("Flail", "1d8", true, false, false),
        new("Glaive", "1d10", true, false, false),
        new("Greataxe", "1d12", true, false, false),
        new("Greatsword", "2d6", true, false, false),
        new("Halberd", "1d10", true, false, false),
        new("Lance", "1d10", true, false, false),
        new("Longsword", "1d8", true, false, false),
        new("Maul", "2d6", true, false, false),
        new("Morningstar", "1d8", true, false, false),
        new("Pike", "1d10", true, false, false),
        new("Rapier", "1d8", true, true, false),
        new("Scimitar", "1d6", true, true, false),
        new("Shortsword", "1d6", true, true, false),
        new("Trident", "1d8", true, false, false),
        new("Warhammer", "1d8", true, false, false),
        new("War Pick", "1d8", true, false, false),
        new("Whip", "1d4", true, true, false),
        new("Blowgun", "1", true, false, true),
        new("Hand Crossbow", "1d6", true, false, true),
        new("Heavy Crossbow", "1d10", true, false, true),
        new("Longbow", "1d8", true, false, true),
    };

    public static WeaponTemplate? FindWeapon(string? name) =>
        WeaponList.FirstOrDefault(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Suggested "I'm proficient" tick: the class lists Simple or Martial weapons. The player can change it.</summary>
    public static bool WeaponDefaultProficient(Character c, WeaponTemplate w)
    {
        var prof = GameData.FindClass(c.ClassName)?.WeaponProficiencies ?? "";
        return prof.Contains(w.Martial ? "Martial" : "Simple", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The class's starting equipment options, each like "A: Greataxe, 4 Handaxes, ...".</summary>
    public static IReadOnlyList<string> StarterKits(Character c) =>
        GameData.FindClass(c.ClassName)?.StartingEquipment ?? new List<string>();

    /// <summary>The option letter in use: the player's choice, or "A" until they choose.</summary>
    public static string EffectiveKit(Character c)
    {
        var kits = StarterKits(c);
        string pick = (c.StartingKit ?? "").Trim().ToUpperInvariant();
        return pick.Length > 0 && kits.Any(k => k.StartsWith(pick + ":", StringComparison.Ordinal)) ? pick : "A";
    }

    /// <summary>
    /// Weapons from the starting equipment option the player took, so attacks work with no setup.
    /// Falls back to Unarmed Strike (e.g. the gold-instead option). Weapons added by hand replace this (see <see cref="PlayWeapons"/>).
    /// </summary>
    public static List<Weapon> StarterWeapons(Character c)
    {
        var found = new List<Weapon>();
        string letter = EffectiveKit(c);
        var line = StarterKits(c).FirstOrDefault(k => k.StartsWith(letter + ":", StringComparison.Ordinal));
        foreach (var raw in (line ?? "").Split(',', '(', ')'))
        {
            var token = System.Text.RegularExpressions.Regex.Replace(raw.Trim(), @"^([A-Z]:\s*)?(\d+\s+)?", "");
            var t = WeaponList.FirstOrDefault(w =>
                !w.Name.Equals("Unarmed Strike", StringComparison.OrdinalIgnoreCase) &&
                (token.Equals(w.Name, StringComparison.OrdinalIgnoreCase) || token.Equals(w.Name + "s", StringComparison.OrdinalIgnoreCase)));
            if (t == null || found.Any(f => f.Name == t.Name)) continue;
            found.Add(new Weapon { Name = t.Name, DamageDice = t.Dice, UsesDex = t.UsesDexByDefault, Proficient = WeaponDefaultProficient(c, t) });
        }
        if (found.Count == 0)
        {
            var u = FindWeapon("Unarmed Strike")!;
            found.Add(new Weapon { Name = u.Name, DamageDice = u.Dice, UsesDex = false, Proficient = true });
        }
        return found;
    }

    /// <summary>What the Play tab offers: the player's own list if they made one, otherwise the weapons of their starting kit.</summary>
    public static List<Weapon> PlayWeapons(Character c) => c.Weapons.Count > 0 ? c.Weapons : StarterWeapons(c);

    public static string Signed(int n) => n >= 0 ? "+" + n : n.ToString();
}
