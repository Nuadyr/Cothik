namespace Cothik.Core;

public enum LevelStep { HitPoints, Features, Asi, Subclass, Spells }

/// <summary>A suggested Ability Score Improvement and the plain-language reason, both worked out from THIS character.</summary>
public sealed record AsiSuggestion(List<(Ability Ability, int Amount)> Picks, string Reason);

/// <summary>Everything the level-up guide decides: which steps apply, what to suggest, and how to apply the answers.</summary>
public static class LevelUp
{
    public const int MaxScore = 20;
    /// <summary>Epic Boon feats raise a score to at most 30.</summary>
    public const int EpicMaxScore = 30;
    /// <summary>Primal Champion and Body and Mind raise scores to at most 25.</summary>
    public const int CapstoneMaxScore = 25;
    public const int EpicBoonLevel = 19;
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

    /// <summary>Level 19 gives an Epic Boon feat (or another feat) instead of a plain Ability Score Improvement.</summary>
    public static bool IsEpicBoonLevel(int level) => level == EpicBoonLevel;

    public static List<string> EpicBoonFeats() =>
        GameData.Feats.Where(f => f.Category == "Epic Boon").Select(f => f.Name).OrderBy(n => n).ToList();

    /// <summary>General feats, which a normal level-up can take (the Ability Score Improvement feat is the +2 route).</summary>
    public static List<string> GeneralFeats() =>
        GameData.Feats.Where(f => f.Category == "General" && f.Name != "Ability Score Improvement").Select(f => f.Name).OrderBy(n => n).ToList();

    public static bool NeedsSubclass(Character c, int level)
    {
        int at = GameData.FindClass(c.ClassName)?.SubclassLevel ?? 0;
        if (at <= 0) at = 3;
        return level >= at && string.IsNullOrWhiteSpace(c.Subclass);
    }

    /// <summary>Class features gained at this level, plus those of the chosen subclass.</summary>
    public static List<ClassFeature> Features(Character c, int level)
    {
        var list = GameData.FindClass(c.ClassName)?.Features?.Where(f => f.Level == level).ToList() ?? new List<ClassFeature>();
        var sub = c.Subclass?.Trim() ?? "";
        var dict = GameData.FindClass(c.ClassName)?.SubclassFeatures;
        if (sub.Length > 0 && dict != null)
        {
            var hit = dict.FirstOrDefault(kv => string.Equals(kv.Key, sub, StringComparison.OrdinalIgnoreCase));
            if (hit.Value != null) list.AddRange(hit.Value.Where(f => f.Level == level));
        }
        return list;
    }

    /// <summary>True when this level raises the number of cantrips or prepared spells, or opens a new slot level.</summary>
    public static bool GainsSpells(Character c, int level)
    {
        var now = SpellBook.RowAt(c, level);
        var before = SpellBook.RowAt(c, level - 1);
        if (now == null || before == null) return false;
        int Top(LevelRow r) => Array.FindLastIndex(r.Slots, s => s > 0);
        return now.Cantrips > before.Cantrips || now.Prepared > before.Prepared || Top(now) > Top(before);
    }

    /// <summary>The screens to show for going up to <paramref name="level"/>, in order. Steps with nothing to decide are left out.</summary>
    public static List<LevelStep> Steps(Character c, int level)
    {
        var steps = new List<LevelStep> { LevelStep.HitPoints };
        if (Features(c, level).Count > 0) steps.Add(LevelStep.Features);
        if (GetsAsi(c, level)) steps.Add(LevelStep.Asi);
        if (NeedsSubclass(c, level)) steps.Add(LevelStep.Subclass);
        if (GainsSpells(c, level)) steps.Add(LevelStep.Spells);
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
        var below = prim.Where(a => c.Raw(a) < MaxScore).OrderByDescending(c.Raw).ToList();
        string cls = c.ClassName;

        if (below.Count == 0)
        {
            if (c.Raw(Ability.Con) < MaxScore)
                return new AsiSuggestion(new() { (Ability.Con, Math.Min(2, MaxScore - c.Raw(Ability.Con))) },
                    $"Your {cls}'s main abilities are already at 20, so extra Hit Points from Constitution help most.");
            return new AsiSuggestion(new(), "Your main abilities and Constitution are already at 20. Consider a feat.");
        }

        var top = below[0];
        int s = c.Raw(top);
        string main = prim.Count > 1
            ? $"{top.Name()} is your highest of the {cls}'s main abilities ({s})."
            : $"{top.Name()} is the {cls}'s main ability ({s}).";

        if (s % 2 == 0 && s <= MaxScore - 2)
            return new AsiSuggestion(new() { (top, 2) }, main + " +2 raises its modifier straight away.");

        var others = prim.Where(a => a != top).Append(Ability.Con).Distinct().Where(a => c.Raw(a) < MaxScore).ToList();
        if (others.Count == 0)
            return new AsiSuggestion(new() { (top, 1) }, main);
        // Prefer a second score that is odd: +1 there makes its modifier rise.
        Ability second = others.Any(a => c.Raw(a) % 2 == 1) ? others.First(a => c.Raw(a) % 2 == 1) : others[0];

        string why = s % 2 == 1
            ? $"{main} Your score is odd, so +1 here then +1 to {second.Name()} ({c.Raw(second)}) uses both points well."
            : $"{main} It is one short of 20, so +1 there and +1 to {second.Name()} ({c.Raw(second)}).";
        return new AsiSuggestion(new() { (top, 1), (second, 1) }, why);
    }

