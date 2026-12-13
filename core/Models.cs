using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Cothik.Core;

public enum Ability { Str, Dex, Con, Int, Wis, Cha }

public static class Abilities
{
    public static readonly Ability[] All = { Ability.Str, Ability.Dex, Ability.Con, Ability.Int, Ability.Wis, Ability.Cha };

    public static string Name(this Ability a) => a switch
    {
        Ability.Str => "Strength",
        Ability.Dex => "Dexterity",
        Ability.Con => "Constitution",
        Ability.Int => "Intelligence",
        Ability.Wis => "Wisdom",
        _ => "Charisma",
    };

    public static string Short(this Ability a) => a switch
    {
        Ability.Str => "STR",
        Ability.Dex => "DEX",
        Ability.Con => "CON",
        Ability.Int => "INT",
        Ability.Wis => "WIS",
        _ => "CHA",
    };

    public static Ability? FromName(string? s)
    {
        if (s == null) return null;
        var t = s.Trim();
        foreach (var a in All)
        {
            if (string.Equals(a.Name(), t, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a.Short(), t, StringComparison.OrdinalIgnoreCase))
                return a;
        }
        return null;
    }
}

public sealed class Weapon
{
    public string Name { get; set; } = "";
    /// <summary>Dice the player rolls on a hit, typed by the player (e.g. "1d8"). The app never rolls it.</summary>
    public string DamageDice { get; set; } = "";
    public bool UsesDex { get; set; }
    public bool Proficient { get; set; } = true;
}

public sealed class Character
{
    public string Name { get; set; } = "";
    public string Species { get; set; } = "";
    public string Background { get; set; } = "";
    public string ClassName { get; set; } = "Fighter";
    public int Level { get; set; } = 1;
    /// <summary>STR, DEX, CON, INT, WIS, CHA.</summary>
    public int[] Scores { get; set; } = { 10, 10, 10, 10, 10, 10 };
    public List<string> SkillProficiencies { get; set; } = new();
    /// <summary>HP the player rolled with a physical die for levels 2 and up (empty = use the fixed value).</summary>
    public List<int> HpRolls { get; set; } = new();
    /// <summary>null means "not set yet" (a new character starts at full HP). 0 is a real value.</summary>
    public int? CurrentHp { get; set; }
    public List<Weapon> Weapons { get; set; } = new();
    /// <summary>Which starting equipment option the player took: "A", "B", "C". Empty = not chosen yet (treated as "A").</summary>
    public string StartingKit { get; set; } = "";
    /// <summary>Experience points. Level follows from them, or the player levels up by milestone.</summary>
    public int Xp { get; set; }
    public string Subclass { get; set; } = "";
    /// <summary>Standard array assignment and background bonus. Null = not built with them.</summary>
    public int[]? BaseScores { get; set; }
    public int[]? BonusScores { get; set; }
    /// <summary>Every other character sheet field, by key.</summary>
    public Dictionary<string, string> Sheet { get; set; } = new();
    /// <summary>Feats taken instead of an Ability Score Improvement, as typed by the player.</summary>
    public List<string> Feats { get; set; } = new();
    public string Notes { get; set; } = "";

    public int Get(Ability a) => Scores[(int)a];
    public void Set(Ability a, int v) => Scores[(int)a] = Math.Clamp(v, 1, 30);
}

public sealed class ClassInfo
{
    public string Name { get; set; } = "";
    public int HitDie { get; set; }
    public string PrimaryAbility { get; set; } = "";
    public List<string> SavingThrows { get; set; } = new();
    public int SkillChoices { get; set; }
    /// <summary>null means "any skill" (Bard).</summary>
    public List<string>? SkillOptions { get; set; }
    public string WeaponProficiencies { get; set; } = "";
    public string ArmorTraining { get; set; } = "";
    public string ToolProficiencies { get; set; } = "";
    public List<string> StartingEquipment { get; set; } = new();
    public string? SpellcastingAbility { get; set; }
    public int TraitsPage { get; set; }
    /// <summary>Levels that grant an Ability Score Improvement. Null/empty = the standard 4, 8, 12, 16, 19.</summary>
    public List<int>? AsiLevels { get; set; }
    /// <summary>Level at which the class picks a subclass (0 = unknown, treated as 3).</summary>
    public int SubclassLevel { get; set; }
    /// <summary>Optional: subclass names for a dropdown. Empty = the player types it.</summary>
    public List<string>? Subclasses { get; set; }
    /// <summary>Optional: short feature names by level. Empty = the level-up guide skips its "new features" page.</summary>
    public List<ClassFeature>? Features { get; set; }
}

