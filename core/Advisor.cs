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

    /// <summary>Extra lines every d20 roll shares: Exhaustion and Heroic Inspiration.</summary>
    static void CommonTips(Character c, List<string> tips)
    {
        if (c.Exhaustion > 0) tips.Add($"Exhaustion {c.Exhaustion}: your d20 rolls lose {2 * c.Exhaustion}. That is already in the number above.");
        if (c.HeroicInspiration) tips.Add("You have Heroic Inspiration: after rolling you can reroll the die and must use the new result. Then tap it off on the Play tab.");
    }

    public static RollPrompt SkillCheck(Character c, string skill)
    {
        var a = Rules.SkillAbility(skill) ?? Ability.Str;
        int pb = Rules.ProficiencyBonus(c.Level);
        bool prof = Rules.HasSkill(c, skill);
        int total = Rules.SkillBonus(c, skill);
        string how = Rules.HasExpertise(c, skill) ? $" + Expertise (double proficiency) {S(2 * pb)}"
            : prof ? " + proficiency " + S(pb)
            : Features.JackOfAllTrades(c) ? $" + half proficiency (Jack of All Trades) {S(pb / 2)}"
            : " (not proficient)";
        var tips = new List<string> { AdvTip };
        tips.AddRange(Conditions.CheckNotes(c));
        if (c.ClassName == "Rogue" && c.Level >= 7 && prof) tips.Add("Reliable Talent: treat a d20 roll of 9 or lower as a 10.");
        if (c.ClassName == "Fighter" && Features.HasSubclassFeature(c, "Remarkable Athlete") && skill == "Athletics") tips.Add("Remarkable Athlete: you have advantage on Athletics checks.");
        if (c.ClassName == "Barbarian" && a == Ability.Str) tips.Add("While raging you have advantage on Strength checks.");
        CommonTips(c, tips);
        return new RollPrompt
        {
            Title = $"{skill} ({a.Name()}) check",
            Roll = $"Roll d20 {S(total)}",
            Then = "Tell the DM the total.",
            Breakdown = $"{a.Short()} {S(Rules.AbilityBonus(c, a))}{how}",
            Tips = tips,
            Reference = "Ability Checks, p.10-14",
        };
    }

    public static RollPrompt AbilityCheck(Character c, Ability a)
    {
        int bonus = Rules.AbilityBonus(c, a) + Rules.ExhaustionPenalty(c);
        var tips = new List<string> { AdvTip };
        tips.AddRange(Conditions.CheckNotes(c));
        if (c.ClassName == "Barbarian" && a == Ability.Str) tips.Add("While raging you have advantage on Strength checks.");
        CommonTips(c, tips);
        return new RollPrompt
        {
            Title = $"{a.Name()} check",
            Roll = $"Roll d20 {S(bonus)}",
            Then = "Tell the DM the total.",
            Breakdown = $"{a.Short()} modifier only",
            Tips = tips,
            Reference = "Ability Checks, p.10",
        };
    }

    public static RollPrompt SavingThrow(Character c, Ability a)
    {
        int b = Rules.SaveBonus(c, a);
        int m = Rules.AbilityBonus(c, a);
        var parts = new List<string> { $"{a.Short()} {S(m)}" };
        if (Rules.SaveProficient(c, a)) parts.Add("proficiency " + S(Rules.ProficiencyBonus(c.Level)));
        if (Rules.AuraBonus(c) > 0) parts.Add("Aura of Protection " + S(Rules.AuraBonus(c)));
        var tips = new List<string> { AdvTip };
        tips.AddRange(Conditions.SaveNotes(c, a));
        if (c.ClassName == "Barbarian" && a == Ability.Str) tips.Add("While raging you have advantage on Strength saves.");
        if (a == Ability.Dex && ((c.ClassName == "Monk" || c.ClassName == "Rogue") && c.Level >= 7))
            tips.Add("Evasion: if a Dexterity save halves damage, you take none on a success and half on a failure.");
        if (c.Species == "Gnome" && (a == Ability.Int || a == Ability.Wis || a == Ability.Cha)) tips.Add("Gnomish Cunning: advantage on Intelligence, Wisdom and Charisma saves.");
        CommonTips(c, tips);
        return new RollPrompt
        {
            Title = $"{a.Name()} saving throw",
            Roll = $"Roll d20 {S(b)}",
            Then = "The DM compares the total to the DC.",
            Breakdown = string.Join(" + ", parts),
            Tips = tips,
            Reference = "Saving Throws, p.11",
        };
    }

    public static RollPrompt Initiative(Character c)
    {
        var tips = new List<string>();
        if (Features.FeatAny(c, e => e.InitiativePb)) tips.Add("Alert: your proficiency bonus is added to Initiative.");
        if (c.ClassName == "Barbarian" && c.Level >= 7) tips.Add("Feral Instinct: you have advantage on Initiative.");
        if (Features.HasSubclassFeature(c, "Assassinate")) tips.Add("Assassinate: you have advantage on Initiative.");
        if (Features.HasSubclassFeature(c, "Dread Ambusher")) tips.Add("Dread Ambusher: your Wisdom modifier is added to Initiative.");
        if (c.ClassName == "Fighter" && Features.HasSubclassFeature(c, "Remarkable Athlete")) tips.Add("Remarkable Athlete: you have advantage on Initiative.");
        if (Conditions.Has(c, "Invisible")) tips.Add("Invisible: you have advantage on Initiative.");
        if (tips.Count > 0) tips.Add(AdvTip);
        CommonTips(c, tips);
        return new RollPrompt
        {
            Title = "Initiative",
            Roll = $"Roll d20 {S(Rules.InitiativeBonus(c))}",
            Then = "Dexterity check. Tell the DM the total.",
            Breakdown = $"DEX {S(Rules.AbilityBonus(c, Ability.Dex))}" +
                        (Features.FeatAny(c, e => e.InitiativePb) ? " + proficiency (Alert)" : ""),
            Tips = tips,
            Reference = "Initiative, p.23",
        };
    }

    public static RollPrompt DeathSave() => DeathSave(null);

    public static RollPrompt DeathSave(Character? c)
    {
        var tips = new List<string>
        {
            "Natural 1 = two failures. Natural 20 = you regain 1 Hit Point (p.28-29).",
            "Taking damage at 0 HP is a failure; a Critical Hit counts as two.",
        };
        if (c != null && c.ClassName == "Fighter" && c.Level >= 18 && Features.HasSubclassFeature(c, "Survivor"))
            tips.Insert(0, "Survivor: you have advantage on death saves, and a 18 to 20 counts as a natural 20.");
        return new RollPrompt
        {
            Title = "Death Saving Throw",
            Roll = "Roll d20 (no bonus)",
            Then = "10 or higher = 1 success; 9 or lower = 1 failure. Three of either decides it.",
            Breakdown = "No bonuses apply by default",
            Tips = tips,
            Reference = "Death Saving Throws, p.28",
            ExpandDetails = true,
        };
    }

    /// <summary>No input needed to get the roll: the DC depends on damage, so the player works that out after rolling. Pass the damage to get the DC.</summary>
    public static RollPrompt Concentration(Character c, int? damage = null)
    {
        int b = Rules.SaveBonus(c, Ability.Con);
        string dc = damage == null ? "10 or half the damage you took if that is higher (max 30)"
            : $"{Rules.ConcentrationDc(damage.Value)} after {damage} damage";
        var tips = new List<string> { AdvTip };
        if (Features.HasFeat(c, "War Caster")) tips.Add("War Caster: you have advantage on Constitution saves to keep concentrating.");
        CommonTips(c, tips);
        return new RollPrompt
        {
            Title = "Concentration check",
            Roll = $"Roll d20 {S(b)}",
            Then = $"Constitution save. You keep concentrating if the total is {dc}.",
            Breakdown = $"CON save {S(b)}. DC = higher of 10 or half the damage taken, max 30",
            Tips = tips,
            Reference = "Concentration, p.363",
        };
    }

    public static RollPrompt WeaponAttack(Character c, Weapon w)
    {
        var a = Gear.AttackAbility(c, w);
        int m = Rules.AbilityBonus(c, a);
        int pb = w.Proficient ? Rules.ProficiencyBonus(c.Level) : 0;
        int toHit = Rules.WeaponAttackBonus(c, w);
        int dmg = Gear.DamageBonus(c, w);
        string dice = Gear.DamageDice(c, w);
        var data = Gear.FindWeaponData(w.Name);
        bool unarmed = string.Equals(w.Name, "Unarmed Strike", StringComparison.OrdinalIgnoreCase);

        var parts = new List<string> { $"{a.Short()} {S(m)}", pb > 0 ? "proficiency " + S(pb) : "not proficient" };
        if (w.MagicBonus != 0) parts.Add("magic " + S(w.MagicBonus));
        int archery = Rules.IsRanged(w) ? Features.FeatSum(c, e => e.RangedAttack) : 0;
        if (archery > 0) parts.Add("Archery " + S(archery));
        if (c.Exhaustion > 0) parts.Add("Exhaustion " + S(Rules.ExhaustionPenalty(c)));

        string hit = dice == "1" ? $"Hit: {Math.Max(1, 1 + dmg)} damage (no dice)"
            : $"Hit: roll {(dice.Length == 0 ? "weapon dice" : dice)} {S(dmg)}";
        int crit = CharacterBuild.CritFrom(c);

        var tips = new List<string> { AdvTip, "A natural 20 is a Critical Hit: roll the damage dice twice (p.27)." };
        tips.AddRange(Conditions.AttackNotes(c));
        int attacks = Features.AttacksPerAction(c);
        if (attacks > 1) tips.Add($"Extra Attack: you can make {attacks} attacks when you take the Attack action.");
        if (c.ClassName == "Monk" && Gear.IsMonkAttack(w)) tips.Add("Martial Arts: after the Attack action you can make one Unarmed Strike as a Bonus Action.");
        string mastery = Gear.ActiveMastery(c, w);
        if (mastery.Length > 0) tips.Add($"Mastery, {mastery}: {Gear.MasteryHint(mastery)}");
        if (c.ClassName == "Barbarian" && !Rules.IsRanged(w) && a == Ability.Str && Features.RageDamage(c) > 0)
            tips.Add($"While raging: add +{Features.RageDamage(c)} to the damage.");
        if (Features.SneakAttackDice(c) > 0 && data != null && (data.Has("Finesse") || data.Ranged))
            tips.Add($"Sneak Attack, once per turn: add {Features.SneakAttackDice(c)}d6 if you have advantage, or an enemy of the target is within 5 ft and you don't have disadvantage.");
        bool oneHandMelee = data != null && !data.Ranged && !data.Has("Two-Handed") && !w.TwoHanded;
        int dueling = Features.FeatSum(c, e => e.OneHandDamage);
        if (dueling > 0 && oneHandMelee) tips.Add($"Dueling: +{dueling} damage if this is the only weapon you hold.");
        int thrown = Features.FeatSum(c, e => e.ThrownDamage);
        if (thrown > 0 && data != null && data.Has("Thrown")) tips.Add($"Thrown Weapon Fighting: +{thrown} damage when you hit with a thrown weapon.");
        if (Features.HasFeat(c, "Great Weapon Fighting") && data != null && (data.Has("Two-Handed") || w.TwoHanded))
            tips.Add("Great Weapon Fighting: a 1 or 2 on a damage die counts as a 3.");
        if (data != null && data.Has("Light")) tips.Add("Light: after attacking with it you can attack with a different Light weapon in your other hand as a Bonus Action. Leave out your ability modifier on that damage unless it is negative.");
        if (data?.VersatileDice != null && !w.TwoHanded) tips.Add($"Versatile: held in two hands this deals {data.VersatileDice} instead.");
        if (data != null && data.Range != null)
        {
            int normal = data.Range.Value;
            int far = data.LongRange ?? normal;
            tips.Add($"Range {normal}/{far} ft: beyond the first number you have disadvantage, and you can't attack past the second.");
        }
        else if (data != null && data.ThrowRange != null)
            tips.Add($"Thrown {data.ThrowRange}/{data.ThrowLongRange ?? data.ThrowRange} ft: beyond the first number you have disadvantage.");
        if (unarmed)
            tips.Add($"Instead of damage, a hit can Grapple or Shove: the target makes a Strength or Dexterity save against DC {8 + Rules.AbilityBonus(c, Ability.Str) + Rules.ProficiencyBonus(c.Level)}.");
        foreach (var n in Gear.ArmorWarnings(c)) tips.Add(n);
        CommonTips(c, tips);

        return new RollPrompt
        {
            Title = $"Attack with {w.Name}",
            Roll = $"Roll d20 {S(toHit)} to hit\n{hit}",
            Then = "Roll the damage only if the attack hits. " + (crit < 20 ? $"Natural {crit} to 20" : "Natural 20") + ": roll the damage dice twice.",
            Breakdown = string.Join(", ", parts),
            Tips = tips,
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
            Then = "Constitution modifier added. Gain that many Hit Points: tap Heal and type the number.",
            Breakdown = $"{c.ClassName} uses a d{die}. Dice left after this one: {Math.Max(0, PlayState.HitDiceLeft(c) - 1)} of {c.Level}",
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
        Tips = { "Advantage on the check adds 5 to the score. Disadvantage takes 5 off." },
        Reference = "Passive Perception, p.372",
    };

    /// <summary>The prompt for casting a spell. <paramref name="slotLevel"/> is the level it is cast at (null = at its own level).</summary>
    public static RollPrompt SpellPrompt(Character c, SpellInfo s, int? slotLevel = null)
    {
        var tips = new List<string>();
        string roll = "";
        string then = "";
        int cast = s.Level == 0 ? 0 : Math.Max(s.Level, slotLevel ?? s.Level);
        if (s.SpellAttack != null)
        {
            var b = Rules.SpellAttackBonus(c);
            roll = b != null ? $"Roll d20 {S(b.Value)} to hit" : "Roll d20 for the spell attack";
            then = b != null ? $"{s.SpellAttack} spell attack." : "Your class has no spellcasting ability set.";
        }
        else if (s.Save != null)
        {
            roll = "You roll no d20: your targets roll";
            var dc = Rules.SpellSaveDc(c);
            then = dc != null ? $"Targets make a {s.Save} saving throw against DC {dc.Value}."
                              : $"Targets make a {s.Save} saving throw.";
        }
        var dmg = SpellBook.Damage(c, s, cast > 0 ? cast : null);
        if (dmg != null)
            tips.Add($"Damage: {dmg}. Roll the dice yourself; check the page for what happens on a successful save.");
        var heal = SpellBook.Healing(c, s, cast > 0 ? cast : null);
        if (heal != null)
        {
            tips.Add($"Healing: {heal} Hit Points. Roll the dice yourself, then tap Heal on the Play tab.");
            if (roll.Length == 0) { roll = $"Roll {heal}"; then = "The target regains that many Hit Points."; }
        }
        if (s.Level > 0 && s.Upcast != null && cast <= s.Level) tips.Add("Higher slot: " + s.Upcast + ".");
        if (s.Concentration) tips.Add("Concentration: casting another Concentration spell ends this one.");
        if (s.Ritual) tips.Add("Can be cast as a Ritual (takes 10 extra minutes, no slot).");
        foreach (var n in Gear.ArmorWarnings(c).Where(w => w.Contains("can't cast"))) tips.Add(n);
        if (roll.Length == 0)
        {
            roll = "No dice for the spell itself";
            then = "Read the spell on the page for its effect.";
        }
        tips.Add("Roll hints are generated automatically from the book text - confirm on the printed page.");
        string lvl = s.Level == 0 ? "cantrip" : cast > s.Level ? $"level {s.Level}, cast at level {cast}" : $"level {s.Level}";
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
}
