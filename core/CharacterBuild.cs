namespace Cothik.Core;

/// <summary>Legal score building (standard array plus background bonus) and subclass effects.</summary>
public static class CharacterBuild
{
    public const int SubclassMinLevel = 3;
    public static readonly int[] StandardArray = { 15, 14, 13, 12, 10, 8 };

    static readonly Dictionary<string, Ability[]> Backgrounds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Acolyte"] = new[] { Ability.Int, Ability.Wis, Ability.Cha },
        ["Artisan"] = new[] { Ability.Str, Ability.Dex, Ability.Int },
        ["Charlatan"] = new[] { Ability.Dex, Ability.Con, Ability.Cha },
        ["Criminal"] = new[] { Ability.Dex, Ability.Con, Ability.Int },
        ["Entertainer"] = new[] { Ability.Str, Ability.Dex, Ability.Cha },
        ["Farmer"] = new[] { Ability.Str, Ability.Con, Ability.Wis },
        ["Guard"] = new[] { Ability.Str, Ability.Int, Ability.Wis },
        ["Guide"] = new[] { Ability.Dex, Ability.Con, Ability.Wis },
        ["Hermit"] = new[] { Ability.Con, Ability.Wis, Ability.Cha },
        ["Merchant"] = new[] { Ability.Con, Ability.Int, Ability.Cha },
        ["Noble"] = new[] { Ability.Str, Ability.Int, Ability.Cha },
        ["Sage"] = new[] { Ability.Con, Ability.Int, Ability.Wis },
        ["Sailor"] = new[] { Ability.Str, Ability.Dex, Ability.Wis },
        ["Scribe"] = new[] { Ability.Dex, Ability.Int, Ability.Wis },
        ["Soldier"] = new[] { Ability.Str, Ability.Dex, Ability.Con },
        ["Wayfarer"] = new[] { Ability.Dex, Ability.Wis, Ability.Cha },
    };

    /// <summary>The chosen subclass once the character is high enough to have one, otherwise "".</summary>
    public static string Subclass(Character c) => c.Level >= SubclassMinLevel ? c.Subclass.Trim() : "";

    static bool Has(Character c, string name) => Subclass(c).Equals(name, StringComparison.OrdinalIgnoreCase);

    public static bool IsThirdCaster(Character c) =>
        (c.ClassName == "Fighter" && Has(c, "Eldritch Knight")) || (c.ClassName == "Rogue" && Has(c, "Arcane Trickster"));

    public static string SpellList(Character c) => IsThirdCaster(c) ? "Wizard" : c.ClassName;

    public static int MaxSpellLevel(Character c)
    {
        const int offset = 5, step = 6; // third casters: spell levels 1-4 at levels 3, 7, 13, 19
        return IsThirdCaster(c) ? (c.Level + offset) / step : Rules.MaxSpellLevel(c.ClassName, c.Level);
    }

    /// <summary>Draconic Resilience (Sorcerer level from level 3), Dwarven Toughness and Tough: extra Hit Points.</summary>
    public static int BonusHp(Character c) =>
        (c.ClassName == "Sorcerer" && Has(c, "Draconic Sorcery") ? c.Level : 0) + Features.HpPerLevelBonus(c) * c.Level;

    /// <summary>Lowest d20 roll that is a Critical Hit with a weapon (Champion improves it).</summary>
    public static int CritFrom(Character c)
    {
        const int normal = 20, improved = 19, superior = 18, superiorLevel = 15;
        if (c.ClassName != "Fighter" || !Has(c, "Champion")) return normal;
        return c.Level >= superiorLevel ? superior : improved;
    }

    /// <summary>Every legal way to spend the background bonus. Empty if no background is chosen.</summary>
    public static List<(string Label, int[] Bonus)> BonusOptions(Character c)
    {
        var list = new List<(string, int[])>();
        if (!Backgrounds.TryGetValue(c.Background.Trim(), out var three)) return list;
        var primary = Priority(c)[0];
        foreach (var two in three.OrderByDescending(a => a == primary))
            foreach (var one in three.Where(a => a != two))
            {
                var b = new int[StandardArray.Length];
                b[(int)two] = 2;
                b[(int)one] = 1;
                list.Add(($"+2 {two.Name()}, +1 {one.Name()}", b));
            }
        var all = new int[StandardArray.Length];
        foreach (var a in three) all[(int)a] = 1;
        list.Add(($"+1 {three[0].Name()}, {three[1].Name()} and {three[2].Name()}", all));
        return list;
    }

    const int MajorBonus = 2, MinorBonus = 1;

    /// <summary>The three abilities the background can raise. Empty if no background is chosen.</summary>
    public static Ability[] BonusAbilities(Character c) =>
        Backgrounds.TryGetValue(c.Background.Trim(), out var three) ? (Ability[])three.Clone() : Array.Empty<Ability>();

    /// <summary>A bonus of +2 to one ability and +1 to another.</summary>
    public static int[] SplitBonus(Ability two, Ability one)
    {
        var b = new int[StandardArray.Length];
        b[(int)two] = MajorBonus;
        b[(int)one] = MinorBonus;
        return b;
    }

    /// <summary>A bonus of +1 to each of the given abilities.</summary>
    public static int[] SpreadBonus(IEnumerable<Ability> abilities)
    {
        var b = new int[StandardArray.Length];
        foreach (var a in abilities) b[(int)a] = MinorBonus;
        return b;
    }

    /// <summary>
    /// Gives the +2 part (amount 2) or the +1 part (amount 1) of a split bonus to another ability.
    /// Picking the ability that holds the other part swaps the two; picking the one that already holds it changes nothing.
    /// A bonus that is not a +2/+1 split is returned unchanged.
    /// </summary>
    public static int[] MoveBonus(int[] bonus, Ability to, int amount)
    {
        var next = (int[])bonus.Clone();
        int major = Array.IndexOf(bonus, MajorBonus), minor = Array.IndexOf(bonus, MinorBonus);
        if (major < 0 || minor < 0) return next;
        bool movingMajor = amount == MajorBonus;
        int moving = movingMajor ? major : minor, other = movingMajor ? minor : major, target = (int)to;
        if (target == moving) return next;
        if (target == other)
        {
            next[other] = bonus[moving];
            next[moving] = bonus[other];
            return next;
        }
        next[target] = bonus[moving];
        next[moving] = 0;
        return next;
    }

    /// <summary>Abilities in suggested order: the class's primary ability, then Constitution, then the rest.</summary>
    static List<Ability> Priority(Character c)
    {
        string text = GameData.FindClass(c.ClassName)?.PrimaryAbility ?? "";
        var order = Abilities.All.Where(a => text.Contains(a.Name()))
            .OrderBy(a => text.IndexOf(a.Name(), StringComparison.Ordinal)).ToList();
        order.AddRange(new[] { Ability.Con, Ability.Dex, Ability.Wis, Ability.Cha, Ability.Int, Ability.Str });
        return order.Distinct().ToList();
    }

    public static int[] Suggested(Character c)
    {
        var scores = new int[StandardArray.Length];
        var order = Priority(c);
        for (int i = 0; i < order.Count; i++) scores[(int)order[i]] = StandardArray[i];
        return scores;
    }

    /// <summary>Changes base and bonus while keeping any level-up increases already in Scores.</summary>
    public static void Apply(Character c, int[] baseScores, int[] bonus)
    {
        for (int i = 0; i < StandardArray.Length; i++)
        {
            int extra = c.BaseScores == null ? 0 : c.Scores[i] - c.BaseScores[i] - (c.BonusScores?[i] ?? 0);
            c.Set((Ability)i, baseScores[i] + bonus[i] + extra);
        }
        c.BaseScores = (int[])baseScores.Clone();
        c.BonusScores = (int[])bonus.Clone();
    }

    /// <summary>Gives an ability a number from the array, swapping with whoever held it.</summary>
    public static void Assign(Character c, Ability ability, int value)
    {
        if (c.BaseScores == null) return;
        var next = (int[])c.BaseScores.Clone();
        int other = Array.IndexOf(next, value);
        if (other < 0) return;
        next[other] = next[(int)ability];
        next[(int)ability] = value;
        Apply(c, next, c.BonusScores ?? new int[StandardArray.Length]);
    }

    /// <summary>Keeps the bonus legal after the background changes.</summary>
    public static void Sync(Character c)
    {
        if (c.BaseScores == null) return;
        if (c.BaseScores.Length != StandardArray.Length) { c.BaseScores = null; return; }
        var options = BonusOptions(c);
        var none = new int[StandardArray.Length];
        var current = c.BonusScores ?? none;
        if (options.Count == 0 ? current.SequenceEqual(none) : options.Any(o => o.Bonus.SequenceEqual(current))) return;
        Apply(c, c.BaseScores, options.Count == 0 ? none : options[0].Bonus);
    }

    // ---- Other ways to build scores

    public const int PointBuyBudget = 27, PointBuyMin = 8, PointBuyMax = 15;
    static readonly int[] PointCosts = { 0, 1, 2, 3, 4, 5, 7, 9 }; // scores 8 to 15

    public static int PointCost(int score) => score < PointBuyMin ? 0 : score > PointBuyMax ? int.MaxValue / 8 : PointCosts[score - PointBuyMin];

    public static int PointsSpent(int[] scores) => scores.Sum(PointCost);

    public static int PointsLeft(Character c) => c.BaseScores == null ? 0 : PointBuyBudget - PointsSpent(c.BaseScores);

    public static bool IsPointBuy(Character c) => c.ScoreMode == "pointbuy" && c.BaseScores != null;

    public static bool IsManual(Character c) => c.ScoreMode == "manual" || (c.BaseScores == null && c.ScoreMode != "array");

    /// <summary>Starts point buy: every score at 8, with the background bonus on top.</summary>
    public static void UsePointBuy(Character c)
    {
        c.ScoreMode = "pointbuy";
        var options = BonusOptions(c);
        c.BaseScores = null;
        Apply(c, Enumerable.Repeat(PointBuyMin, StandardArray.Length).ToArray(),
            options.Count > 0 ? options[0].Bonus : new int[StandardArray.Length]);
    }

    /// <summary>Changes one point buy score. Returns false if it would leave the 8 to 15 range or overspend the 27 points.</summary>
    public static bool SetPointBuy(Character c, Ability a, int value)
    {
        if (!IsPointBuy(c) || value < PointBuyMin || value > PointBuyMax) return false;
        var next = (int[])c.BaseScores!.Clone();
        next[(int)a] = value;
        if (PointsSpent(next) > PointBuyBudget) return false;
        Apply(c, next, c.BonusScores ?? new int[StandardArray.Length]);
        return true;
    }

    /// <summary>The player types the final scores (rolled, or a character built elsewhere). Nothing is checked.</summary>
    public static void UseManual(Character c)
    {
        c.ScoreMode = "manual";
        c.BaseScores = null;
        c.BonusScores = null;
    }

    public static void UseArray(Character c)
    {
        c.ScoreMode = "array";
        var options = BonusOptions(c);
        c.BaseScores = null;
        Apply(c, Suggested(c), options.Count > 0 ? options[0].Bonus : new int[StandardArray.Length]);
    }
}
