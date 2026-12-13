namespace Cothik.Core;

public sealed class RollPrompt
{
    public string Title { get; init; } = "";
    /// <summary>Physical dice only, e.g. "Roll one d20". The app never rolls.</summary>
    public string Roll { get; init; } = "";
    /// <summary>Plain-language math the player does after rolling.</summary>
    public string Then { get; init; } = "";
    public string Breakdown { get; init; } = "";
    public List<string> Tips { get; init; } = new();
    public string Reference { get; init; } = "";
    /// <summary>True when the extra detail is safety-critical and must not be tucked away behind a toggle (death saves).</summary>
    public bool ExpandDetails { get; init; }
}

/// <summary>Turns a character + a situation into "grab these physical dice, add this number".</summary>
public static class Advisor
{
    const string AdvTip = "Advantage: roll two d20s and use the higher. Disadvantage: roll two and use the lower (p.13).";

    static string S(int n) => Rules.Signed(n);

    public static RollPrompt SkillCheck(Character c, string skill) => Armoured(c, Rules.Skills.FirstOrDefault(x => x.Name == skill).Ability, PlainSkillCheck(c, skill));

    static RollPrompt PlainSkillCheck(Character c, string skill)
    {
        var a = Rules.SkillAbility(skill) ?? Ability.Str;
        bool prof = Rules.HasSkill(c, skill);
        int total = Rules.SkillBonus(c, skill);
        string how = prof ? " + proficiency " + S(Rules.ProficiencyBonus(c.Level)) : " (not proficient)";
        return new RollPrompt
        {
            Title = $"{skill} ({a.Name()}) check",
            Roll = $"Roll d20 {S(total)}",
            Then = "Tell the DM the total.",
            Breakdown = $"{a.Short()} {S(Rules.AbilityBonus(c, a))}{how}",
            Tips = { AdvTip },
            Reference = "Ability Checks, p.10-14",
        };
    }

    public static RollPrompt AbilityCheck(Character c, Ability a) => Armoured(c, a, PlainAbilityCheck(c, a));

    static RollPrompt PlainAbilityCheck(Character c, Ability a) => new()
    {
        Title = $"{a.Name()} check",
        Roll = $"Roll d20 {S(Rules.AbilityBonus(c, a))}",
        Then = "Tell the DM the total.",
        Breakdown = $"{a.Short()} modifier only",
        Tips = { AdvTip },
        Reference = "Ability Checks, p.10",
    };

    public static RollPrompt SavingThrow(Character c, Ability a) => Armoured(c, a, PlainSavingThrow(c, a));

    static RollPrompt PlainSavingThrow(Character c, Ability a)
    {
        int b = Rules.SaveBonus(c, a);
        int m = Rules.AbilityBonus(c, a);
        string how = b != m ? " + proficiency " + S(Rules.ProficiencyBonus(c.Level)) : "";
        return new RollPrompt
        {
            Title = $"{a.Name()} saving throw",
            Roll = $"Roll d20 {S(b)}",
            Then = "The DM compares the total to the DC.",
            Breakdown = $"{a.Short()} {S(m)}{how}",
            Tips = { AdvTip },
            Reference = "Saving Throws, p.11",
        };
    }

    public static RollPrompt Initiative(Character c) => Armoured(c, Ability.Dex, PlainInitiative(c));

    static RollPrompt PlainInitiative(Character c) => new()
    {
        Title = "Initiative",
        Roll = $"Roll d20 {S(Rules.InitiativeBonus(c))}",
        Then = "Dexterity check. Tell the DM the total.",
        Breakdown = $"DEX {S(Rules.InitiativeBonus(c))}",
        Reference = "Initiative, p.23",
    };

    public static RollPrompt DeathSave() => new()
    {
        Title = "Death Saving Throw",
        Roll = "Roll d20 (no bonus)",
        Then = "10 or higher = 1 success; 9 or lower = 1 failure. Three of either decides it.",
        Breakdown = "No bonuses apply by default",
        Tips =
        {
            "Natural 1 = two failures. Natural 20 = you regain 1 Hit Point (p.28-29).",
            "Taking damage at 0 HP is a failure; a Critical Hit counts as two.",
        },
        Reference = "Death Saving Throws, p.28",
        ExpandDetails = true,
    };

    /// <summary>No input needed to get the roll: the DC depends on damage, so the player works that out after rolling.</summary>
    public static RollPrompt Concentration(Character c)
    {
        int b = Rules.SaveBonus(c, Ability.Con);
        return new RollPrompt
        {
            Title = "Concentration check",
            Roll = $"Roll d20 {S(b)}",
            Then = $"Constitution save. You keep concentrating if the total is 10 or more, or half the damage you took if that is higher (max 30).",
            Breakdown = $"CON save {S(b)}. DC = higher of 10 or half the damage taken, max 30",
            Tips = { AdvTip },
            Reference = "Concentration, p.363",
        };
    }

