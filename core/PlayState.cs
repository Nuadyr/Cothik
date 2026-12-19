namespace Cothik.Core;

/// <summary>The 15 conditions of the 2024 rules, with a plain line on what each does and how it changes rolls.</summary>
public static class Conditions
{
    public static readonly (string Name, string Summary)[] All =
    {
        ("Blinded", "You can't see. Your attacks have disadvantage and attacks against you have advantage."),
        ("Charmed", "You can't attack or harm the charmer. The charmer has advantage on social checks against you."),
        ("Deafened", "You can't hear and automatically fail checks that need hearing."),
        ("Frightened", "Disadvantage on attacks and checks while you can see the source. You can't move closer to it."),
        ("Grappled", "Your Speed is 0. Disadvantage on attacks against anyone but the grappler."),
        ("Incapacitated", "No actions, Bonus Actions or Reactions. Your concentration breaks and you can't speak."),
        ("Invisible", "You have advantage on attacks and Initiative. Attacks against you have disadvantage."),
        ("Paralyzed", "Incapacitated, Speed 0, you fail Strength and Dexterity saves, and hits from 5 ft away are crits."),
        ("Petrified", "Turned to stone. Incapacitated, Speed 0, you fail Strength and Dexterity saves, resistance to all damage."),
        ("Poisoned", "Disadvantage on attack rolls and ability checks."),
        ("Prone", "Your attacks have disadvantage. Melee attacks against you have advantage, ranged ones disadvantage."),
        ("Restrained", "Speed 0. Your attacks and Dexterity saves have disadvantage. Attacks against you have advantage."),
        ("Stunned", "Incapacitated. You fail Strength and Dexterity saves. Attacks against you have advantage."),
        ("Unconscious", "Incapacitated and Prone, you drop what you hold, fail Strength and Dexterity saves, and hits from 5 ft away are crits."),
    };

    /// <summary>Conditions shown as toggles. Exhaustion is a level, kept separately.</summary>
    public static IEnumerable<string> Names => All.Select(a => a.Name);

    public static string Summary(string name) => All.FirstOrDefault(a => a.Name == name).Summary ?? "";

    public static bool Has(Character c, string name) => c.Conditions.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));

    public static void Toggle(Character c, string name)
    {
        int i = c.Conditions.FindIndex(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) c.Conditions.RemoveAt(i); else c.Conditions.Add(name);
    }

    public static bool ZeroesSpeed(Character c) =>
        Has(c, "Grappled") || Has(c, "Restrained") || Has(c, "Paralyzed") || Has(c, "Petrified");

    /// <summary>What the player's conditions do to an attack roll, in words. Empty if nothing.</summary>
    public static List<string> AttackNotes(Character c)
    {
        var notes = new List<string>();
        var dis = new[] { "Blinded", "Frightened", "Poisoned", "Prone", "Restrained" }.Where(n => Has(c, n)).ToList();
        if (dis.Count > 0) notes.Add("Disadvantage on this attack: " + string.Join(", ", dis) + ".");
        if (Has(c, "Invisible")) notes.Add("Advantage on this attack: you are Invisible.");
        if (Has(c, "Incapacitated") || Has(c, "Paralyzed") || Has(c, "Stunned") || Has(c, "Unconscious") || Has(c, "Petrified"))
            notes.Add("You can't take actions while you are in your current condition.");
        return notes;
    }

    public static List<string> CheckNotes(Character c)
    {
        var dis = new[] { "Poisoned", "Frightened" }.Where(n => Has(c, n)).ToList();
        return dis.Count > 0 ? new List<string> { "Disadvantage on this check: " + string.Join(", ", dis) + "." } : new List<string>();
    }

    public static List<string> SaveNotes(Character c, Ability a)
    {
        var notes = new List<string>();
        if (a == Ability.Str || a == Ability.Dex)
        {
            var fails = new[] { "Paralyzed", "Stunned", "Unconscious", "Petrified" }.Where(n => Has(c, n)).ToList();
            if (fails.Count > 0) notes.Add("You automatically fail this save: " + string.Join(", ", fails) + ".");
        }
        if (a == Ability.Dex && Has(c, "Restrained")) notes.Add("Disadvantage on this save: Restrained.");
        if (c.ClassName == "Barbarian" && c.Level >= 2 && a == Ability.Dex && !Has(c, "Incapacitated"))
            notes.Add("Danger Sense: advantage on Dexterity saves.");
        return notes;
    }
}

public enum DeathSave { Success, Failure, NaturalOne, NaturalTwenty }

/// <summary>Hit Points, temporary Hit Points, death saves, concentration and rests. The player taps what happened; nothing is rolled.</summary>
public static class PlayState
{
    public static bool IsDown(Character c) => Rules.CurrentHp(c) == 0;

    public static bool IsDead(Character c) => c.DeathFailures >= 3;

    /// <summary>"", "Dying", "Stable" or "Dead".</summary>
    public static string DeathStatus(Character c)
    {
        if (!IsDown(c)) return "";
        if (IsDead(c)) return "Dead";
        return c.Stable ? "Stable" : "Dying";
    }