    /// <summary>Max Hit Points if the level were applied with these choices. Works on a copy; the real character is untouched.</summary>
    public static int PreviewMaxHp(Character c, int level, int? hpRoll, IEnumerable<(Ability Ability, int Amount)> asi)
    {
        var copy = CharacterStore.FromJson(CharacterStore.ToJson(c)) ?? c;
        Apply(copy, level, hpRoll, asi, null, null);
        return Rules.MaxHp(copy);
    }

    /// <summary>Records a feat. Resilient names its ability, "Resilient (Wisdom)", which also gives that saving throw.</summary>
    public static void AddFeat(Character c, string feat)
    {
        feat = feat.Trim();
        if (feat.Length == 0) return;
        c.Feats.Add(feat);
        int open = feat.IndexOf('(');
        if (feat.StartsWith("Resilient", StringComparison.OrdinalIgnoreCase) && open > 0)
        {
            var a = Abilities.FromName(feat[(open + 1)..].TrimEnd(')'));
            if (a != null && !c.ExtraSaves.Contains(a.Value.Name())) c.ExtraSaves.Add(a.Value.Name());
        }
    }

    /// <summary>Takes a feat away again. A Resilient feat also takes back its saving throw.</summary>
    public static void RemoveFeat(Character c, string feat)
    {
        int i = c.Feats.FindIndex(f => string.Equals(f, feat, StringComparison.OrdinalIgnoreCase));
        if (i < 0) return;
        c.Feats.RemoveAt(i);
        int open = feat.IndexOf('(');
        if (feat.StartsWith("Resilient", StringComparison.OrdinalIgnoreCase) && open > 0)
        {
            var a = Abilities.FromName(feat[(open + 1)..].TrimEnd(')'));
            if (a != null && !c.Feats.Any(f => f.StartsWith("Resilient (" + a.Value.Name(), StringComparison.OrdinalIgnoreCase)))
                c.ExtraSaves.RemoveAll(x => string.Equals(x, a.Value.Name(), StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Applies one level: HP roll (null = fixed average), score increases, optional feat and subclass.
    /// <paramref name="maxScore"/> is 20 for a normal increase and 30 for an Epic Boon.
    /// Level 20 adds the Barbarian's Primal Champion and the Monk's Body and Mind (+4 to two scores, up to 25).
    /// </summary>
    public static void Apply(Character c, int level, int? hpRoll, IEnumerable<(Ability Ability, int Amount)> asi, string? feat, string? subclass,
        int maxScore = MaxScore)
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

        foreach (var (a, n) in asi) c.Set(a, Math.Min(maxScore, c.Raw(a) + n));
        if (!string.IsNullOrWhiteSpace(feat)) AddFeat(c, feat);
        if (!string.IsNullOrWhiteSpace(subclass)) c.Subclass = subclass.Trim();

        if (level == 20)
        {
            if (c.ClassName == "Barbarian") foreach (var a in new[] { Ability.Str, Ability.Con }) Capstone(c, a);
            if (c.ClassName == "Monk") foreach (var a in new[] { Ability.Dex, Ability.Wis }) Capstone(c, a);
        }

        int newMax = Rules.MaxHp(c);
        c.CurrentHp = Math.Clamp(oldCurrent + (newMax - oldMax), 0, newMax);
    }

    /// <summary>+4 up to a maximum of 25. A score that is already higher stays as it is.</summary>
    static void Capstone(Character c, Ability a)
    {
        if (c.Raw(a) >= CapstoneMaxScore) return;
        c.Set(a, Math.Min(CapstoneMaxScore, c.Raw(a) + 4));
    }
}
