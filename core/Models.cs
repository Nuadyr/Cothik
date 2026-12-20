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
    /// <summary>Magic bonus (+1, +2, +3) added to the attack roll and the damage roll.</summary>
    public int MagicBonus { get; set; }
    /// <summary>Held in two hands, so a Versatile weapon uses its larger damage die.</summary>
    public bool TwoHanded { get; set; }
}

/// <summary>One line in the pack: name, how many, and whether it is attuned.</summary>
public sealed class InventoryItem
{
    public string Name { get; set; } = "";
    public int Qty { get; set; } = 1;
    public bool Attuned { get; set; }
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
    /// <summary>Feats taken instead of an Ability Score Improvement, as typed by the player.</summary>
    public List<string> Feats { get; set; } = new();
    public string Notes { get; set; } = "";

    // ---- Combat state
    public int TempHp { get; set; }
    public int DeathSuccesses { get; set; }
    public int DeathFailures { get; set; }
    /// <summary>Stable at 0 HP after three death save successes.</summary>
    public bool Stable { get; set; }
    public List<string> Conditions { get; set; } = new();
    /// <summary>Exhaustion level 0-6. Each level costs 2 on every D20 Test and 5 ft of Speed.</summary>
    public int Exhaustion { get; set; }
    public bool HeroicInspiration { get; set; }
    /// <summary>Name of the spell being concentrated on ("" = none).</summary>
    public string Concentrating { get; set; } = "";
    public int HitDiceSpent { get; set; }

    // ---- Gear
    public string Armor { get; set; } = "";
    public bool Shield { get; set; }
    /// <summary>Extra AC from magic items and spells the player adds by hand.</summary>
    public int AcBonus { get; set; }
    public int SpeedBonus { get; set; }
    public int Cp { get; set; }
    public int Sp { get; set; }
    public int Ep { get; set; }
    public int Gp { get; set; }
    public int Pp { get; set; }
    public List<InventoryItem> Inventory { get; set; } = new();

    // ---- Training and choices
    public List<string> Languages { get; set; } = new();
    public List<string> ToolProficiencies { get; set; } = new();
    /// <summary>Skills with Expertise (double proficiency).</summary>
    public List<string> Expertise { get; set; } = new();
    /// <summary>Skills granted by a species, feat or subclass pick (the class and background ones are kept elsewhere).</summary>
    public List<string> ExtraSkills { get; set; } = new();
    /// <summary>Saving throws made proficient by a feat (Resilient).</summary>
    public List<string> ExtraSaves { get; set; } = new();
    /// <summary>Lineage, ancestry or legacy chosen for the species.</summary>
    public string SpeciesChoice { get; set; } = "";
    /// <summary>Fighting Style feat names, separated by ";" (a Champion of level 7 has two).</summary>
    public string FightingStyle { get; set; } = "";
    /// <summary>The extra Origin feat a Human picks with Versatile.</summary>
    public string SpeciesFeat { get; set; } = "";
    /// <summary>Weapon kinds the character has Weapon Mastery with.</summary>
    public List<string> WeaponMasteries { get; set; } = new();

    // ---- Resources and spells
    /// <summary>How many uses of each limited-use feature are spent (key = resource id).</summary>
    public Dictionary<string, int> ResourceUsed { get; set; } = new();
    /// <summary>Free-form sheet values keyed by name (choices, training flags, use counters, death saves).</summary>
    public Dictionary<string, string> Sheet { get; set; } = new();
    /// <summary>Spell slots spent, one entry per spell level 1-9.</summary>
    public int[] SlotsUsed { get; set; } = new int[9];
    public List<string> PreparedSpells { get; set; } = new();
    public List<string> KnownCantrips { get; set; } = new();

    // ---- Scores
    /// <summary>"array" (standard array), "pointbuy" or "manual". Empty = array.</summary>
    public string ScoreMode { get; set; } = "";
    /// <summary>Scores that an item sets at least this high (Gauntlets of Ogre Power). 0 = none.</summary>
    public int[] ItemScores { get; set; } = new int[6];

