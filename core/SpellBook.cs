using System.Text.RegularExpressions;

namespace Cothik.Core;

/// <summary>Small helpers for dice written as text, like "2d8" or "1d4+1".</summary>
public static class Dice
{
    static readonly Regex Plain = new(@"^(\d+)d(\d+)$", RegexOptions.Compiled);

    /// <summary>Adds <paramref name="steps"/> copies of an increase to a base. "2d8" + "2d8" x1 = "4d8". Other mixes are shown as a sum.</summary>
    public static string Add(string baseDice, string increase, int steps)
    {
        if (steps <= 0) return baseDice;
        var b = Plain.Match(baseDice.Trim());
        var i = Plain.Match(increase.Trim());
        if (b.Success && i.Success && b.Groups[2].Value == i.Groups[2].Value)
            return $"{int.Parse(b.Groups[1].Value) + steps * int.Parse(i.Groups[1].Value)}d{b.Groups[2].Value}";
        if (int.TryParse(baseDice, out var bn) && int.TryParse(increase, out var inn)) return (bn + steps * inn).ToString();
        string inc = i.Success ? $"{steps * int.Parse(i.Groups[1].Value)}d{i.Groups[2].Value}" : (int.TryParse(increase, out var k) ? (steps * k).ToString() : increase + " x" + steps);
        return baseDice + " + " + inc;
    }

    /// <summary>Multiplies the dice count: "1d10" x3 = "3d10".</summary>
    public static string Times(string dice, int times)
    {
        var m = Plain.Match(dice.Trim());
        return m.Success ? $"{int.Parse(m.Groups[1].Value) * times}d{m.Groups[2].Value}" : dice;
    }
}

/// <summary>Spell slots, prepared spells, cantrips and how a spell scales. Counts come from data/progression.json.</summary>
public static class SpellBook
{
    public const int MaxSlotLevel = 9;

    /// <summary>Which table the character reads: their class, or the Eldritch Knight and Arcane Trickster tables.</summary>
    public static string TableKey(Character c) => CharacterBuild.IsThirdCaster(c) ? CharacterBuild.Subclass(c) : c.ClassName;

    public static LevelRow? Row(Character c) => Progression.Row(TableKey(c), c.Level);

    /// <summary>The table row for a given level, reading a third caster's table from the level the subclass starts.</summary>
    public static LevelRow? RowAt(Character c, int level)
    {
        string sub = c.Subclass?.Trim() ?? "";
        bool third = (c.ClassName == "Fighter" && sub == "Eldritch Knight") || (c.ClassName == "Rogue" && sub == "Arcane Trickster");
        return Progression.Row(third && level >= CharacterBuild.SubclassMinLevel ? sub : c.ClassName, level);
    }

    public static int[] Slots(Character c) => Row(c)?.Slots ?? new int[MaxSlotLevel];

    public static bool HasSlots(Character c) => Slots(c).Any(s => s > 0);

    public static bool IsCaster(Character c)
    {
        var r = Row(c);
        return r != null && (r.Slots.Any(s => s > 0) || r.Cantrips > 0 || r.Prepared > 0);
    }

    public static int CantripsAllowed(Character c) => Row(c) is { } row ? row.Cantrips + Picks.ExtraCantrips(c) : 0;

    public static int PreparedAllowed(Character c) => Row(c)?.Prepared ?? 0;

    public static int SlotsLeft(Character c, int level)
    {
        if (level < 1 || level > MaxSlotLevel) return 0;
        return Math.Max(0, Slots(c)[level - 1] - c.SlotsUsed[level - 1]);
    }

    /// <summary>The highest spell level the character has slots for (0 = none). A Warlock's slots are all this level.</summary>
    public static int HighestSlotLevel(Character c)
    {
        var s = Slots(c);
        for (int i = MaxSlotLevel - 1; i >= 0; i--) if (s[i] > 0) return i + 1;
        return 0;
    }

    public static bool SpendSlot(Character c, int level)
    {
        if (SlotsLeft(c, level) <= 0) return false;
        c.SlotsUsed[level - 1]++;
        return true;
    }

    public static void RestoreSlot(Character c, int level)
    {
        if (level >= 1 && level <= MaxSlotLevel && c.SlotsUsed[level - 1] > 0) c.SlotsUsed[level - 1]--;
    }

    /// <summary>The lowest slot level at or above the spell's level that still has a slot, or 0 if none does.</summary>
    public static int LowestSlotFor(Character c, SpellInfo s)
    {
        for (int l = Math.Max(1, s.Level); l <= MaxSlotLevel; l++) if (SlotsLeft(c, l) > 0) return l;
        return 0;
    }

    // ---- Which spells the character has