public sealed class ClassFeature
{
    public int Level { get; set; }
    public string Name { get; set; } = "";
    /// <summary>One short plain line (written by us, not copied from the book).</summary>
    public string Summary { get; set; } = "";
    public int Page { get; set; }
}

public sealed class SpellInfo
{
    public string Name { get; set; } = "";
    public bool NameUncertain { get; set; }
    public int Level { get; set; }
    public string School { get; set; } = "";
    public List<string> Classes { get; set; } = new();
    public string CastingTime { get; set; } = "";
    public string Range { get; set; } = "";
    public string Components { get; set; } = "";
    public bool Concentration { get; set; }
    public bool Ritual { get; set; }
    public string Duration { get; set; } = "";
    public string? SpellAttack { get; set; }
    public string? Save { get; set; }
    public string? Damage { get; set; }
    public int Page { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true)]
[JsonSerializable(typeof(List<ClassInfo>))]
[JsonSerializable(typeof(List<SpellInfo>))]
[JsonSerializable(typeof(Character))]
internal sealed partial class CothikJson : JsonSerializerContext
{
}

public static class CharacterStore
{
    public static string ToJson(Character c) => JsonSerializer.Serialize(c, CothikJson.Default.Character);

    /// <summary>Parses a saved character. Missing fields keep their defaults; unreadable text returns null.</summary>
    public static Character? FromJson(string json)
    {
        try
        {
            var c = JsonSerializer.Deserialize(json, CothikJson.Default.Character);
            return c == null ? null : Normalize(c);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static Character Normalize(Character c)
    {
        var scores = new[] { 10, 10, 10, 10, 10, 10 };
        if (c.Scores != null)
            for (int i = 0; i < 6 && i < c.Scores.Length; i++) scores[i] = Math.Clamp(c.Scores[i], 1, 30);
        c.Scores = scores;
        c.Level = Math.Clamp(c.Level, 1, 20);
        c.Name ??= "";
        c.Species ??= "";
        c.Background ??= "";
        c.Notes ??= "";
        if (string.IsNullOrWhiteSpace(c.ClassName)) c.ClassName = "Fighter";
        c.SkillProficiencies ??= new List<string>();
        c.HpRolls ??= new List<int>();
        c.Weapons ??= new List<Weapon>();
        c.StartingKit ??= "";
        c.Subclass ??= "";
        c.Sheet ??= new();
        c.Feats ??= new List<string>();
        c.Xp = Math.Max(0, c.Xp);
        // A level set directly (older saves, the level stepper) never leaves XP below that level's threshold.
        c.Xp = Math.Max(c.Xp, Rules.XpForLevel[c.Level - 1]);
        return c;
    }
}

public static class GameData
{
    static readonly Lazy<List<ClassInfo>> _classes = new(() => Load("classes.json", CothikJson.Default.ListClassInfo));
    static readonly Lazy<List<SpellInfo>> _spells = new(() => Load("spells.json", CothikJson.Default.ListSpellInfo));

    public static IReadOnlyList<ClassInfo> Classes => _classes.Value;
    public static IReadOnlyList<SpellInfo> Spells => _spells.Value;

    static List<T> Load<T>(string resource, JsonTypeInfo<List<T>> info)
    {
        var asm = typeof(GameData).Assembly;
        using var s = asm.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("Missing embedded data file: " + resource);
        return JsonSerializer.Deserialize(s, info)
            ?? throw new InvalidOperationException("Empty data file: " + resource);
    }

    public static ClassInfo? FindClass(string? name) =>
        Classes.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));

    public static SpellInfo? FindSpell(string name) =>
        Spells.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Filter by class (optional), level (optional) and a case-insensitive name fragment.</summary>
    public static List<SpellInfo> SearchSpells(string? cls, int? level, string? query)
    {
        var q = (query ?? "").Trim().ToLowerInvariant();
        var hasClass = !string.IsNullOrEmpty(cls) && cls != "All";
        return Spells
            .Where(s => !hasClass || s.Classes.Any(x => string.Equals(x, cls, StringComparison.OrdinalIgnoreCase)))
            .Where(s => level == null || s.Level == level)
            .Where(s => q.Length == 0 || s.Name.ToLowerInvariant().Contains(q))
            .ToList();
    }
}