    /// <summary>The working score: the stored score, or the item-set score if that is higher.</summary>
    public int Get(Ability a) => Math.Max(Scores[(int)a], ItemScores != null && ItemScores.Length > (int)a ? ItemScores[(int)a] : 0);
    /// <summary>The score before any item, which is what level-ups and the score builder change.</summary>
    public int Raw(Ability a) => Scores[(int)a];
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
    /// <summary>Features by subclass name. Only subclasses from a source we can check are listed.</summary>
    public Dictionary<string, List<ClassFeature>>? SubclassFeatures { get; set; }
    /// <summary>Subclasses whose features were written from memory of the rules and still need checking against the book.</summary>
    public List<string>? UnverifiedSubclasses { get; set; }
    /// <summary>Limited-use features of a subclass, by subclass name.</summary>
    public Dictionary<string, List<SubclassResource>>? SubclassResources { get; set; }
}

public sealed class SubclassResource
{
    public string Name { get; set; } = "";
    public int FromLevel { get; set; }
    /// <summary>A number, "pb", "wis", "cha", "level+1", or "steps:3=4,7=5" (value from each level on).</summary>
    public string Uses { get; set; } = "1";
    public string Refresh { get; set; } = "long";
    public string Note { get; set; } = "";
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
    /// <summary>Healing dice, e.g. "2d8 + spellcasting modifier". Only spells whose text we could check have it.</summary>
    public string? Healing { get; set; }
    /// <summary>How a higher slot changes the spell, e.g. "+1d6 for each slot level above 3".</summary>
    public string? Upcast { get; set; }
    /// <summary>Damaging cantrips get an extra die at character levels 5, 11 and 17.</summary>
    public bool CantripScaling { get; set; }
    /// <summary>Eldritch Blast: extra beams at levels 5, 11 and 17 instead of extra dice.</summary>
    public bool Beams { get; set; }
}

public sealed class LevelRow
{
    public int Cantrips { get; set; }
    public int Prepared { get; set; }
    /// <summary>Slots for spell levels 1 to 9.</summary>
    public int[] Slots { get; set; } = new int[9];
    /// <summary>Class numbers for this level: Rage uses, Martial Arts die, Sneak Attack dice and so on.</summary>
    public Dictionary<string, int> Extra { get; set; } = new();
}

public sealed class WeaponData
{
    public string Name { get; set; } = "";
    public bool Martial { get; set; }
    public bool Ranged { get; set; }
    public string Dice { get; set; } = "";
    public string DamageType { get; set; } = "";
    public List<string> Properties { get; set; } = new();
    public string Mastery { get; set; } = "";
    public string? VersatileDice { get; set; }
    public int? Range { get; set; }
    public int? LongRange { get; set; }
    public int? ThrowRange { get; set; }
    public int? ThrowLongRange { get; set; }

    public bool Has(string property) => Properties.Any(p => string.Equals(p, property, StringComparison.OrdinalIgnoreCase));
}

public sealed class ArmorData
{
    public string Name { get; set; } = "";
    /// <summary>Light, Medium, Heavy or Shield.</summary>
    public string Category { get; set; } = "";
    public int BaseAc { get; set; }
    public bool DexBonus { get; set; }
    public int? MaxDexBonus { get; set; }
    public int StrengthMinimum { get; set; }
    public bool StealthDisadvantage { get; set; }
}

public sealed class EquipmentData
{
    public List<WeaponData> Weapons { get; set; } = new();
    public List<ArmorData> Armor { get; set; } = new();
    public List<string> Tools { get; set; } = new();
    public List<string> StandardLanguages { get; set; } = new();
    public List<string> RareLanguages { get; set; } = new();
}

/// <summary>A limited-use feature: how many uses and when they return. Uses is a number or "pb" (proficiency bonus).</summary>
public sealed class ResourceDef
{
    public string Name { get; set; } = "";
    public string Uses { get; set; } = "1";
    /// <summary>"long", "short" or "short1" (one use on a Short Rest, all on a Long Rest).</summary>
    public string Refresh { get; set; } = "long";
}