    public static bool IsPrepared(Character c, SpellInfo s) =>
        (s.Level == 0 ? c.KnownCantrips : c.PreparedSpells).Any(n => n.Equals(s.Name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Null if the spell can be added; otherwise a short reason.</summary>
    public static string? CannotAdd(Character c, SpellInfo s)
    {
        if (IsPrepared(c, s)) return null;
        if (s.Level > CharacterBuild.MaxSpellLevel(c)) return $"You can't use level {s.Level} spells yet.";
        if (s.Level == 0)
            return c.KnownCantrips.Count >= CantripsAllowed(c) ? $"You already know {CantripsAllowed(c)} cantrips." : null;
        return c.PreparedSpells.Count >= PreparedAllowed(c) ? $"You already have {PreparedAllowed(c)} spells prepared." : null;
    }

    public static void Add(Character c, SpellInfo s)
    {
        var list = s.Level == 0 ? c.KnownCantrips : c.PreparedSpells;
        if (!IsPrepared(c, s)) list.Add(s.Name);
    }

    public static void Remove(Character c, SpellInfo s)
    {
        var list = s.Level == 0 ? c.KnownCantrips : c.PreparedSpells;
        list.RemoveAll(n => n.Equals(s.Name, StringComparison.OrdinalIgnoreCase));
    }

    public static List<SpellInfo> MySpells(Character c) =>
        c.KnownCantrips.Concat(c.PreparedSpells).Concat(Picks.LandSpells(c)).Distinct(StringComparer.OrdinalIgnoreCase).Select(GameData.FindSpell).Where(s => s != null).Select(s => s!)
            .OrderBy(s => s.Level).ThenBy(s => s.Name).ToList();

    // ---- Casting

    /// <summary>Casts a spell: spends a slot of that level (cantrips are free) and tracks concentration. Returns a message for the player.</summary>
    public static string Cast(Character c, SpellInfo s, int slotLevel)
    {
        if (s.Level > 0)
        {
            if (slotLevel < s.Level) slotLevel = s.Level;
            if (!SpendSlot(c, slotLevel)) return $"No level {slotLevel} slots left.";
        }
        if (s.Concentration)
        {
            string was = c.Concentrating;
            c.Concentrating = s.Name;
            if (was.Length > 0 && !was.Equals(s.Name, StringComparison.OrdinalIgnoreCase)) return $"You stopped concentrating on {was}.";
        }
        return "";
    }

    // ---- Scaling

    public static int CantripTier(int level) => 1 + (level >= 5 ? 1 : 0) + (level >= 11 ? 1 : 0) + (level >= 17 ? 1 : 0);

    static readonly Regex DamageText = new(@"^(\d+d\d+)(\s*\+\s*\d+)?\s*(.*)$", RegexOptions.Compiled);
    static readonly Regex UpcastText = new(@"^\+(\d+(?:d\d+)?) for each slot level above (\d+)$", RegexOptions.Compiled);

    static string ScaleByUpcast(string dice, SpellInfo s, int slotLevel)
    {
        if (s.Upcast == null || slotLevel <= s.Level) return dice;
        var m = UpcastText.Match(s.Upcast);
        if (!m.Success) return dice;
        int steps = slotLevel - int.Parse(m.Groups[2].Value);
        return steps > 0 ? Dice.Add(dice, m.Groups[1].Value, steps) : dice;
    }

    /// <summary>The spell's damage for this character: cantrips scaled by level, other spells by the slot used. Null if it has none.</summary>
    public static string? Damage(Character c, SpellInfo s, int? slotLevel)
    {
        if (s.Damage == null) return null;
        var m = DamageText.Match(s.Damage);
        if (!m.Success) return s.Damage;
        string dice = m.Groups[1].Value;
        string flat = m.Groups[2].Value.Replace(" ", "");
        string type = m.Groups[3].Value;
        if (s.Beams) return $"{CantripTier(c.Level)} beam(s), {dice} {type} each".Replace("  ", " ");
        if (s.Level == 0 && s.CantripScaling) dice = Dice.Times(dice, CantripTier(c.Level));
        else if (slotLevel != null) dice = ScaleByUpcast(dice, s, slotLevel.Value);
        return $"{dice}{flat} {type}".Trim();
    }

    /// <summary>The spell's healing for this character with the modifier worked out. Null if the data has none.</summary>
    public static string? Healing(Character c, SpellInfo s, int? slotLevel)
    {
        if (s.Healing == null) return null;
        string text = s.Healing;
        var ability = Rules.SpellcastingAbility(c);
        string mod = ability == null ? "your spellcasting modifier" : Rules.Signed(Rules.AbilityBonus(c, ability.Value));
        const string marker = " + spellcasting modifier";
        bool addMod = text.EndsWith(marker, StringComparison.Ordinal);
        string dice = addMod ? text[..^marker.Length] : text;
        if (slotLevel != null) dice = ScaleByUpcast(dice, s, slotLevel.Value);
        return addMod ? $"{dice} {(mod.StartsWith('+') || mod.StartsWith('-') ? mod[0] + " " + mod[1..] : "+ " + mod)}" : dice;
    }
}