    public static RollPrompt WeaponAttack(Character c, Weapon w) => Armoured(c, w.UsesDex ? Ability.Dex : Ability.Str, PlainWeaponAttack(c, w));

    static RollPrompt PlainWeaponAttack(Character c, Weapon w)
    {
        var a = w.UsesDex ? Ability.Dex : Ability.Str;
        int m = Rules.AbilityBonus(c, a);
        int pb = w.Proficient ? Rules.ProficiencyBonus(c.Level) : 0;
        string dice = string.IsNullOrWhiteSpace(w.DamageDice) ? "weapon dice" : w.DamageDice.Trim();
        string how = pb > 0 ? " + proficiency " + S(pb) : " (not proficient)";
        return new RollPrompt
        {
            Title = $"Attack with {w.Name}",
            Roll = $"Roll d20 {S(m + pb)} to hit\nHit: roll {dice} {S(m)}",
            Then = "Roll the damage only if the attack hits. " +
                (CharacterBuild.CritFrom(c) < 20 ? $"Natural {CharacterBuild.CritFrom(c)} to 20" : "Natural 20") + ": roll the damage dice twice.",
            Breakdown = $"{a.Short()} {S(m)}{how}",
            Tips = { AdvTip, "A natural 20 is a Critical Hit: roll the damage dice twice (p.27)." },
            Reference = "Attack Rolls, p.12; Damage Rolls, p.27",
        };
    }

    public static RollPrompt ShortRestHitDie(Character c)
    {
        int die = GameData.FindClass(c.ClassName)?.HitDie ?? 8;
        return new RollPrompt
        {
            Title = "Spend a Hit Point Die",
            Roll = $"Roll d{die} {S(Rules.AbilityBonus(c, Ability.Con))}",
            Then = "Constitution modifier added. Gain that many Hit Points.",
            Breakdown = $"{c.ClassName} uses a d{die}",
            Tips = { "You can spend up to as many Hit Point Dice as your level has, and only on a Short Rest." },
            Reference = "Short Rest, App. C",
        };
    }

    public static RollPrompt PassivePerception(Character c) => new()
    {
        Title = "Passive Perception",
        Roll = "No roll needed",
        Then = $"Your score is {Rules.PassivePerception(c)}.",
        Breakdown = $"10 + Perception {S(Rules.SkillBonus(c, "Perception"))}",
        Reference = "Passive Perception, p.372",
    };

    public static RollPrompt SpellPrompt(Character c, SpellInfo s)
    {
        var tips = new List<string>();
        string roll = "";
        string then = "";
        if (s.SpellAttack != null)
        {
            var b = Rules.SpellAttackBonus(c);
            roll = b != null ? $"Roll d20 {S(b.Value)} to hit" : "Roll d20 for the spell attack";
            then = b != null ? $"{s.SpellAttack} spell attack."
                             : "Your class has no spellcasting ability set.";
        }
        else if (s.Save != null)
        {
            roll = "You roll no d20: your targets roll";
            var dc = Rules.SpellSaveDc(c);
            then = dc != null ? $"Targets make a {s.Save} saving throw against DC {dc.Value}."
                              : $"Targets make a {s.Save} saving throw.";
        }
        if (s.Damage != null)
            tips.Add($"Damage dice spotted in the text: {s.Damage}. Roll them yourself; check the page for what happens on a successful save.");
        if (s.Concentration) tips.Add("Concentration: casting another Concentration spell ends this one.");
        if (s.Ritual) tips.Add("Can be cast as a Ritual (takes 10 extra minutes, no slot).");
        if (roll.Length == 0)
        {
            roll = "No dice for the spell itself";
            then = "Read the spell on the page for its effect.";
        }
        tips.Add("Roll hints are generated automatically from the book text - confirm on the printed page.");
        string lvl = s.Level == 0 ? "cantrip" : $"level {s.Level}";
        return new RollPrompt
        {
            Title = $"{s.Name} ({lvl})",
            Roll = roll,
            Then = then,
            Breakdown = $"{s.CastingTime} | {s.Range} | {s.Components} | {s.Duration}",
            Tips = tips,
            Reference = $"Spell description, p.{s.Page}",
        };
    }

    /// <summary>Armour you aren't trained in gives disadvantage on Strength and Dexterity rolls.</summary>
    static RollPrompt Armoured(Character c, Ability a, RollPrompt p)
    {
        if (a is not (Ability.Str or Ability.Dex) || !Effects.Untrained(c)) return p;
        return new RollPrompt
        {
            Title = p.Title,
            Roll = p.Roll + ". DISADVANTAGE (untrained armour): roll two d20, keep the lower.",
            Then = p.Then, Breakdown = p.Breakdown, Reference = p.Reference,
            Tips = new List<string>(p.Tips) { "Take off the armour, or gain its training, to roll normally." },
        };
    }
}