public sealed class SpeciesEffects
{
    public int HpPerLevel { get; set; }
    public List<string>? Resistances { get; set; }
    public List<string>? SkillOptions { get; set; }
    public int AnySkills { get; set; }
    public bool OriginFeat { get; set; }
    public bool HeroicInspirationOnLongRest { get; set; }
}

public sealed class SpeciesChoice
{
    public string Label { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public Dictionary<string, string>? Resistance { get; set; }
    public Dictionary<string, int>? Speed { get; set; }
    public Dictionary<string, int>? Darkvision { get; set; }
}

public sealed class SpeciesInfo
{
    public string Name { get; set; } = "";
    public string Size { get; set; } = "";
    public int Speed { get; set; } = 30;
    public int? Darkvision { get; set; }
    public List<string> Traits { get; set; } = new();
    public int Page { get; set; }
    public SpeciesEffects Effects { get; set; } = new();
    public SpeciesChoice? Choice { get; set; }
    public List<ResourceDef> Resources { get; set; } = new();
}

public sealed class FeatEffects
{
    public bool InitiativePb { get; set; }
    public int HpPerLevel { get; set; }
    public int Speed { get; set; }
    public int RangedAttack { get; set; }
    public int AcWithArmor { get; set; }
    public int OneHandDamage { get; set; }
    public int ThrownDamage { get; set; }
    public int ExtraSkills { get; set; }
    public bool SaveChoice { get; set; }
    /// <summary>+1 to one ability of the player's choice (the feat says which are allowed).</summary>
    public bool AsiAny { get; set; }
    public int AsiPoints { get; set; }
    public string? Tip { get; set; }
    public List<ResourceDef>? Resources { get; set; }
}

public sealed class FeatInfo
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string? Prerequisite { get; set; }
    public int Page { get; set; }
    public FeatEffects Effects { get; set; } = new();
}

public sealed class BackgroundInfo
{
    public string Name { get; set; } = "";
    public List<string> AbilityScores { get; set; } = new();
    public string Feat { get; set; } = "";
    public List<string> SkillProficiencies { get; set; } = new();
    /// <summary>Either a tool name or an object like {"choose_one_of": "Gaming Set"}.</summary>
    public System.Text.Json.JsonElement ToolProficiency { get; set; }
    public List<string> EquipmentA { get; set; } = new();
    public int GoldA { get; set; }
    public int GoldB { get; set; }
    public int Page { get; set; }

    /// <summary>The tool as text: "Thieves' Tools", or "A Gaming Set of your choice".</summary>
    public string ToolText()
    {
        var t = ToolProficiency;
        if (t.ValueKind == System.Text.Json.JsonValueKind.String) return t.GetString() ?? "";
        if (t.ValueKind == System.Text.Json.JsonValueKind.Object && t.TryGetProperty("choose_one_of", out var o))
            return "One " + o.GetString() + " of your choice";
        return "";
    }

    /// <summary>The tool to tick automatically, or "" when the player chooses one.</summary>
    public string FixedTool()
    {
        var t = ToolProficiency;
        return t.ValueKind == System.Text.Json.JsonValueKind.String ? t.GetString() ?? "" : "";
    }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true,
    WriteIndented = true)]
