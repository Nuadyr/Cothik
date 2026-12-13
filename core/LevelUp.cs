namespace Cothik.Core;

public enum LevelStep { HitPoints, Features, Asi, Subclass }

/// <summary>A suggested Ability Score Improvement and the plain-language reason, both worked out from THIS character.</summary>
public sealed record AsiSuggestion(List<(Ability Ability, int Amount)> Picks, string Reason);

/// <summary>Everything the level-up guide decides: which steps apply, what to suggest, and how to apply the answers.</summary>
public static class LevelUp
{
    public const int MaxScore = 20;
    static readonly int[] StandardAsiLevels = { 4, 8, 12, 16, 19 };

    /// <summary>XP has reached the next level's threshold.</summary>
    public static bool Pending(Character c) => c.Level < 20 && Rules.LevelForXp(c.Xp) > c.Level;

    public static int XpForNext(Character c) => c.Level >= 20 ? 0 : Rules.XpForLevel[c.Level];

    public static bool GetsAsi(Character c, int level)
    {
        var k = GameData.FindClass(c.ClassName);
        var custom = k?.AsiLevels;
        return (custom != null && custom.Count > 0 ? custom.ToArray() : StandardAsiLevels).Contains(level);
    }

    public static bool NeedsSubclass(Character c, int level)
    {
        int at = GameData.FindClass(c.ClassName)?.SubclassLevel ?? 0;
        if (at <= 0) at = 3;
        return level >= at && string.IsNullOrWhiteSpace(c.Subclass);
    }

    public static List<ClassFeature> Features(Character c, int level) =>
        GameData.FindClass(c.ClassName)?.Features?.Where(f => f.Level == level).ToList() ?? new List<ClassFeature>();

    /// <summary>The screens to show for going up to <paramref name="level"/>, in order. Steps with nothing to decide are left out.</summary>
    public static List<LevelStep> Steps(Character c, int level)
    {
        var steps = new List<LevelStep> { LevelStep.HitPoints };
        if (Features(c, level).Count > 0) steps.Add(LevelStep.Features);
        if (GetsAsi(c, level)) steps.Add(LevelStep.Asi);
        if (NeedsSubclass(c, level)) steps.Add(LevelStep.Subclass);
        return steps;
    }

    public static int HitDie(Character c) => GameData.FindClass(c.ClassName)?.HitDie ?? 8;

    /// <summary>The class's main abilities, in the order the book lists them ("Strength or Dexterity", "Dexterity and Wisdom").</summary>
    public static List<Ability> PrimaryAbilities(Character c)
    {
        var text = GameData.FindClass(c.ClassName)?.PrimaryAbility ?? "";
        var result = new List<Ability>();
        foreach (var part in text.Split(new[] { " or ", " and ", ",", "/" }, StringSplitOptions.RemoveEmptyEntries))
        {
            var a = Abilities.FromName(part.Trim());
            if (a != null && !result.Contains(a.Value)) result.Add(a.Value);
        }
        return result;
    }

    /// <summary>
    /// Suggests where the two points go, using the character's own class and current scores:
    /// raise the highest main ability; if that score is odd, +1 there (so the next +1 makes the modifier rise) and +1 to the
    /// next most useful score. Scores never pass 20.
    /// </summary>
    public static AsiSuggestion SuggestAsi(Character c)
    {
        var prim = PrimaryAbilities(c);
        var below = prim.Where(a => c.Get(a) < MaxScore).OrderByDescending(c.Get).ToList();
        string cls = c.ClassName;

        if (below.Count == 0)
        {
            if (c.Get(Ability.Con) < MaxScore)
                return new AsiSuggestion(new() { (Ability.Con, Math.Min(2, MaxScore - c.Get(Ability.Con))) },
                    $"Your {cls}'s main abilities are already at 20, so extra Hit Points from Constitution help most.");
            return new AsiSuggestion(new(), "Your main abilities and Constitution are already at 20. Consider a feat.");
        }

        var top = below[0];
        int s = c.Get(top);
        string main = prim.Count > 1
            ? $"{top.Name()} is your highest of the {cls}'s main abilities ({s})."
            : $"{top.Name()} is the {cls}'s main ability ({s}).";

        if (s % 2 == 0 && s <= MaxScore - 2)
            return new AsiSuggestion(new() { (top, 2) }, main + " +2 raises its modifier straight away.");

        var others = prim.Where(a => a != top).Append(Ability.Con).Distinct().Where(a => c.Get(a) < MaxScore).ToList();
        if (others.Count == 0)
            return new AsiSuggestion(new() { (top, 1) }, main);
        // Prefer a second score that is odd: +1 there makes its modifier rise.
        Ability second = others.Any(a => c.Get(a) % 2 == 1) ? others.First(a => c.Get(a) % 2 == 1) : others[0];

        string why = s % 2 == 1
            ? $"{main} Your score is odd, so +1 here then +1 to {second.Name()} ({c.Get(second)}) uses both points well."
            : $"{main} It is one short of 20, so +1 there and +1 to {second.Name()} ({c.Get(second)}).";
        return new AsiSuggestion(new() { (top, 1), (second, 1) }, why);
    }

    /// <summary>Max Hit Points if the level were applied with these choices. Works on a copy; the real character is untouched.</summary>
    public static int PreviewMaxHp(Character c, int level, int? hpRoll, IEnumerable<(Ability Ability, int Amount)> asi)
    {
        var copy = CharacterStore.FromJson(CharacterStore.ToJson(c)) ?? c;
        Apply(copy, level, hpRoll, asi, null, null);
        return Rules.MaxHp(copy);
    }

    /// <summary>Applies one level: HP roll (null = fixed average), score increases, optional feat and subclass.</summary>
    public static void Apply(Character c, int level, int? hpRoll, IEnumerable<(Ability Ability, int Amount)> asi, string? feat, string? subclass)
    {
        level = Math.Clamp(level, 2, 20);
        int die = HitDie(c);
        int oldMax = Rules.MaxHp(c);
        int oldCurrent = Rules.CurrentHp(c);

        // HpRolls[0] is level 2. Fill any gap with the fixed value so the entry lands on the right level.
        while (c.HpRolls.Count < level - 2) c.HpRolls.Add(Rules.FixedHpPerLevel(die));
        int gain = Math.Clamp(hpRoll ?? Rules.FixedHpPerLevel(die), 1, die);
        if (c.HpRolls.Count == level - 2) c.HpRolls.Add(gain); else c.HpRolls[level - 2] = gain;

        c.Level = level;
        c.Xp = Math.Max(c.Xp, Rules.XpForLevel[level - 1]);

        foreach (var (a, n) in asi) c.Set(a, Math.Min(MaxScore, c.Get(a) + n));
        if (!string.IsNullOrWhiteSpace(feat)) c.Feats.Add(feat.Trim());
        if (!string.IsNullOrWhiteSpace(subclass)) c.Subclass = subclass.Trim();

        int newMax = Rules.MaxHp(c);
        c.CurrentHp = Math.Clamp(oldCurrent + (newMax - oldMax), 0, newMax);
    }
}
