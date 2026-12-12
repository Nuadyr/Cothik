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
        return Math.Max(hp, 1);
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
        return AbilityBonus(c, a) + (prof ? ProficiencyBonus(c.Level) : 0);
    }

    public static bool HasSkill(Character c, string skill) =>
        c.SkillProficiencies.Any(s => string.Equals(s, skill, StringComparison.OrdinalIgnoreCase));

    public static int SkillBonus(Character c, string skill)
    {
        var a = SkillAbility(skill);
        int baseMod = a == null ? 0 : AbilityBonus(c, a.Value);
        return baseMod + (HasSkill(c, skill) ? ProficiencyBonus(c.Level) : 0);
    }

    /// <summary>Initiative is a Dexterity check (p.23).</summary>
    public static int InitiativeBonus(Character c) => AbilityBonus(c, Ability.Dex);

    /// <summary>10 + the Perception bonus (App. C, p.372).</summary>
    public static int PassivePerception(Character c) => 10 + SkillBonus(c, "Perception");

    public static Ability? SpellcastingAbility(Character c) =>
        Abilities.FromName(GameData.FindClass(c.ClassName)?.SpellcastingAbility);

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

    public static string Signed(int n) => n >= 0 ? "+" + n : n.ToString();
}