[JsonSerializable(typeof(List<ClassInfo>))]
[JsonSerializable(typeof(List<SpellInfo>))]
[JsonSerializable(typeof(List<SpeciesInfo>))]
[JsonSerializable(typeof(List<FeatInfo>))]
[JsonSerializable(typeof(List<BackgroundInfo>))]
[JsonSerializable(typeof(EquipmentData))]
[JsonSerializable(typeof(Dictionary<string, List<LevelRow>>))]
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
        c.Feats ??= new List<string>();
        c.Conditions ??= new List<string>();
        c.Inventory ??= new List<InventoryItem>();
        c.Languages ??= new List<string>();
        c.ToolProficiencies ??= new List<string>();
        c.Expertise ??= new List<string>();
        c.ExtraSkills ??= new List<string>();
        c.ExtraSaves ??= new List<string>();
        c.WeaponMasteries ??= new List<string>();
        c.PreparedSpells ??= new List<string>();
        c.KnownCantrips ??= new List<string>();
        c.ResourceUsed ??= new Dictionary<string, int>();
        c.Sheet ??= new Dictionary<string, string>();
        c.Armor ??= "";
        c.SpeciesChoice ??= "";
        c.FightingStyle ??= "";
        c.SpeciesFeat ??= "";
        c.Concentrating ??= "";
        c.ScoreMode ??= "";
        var slots = new int[9];
        if (c.SlotsUsed != null) for (int i = 0; i < 9 && i < c.SlotsUsed.Length; i++) slots[i] = Math.Max(0, c.SlotsUsed[i]);
        c.SlotsUsed = slots;
        var items = new int[6];
        if (c.ItemScores != null) for (int i = 0; i < 6 && i < c.ItemScores.Length; i++) items[i] = Math.Clamp(c.ItemScores[i], 0, 30);
        c.ItemScores = items;
        c.TempHp = Math.Max(0, c.TempHp);
        c.DeathSuccesses = Math.Clamp(c.DeathSuccesses, 0, 3);
        c.DeathFailures = Math.Clamp(c.DeathFailures, 0, 3);
        c.Exhaustion = Math.Clamp(c.Exhaustion, 0, 6);
        c.HitDiceSpent = Math.Clamp(c.HitDiceSpent, 0, c.Level);
        c.Cp = Math.Max(0, c.Cp);
        c.Sp = Math.Max(0, c.Sp);
        c.Ep = Math.Max(0, c.Ep);
        c.Gp = Math.Max(0, c.Gp);
        c.Pp = Math.Max(0, c.Pp);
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

    static readonly Lazy<List<SpeciesInfo>> _species = new(() => Load("species.json", CothikJson.Default.ListSpeciesInfo));
    static readonly Lazy<List<FeatInfo>> _feats = new(() => Load("feats.json", CothikJson.Default.ListFeatInfo));
    static readonly Lazy<List<BackgroundInfo>> _backgrounds = new(() => Load("backgrounds.json", CothikJson.Default.ListBackgroundInfo));
    static readonly Lazy<EquipmentData> _equipment = new(() => Load("equipment.json", CothikJson.Default.EquipmentData));
    static readonly Lazy<Dictionary<string, List<LevelRow>>> _progression =
        new(() => Load("progression.json", CothikJson.Default.DictionaryStringListLevelRow));

    public static IReadOnlyList<ClassInfo> Classes => _classes.Value;
    public static IReadOnlyList<SpellInfo> Spells => _spells.Value;
    public static IReadOnlyList<SpeciesInfo> SpeciesList => _species.Value;
    public static IReadOnlyList<FeatInfo> Feats => _feats.Value;
    public static IReadOnlyList<BackgroundInfo> BackgroundList => _backgrounds.Value;
    public static EquipmentData Equipment => _equipment.Value;
    public static IReadOnlyDictionary<string, List<LevelRow>> Progression => _progression.Value;

    static T Load<T>(string resource, JsonTypeInfo<T> info)
    {
        var asm = typeof(GameData).Assembly;
        using var s = asm.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException("Missing embedded data file: " + resource);
        return JsonSerializer.Deserialize(s, info)
            ?? throw new InvalidOperationException("Empty data file: " + resource);
    }

    public static SpeciesInfo? FindSpecies(string? name) =>
        SpeciesList.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    public static BackgroundInfo? FindBackground(string? name) =>
        BackgroundList.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Finds a feat by name. "Magic Initiate (Cleric)" finds "Magic Initiate"; "Resilient (Wisdom)" finds "Resilient".</summary>
    public static FeatInfo? FindFeat(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var t = name.Trim();
        var exact = Feats.FirstOrDefault(x => string.Equals(x.Name, t, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact;
        int paren = t.IndexOf('(');
        return paren > 0 ? Feats.FirstOrDefault(x => string.Equals(x.Name, t[..paren].Trim(), StringComparison.OrdinalIgnoreCase)) : null;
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