    /// <summary>Takes damage: temporary Hit Points go first. At 0 HP it counts as a death save failure (two for a crit).</summary>
    public static void Damage(Character c, int amount, bool critical = false)
    {
        if (amount <= 0) return;
        int max = Rules.MaxHp(c);
        int hp = Rules.CurrentHp(c);
        if (hp == 0)
        {
            c.Stable = false;
            c.DeathFailures = Math.Min(3, c.DeathFailures + (critical ? 2 : 1));
            return;
        }
        int rest = amount;
        int soak = Math.Min(c.TempHp, rest);
        c.TempHp -= soak;
        rest -= soak;
        if (rest <= 0) return;
        int after = hp - rest;
        if (after <= 0)
        {
            c.CurrentHp = 0;
            c.DeathSuccesses = 0;
            c.DeathFailures = 0;
            c.Stable = false;
            // Damage left over that equals or beats the Hit Point maximum kills outright.
            if (-after >= max) c.DeathFailures = 3;
        }
        else c.CurrentHp = after;
    }

    /// <summary>Heals up to the maximum. Any healing from 0 HP ends the dying state.</summary>
    public static void Heal(Character c, int amount)
    {
        if (amount <= 0 || IsDead(c)) return;
        int max = Rules.MaxHp(c);
        int hp = Rules.CurrentHp(c);
        c.CurrentHp = Math.Min(max, hp + amount);
        if (hp == 0) ClearDeathSaves(c);
    }

    /// <summary>Temporary Hit Points do not stack: you keep the larger number.</summary>
    public static void GiveTempHp(Character c, int amount) => c.TempHp = Math.Max(c.TempHp, Math.Max(0, amount));

    public static void ClearDeathSaves(Character c)
    {
        c.DeathSuccesses = 0;
        c.DeathFailures = 0;
        c.Stable = false;
    }

    /// <summary>Records one death save. Returns a short sentence for the player.</summary>
    public static string RecordDeathSave(Character c, DeathSave result)
    {
        if (!IsDown(c)) return "You are not at 0 Hit Points.";
        switch (result)
        {
            case DeathSave.NaturalTwenty:
                c.CurrentHp = 1;
                ClearDeathSaves(c);
                return "Natural 20: you regain 1 Hit Point and are back on your feet.";
            case DeathSave.NaturalOne:
                c.DeathFailures = Math.Min(3, c.DeathFailures + 2);
                break;
            case DeathSave.Failure:
                c.DeathFailures = Math.Min(3, c.DeathFailures + 1);
                break;
            default:
                c.DeathSuccesses = Math.Min(3, c.DeathSuccesses + 1);
                break;
        }
        if (c.DeathFailures >= 3) return "Three failures. The character dies unless something saves them.";
        if (c.DeathSuccesses >= 3)
        {
            c.DeathSuccesses = 0;
            c.DeathFailures = 0;
            c.Stable = true;
            return "Three successes. You are Stable at 0 Hit Points.";
        }
        return $"{c.DeathSuccesses} success, {c.DeathFailures} failure.";
    }

    // ---- Hit Dice

    public static int HitDiceLeft(Character c) => Math.Max(0, c.Level - c.HitDiceSpent);

    /// <summary>Spends one Hit Die for a Short Rest. Returns false if none are left.</summary>
    public static bool SpendHitDie(Character c)
    {
        if (HitDiceLeft(c) <= 0) return false;
        c.HitDiceSpent++;
        return true;
    }

    // ---- Concentration

    public static void StartConcentrating(Character c, string spell) => c.Concentrating = spell;

    public static void StopConcentrating(Character c) => c.Concentrating = "";

    // ---- Rests

    /// <summary>A Short Rest: Short Rest features return, Pact slots return, and a Ranger's Tireless eases Exhaustion.</summary>
    public static void ShortRest(Character c)
    {
        foreach (var r in LimitedUse.For(c))
        {
            if (r.Refresh == "short") c.ResourceUsed.Remove(r.Id);
            else if (r.Refresh == "short1" && r.Used > 0) c.ResourceUsed[r.Id] = r.Used - 1;
        }
        if (c.ClassName == "Warlock") Array.Clear(c.SlotsUsed);
        if (c.ClassName == "Ranger" && c.Level >= 10 && c.Exhaustion > 0) c.Exhaustion--;
    }

    /// <summary>A Long Rest: HP, Hit Dice, spell slots, features and death saves all return, and Exhaustion drops by 1.</summary>
    public static void LongRest(Character c)
    {
        c.CurrentHp = Rules.MaxHp(c);
        c.TempHp = 0;
        c.HitDiceSpent = 0;
        c.ResourceUsed.Clear();
        Array.Clear(c.SlotsUsed);
        ClearDeathSaves(c);
        if (c.Exhaustion > 0) c.Exhaustion--;
        if (Features.Species(c)?.Effects.HeroicInspirationOnLongRest == true) c.HeroicInspiration = true;
    }
}
