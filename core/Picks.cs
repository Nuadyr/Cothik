namespace Cothik.Core;

public sealed record PickOption(string Name, string Summary = "");

/// <summary>A choice a class, subclass or feat asks for. AsList shows ticks; otherwise one dropdown per pick.</summary>
public sealed record Pick(string Key, string Label, int Count, IReadOnlyList<PickOption> Options, bool AsList = false);

/// <summary>Class, subclass and feat choices, kept in Character.Sheet. Summaries are our own short reminders.</summary>
public static class Picks
{
    const string Prefix = "pick:";

    public static List<string> Get(Character c, string key) =>
        c.Sheet.GetValueOrDefault(Prefix + key, "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();

    public static string One(Character c, string key) => Get(c, key).FirstOrDefault() ?? "";

    public static void Set(Character c, string key, IEnumerable<string> values)
    {
        var text = string.Join(";", values.Where(v => v.Length > 0).Distinct());
        if (text.Length == 0) c.Sheet.Remove(Prefix + key); else c.Sheet[Prefix + key] = text;
    }

    /// <summary>Class and subclass picks belong to the old class. Feat picks stay with the feat.</summary>
    public static void ClearClass(Character c)
    {
        foreach (var k in c.Sheet.Keys.Where(k => k.StartsWith(Prefix) && !k.StartsWith(Prefix + "mi")).ToList())
            c.Sheet.Remove(k);
    }

    static PickOption[] Of(params (string Name, string Summary)[] items) => items.Select(i => new PickOption(i.Name, i.Summary)).ToArray();

    static readonly PickOption[] DivineOrders = Of(("Protector", "Martial weapons and Heavy armour."), ("Thaumaturge", "One more cantrip. Wisdom added to Arcana and Religion."));
    static readonly PickOption[] PrimalOrders = Of(("Magician", "One more cantrip. Wisdom added to Arcana and Nature."), ("Warden", "Martial weapons and Medium armour."));
    static readonly PickOption[] BlessedStrikes = Of(("Divine Strike", "Extra 1d8 damage on a weapon hit, once per turn."), ("Potent Spellcasting", "Add Wisdom to Cleric cantrip damage."));
    static readonly PickOption[] ElementalFury = Of(("Potent Spellcasting", "Add Wisdom to Druid cantrip damage."), ("Primal Strike", "Extra 1d8 elemental damage on a hit, once per turn."));
    static readonly PickOption[] Prey = Of(("Colossus Slayer", "Extra 1d8 against a wounded creature, once per turn."), ("Horde Breaker", "An extra attack on a second creature nearby, once per turn."));
    static readonly PickOption[] Defences = Of(("Escape the Horde", "Opportunity Attacks against you have Disadvantage."), ("Multiattack Defense", "A creature that hits you has Disadvantage on its other attacks this turn."));
    static readonly PickOption[] Lands = Of(("Arid", "Blur, Burning Hands, Fire Bolt and more."), ("Polar", "Fog Cloud, Hold Person, Ray of Frost and more."),
        ("Temperate", "Misty Step, Shocking Grasp, Sleep and more."), ("Tropical", "Acid Splash, Ray of Sickness, Web and more."));
    static readonly PickOption[] FiendResist = new[] { "Acid", "Bludgeoning", "Cold", "Fire", "Lightning", "Necrotic", "Piercing", "Poison", "Psychic", "Radiant", "Slashing", "Thunder" }
        .Select(n => new PickOption(n)).ToArray();

    static readonly (int Level, PickOption Option)[] Invocations = new (int, string, string)[]
    {
        (1, "Armor of Shadows", "Cast Mage Armor on yourself freely."),
        (1, "Eldritch Mind", "Advantage on saves to keep Concentration."),
        (1, "Pact of the Blade", "Conjure or bond a pact weapon that uses Charisma."),
        (1, "Pact of the Chain", "Find Familiar, with special forms."),
        (1, "Pact of the Tome", "A book with extra cantrips and rituals."),
        (2, "Agonizing Blast", "Add Charisma to a damage cantrip."),
        (2, "Devil's Sight", "See in normal and magical darkness."),
        (2, "Eldritch Spear", "Longer range for a damage cantrip."),
        (2, "Fiendish Vigor", "Cast False Life on yourself freely."),
        (2, "Lessons of the First Ones", "Gain an Origin feat."),
        (2, "Mask of Many Faces", "Cast Disguise Self freely."),
        (2, "Misty Visions", "Cast Silent Image freely."),
        (2, "Otherworldly Leap", "Cast Jump on yourself freely."),
        (2, "Repelling Blast", "A damage cantrip pushes the target."),
        (5, "Ascendant Step", "Cast Levitate on yourself freely."),
        (5, "Eldritch Smite", "Spend a Pact slot for extra force damage."),
        (5, "Gaze of Two Minds", "Sense through another creature."),
        (5, "Gift of the Depths", "Breathe underwater and swim."),
        (5, "Investment of the Chain Master", "A stronger familiar."),
        (5, "Master of Myriad Forms", "Cast Alter Self freely."),
        (5, "One with Shadows", "Turn Invisible in dim light or darkness."),
        (5, "Thirsting Blade", "Extra Attack with your pact weapon."),
        (7, "Whispers of the Grave", "Cast Speak with Dead freely."),
        (9, "Gift of the Protectors", "Names in your Tome are saved from dropping to 0."),
        (9, "Lifedrinker", "Extra damage and healing with your pact weapon."),
        (9, "Visions of Distant Realms", "Cast Arcane Eye freely."),
        (12, "Devouring Blade", "A second extra attack with your pact weapon."),
        (15, "Witch Sight", "Truesight."),
    }.Select(i => (i.Item1, new PickOption(i.Item2, i.Item3))).ToArray();

    static readonly PickOption[] Metamagic = Of(
        ("Careful Spell", "Chosen creatures succeed on your spell's save."), ("Distant Spell", "Double the range, or make Touch 30 ft."),
        ("Empowered Spell", "Reroll some damage dice."), ("Extended Spell", "Double the duration."),
        ("Heightened Spell", "One target has Disadvantage on the save."), ("Quickened Spell", "Cast an action spell as a Bonus Action."),
        ("Seeking Spell", "Reroll a missed spell attack."), ("Subtle Spell", "No words or gestures needed."),
        ("Transmuted Spell", "Change the damage type."), ("Twinned Spell", "Raise the slot level for an extra target."));

    public static int InvocationCount(int level) =>
        level >= 18 ? 10 : level >= 15 ? 9 : level >= 12 ? 8 : level >= 9 ? 7 : level >= 7 ? 6 : level >= 5 ? 5 : level >= 2 ? 3 : 1;

    public static int MetamagicCount(int level) => level >= 17 ? 6 : level >= 10 ? 4 : level >= 2 ? 2 : 0;

    static readonly string[] InitiateLists = { "Cleric", "Druid", "Wizard" };

    /// <summary>The spell lists of each Magic Initiate the character has. The bare feat asks which list.</summary>
    static IEnumerable<string> Initiate(Character c)
    {
        foreach (var feat in Features.AllFeatNames(c).Where(f => f.StartsWith("Magic Initiate", StringComparison.OrdinalIgnoreCase)))
        {
            int open = feat.IndexOf('(');
            string list = open > 0 ? feat[(open + 1)..].TrimEnd(')') : One(c, "mi-list");
            if (list.Length > 0) yield return list;
        }
    }

    static PickOption[] SpellsOf(string list, int level) =>
        GameData.SearchSpells(list, level, "").Select(s => new PickOption(s.Name)).OrderBy(o => o.Name).ToArray();

    /// <summary>Everything this character is asked to choose right now.</summary>
    public static List<Pick> For(Character c)
    {
        var list = new List<Pick>();
        int lvl = c.Level;
        string sub = CharacterBuild.Subclass(c);
        void Add(string key, string label, PickOption[] options, int count = 1, bool asList = false) =>
            list.Add(new Pick(key, label, count, options, asList));
        switch (c.ClassName)
        {
            case "Cleric":
                Add("divine-order", "Divine Order", DivineOrders);
                if (lvl >= 7) Add("blessed-strikes", "Blessed Strikes", BlessedStrikes);
                break;
            case "Druid":
                Add("primal-order", "Primal Order", PrimalOrders);
                if (lvl >= 7) Add("elemental-fury", "Elemental Fury", ElementalFury);
                if (sub == "Circle of the Land") Add("land", "Land type (can change on a Long Rest)", Lands);
                break;
            case "Ranger" when sub == "Hunter":
                Add("hunters-prey", "Hunter's Prey", Prey);
                if (lvl >= 7) Add("defensive-tactics", "Defensive Tactics", Defences);
                break;
            case "Warlock":
                Add("invocations", "Eldritch Invocations",
                    Invocations.Where(i => lvl >= i.Level).Select(i => i.Option).ToArray(), InvocationCount(lvl), true);
                if (sub == "Fiend Patron" && lvl >= 10) Add("fiend-resist", "Fiendish Resilience (can change on a rest)", FiendResist);
                break;
            case "Sorcerer" when lvl >= 2:
                Add("metamagic", "Metamagic", Metamagic, MetamagicCount(lvl), true);
                break;
        }
        if (Features.AllFeatNames(c).Any(f => f.Equals("Magic Initiate", StringComparison.OrdinalIgnoreCase)))
            Add("mi-list", "Magic Initiate spell list", InitiateLists.Select(n => new PickOption(n)).ToArray());
        foreach (var spells in Initiate(c).Distinct())
        {
            Add($"mi-cantrips-{spells}", $"Magic Initiate: {spells} cantrips", SpellsOf(spells, 0), 2);
            Add($"mi-spell-{spells}", $"Magic Initiate: {spells} level 1 spell", SpellsOf(spells, 1));
        }
        return list;
    }

    public static int Missing(Character c) => For(c).Sum(p => Math.Max(0, p.Count - Get(c, p.Key).Count));

    static bool Has(Character c, string cls, string key, string value) => c.ClassName == cls && One(c, key) == value;

    public static bool ExtraArmor(Character c, string category) =>
        category == "Heavy" && Has(c, "Cleric", "divine-order", "Protector") ||
        category == "Medium" && Has(c, "Druid", "primal-order", "Warden");

    public static bool MartialTraining(Character c) =>
        Has(c, "Cleric", "divine-order", "Protector") || Has(c, "Druid", "primal-order", "Warden");

    public static int ExtraCantrips(Character c) =>
        Has(c, "Cleric", "divine-order", "Thaumaturge") || Has(c, "Druid", "primal-order", "Magician") ? 1 : 0;

    public static int SkillExtra(Character c, string skill)
    {
        bool applies = skill == "Arcana" && ExtraCantrips(c) > 0 ||
                       skill == "Religion" && Has(c, "Cleric", "divine-order", "Thaumaturge") ||
                       skill == "Nature" && Has(c, "Druid", "primal-order", "Magician");
        return applies ? Math.Max(1, Rules.AbilityBonus(c, Ability.Wis)) : 0;
    }

    public static string? Resistance(Character c) =>
        c.ClassName == "Warlock" && c.Level >= 10 && CharacterBuild.Subclass(c) == "Fiend Patron" && One(c, "fiend-resist") is { Length: > 0 } r ? r : null;

    public static List<string> FeatSpells(Character c) => Initiate(c).Distinct()
        .SelectMany(l => Get(c, $"mi-cantrips-{l}").Concat(Get(c, $"mi-spell-{l}"))).ToList();

    static readonly Dictionary<string, (int Level, string Spells)[]> LandSpellTable = new()
    {
        ["Arid"] = new[] { (3, "Blur,Burning Hands,Fire Bolt"), (5, "Fireball"), (7, "Blight"), (9, "Wall of Stone") },
        ["Polar"] = new[] { (3, "Fog Cloud,Hold Person,Ray of Frost"), (5, "Sleet Storm"), (7, "Ice Storm"), (9, "Cone of Cold") },
        ["Temperate"] = new[] { (3, "Misty Step,Shocking Grasp,Sleep"), (5, "Lightning Bolt"), (7, "Freedom of Movement"), (9, "Tree Stride") },
        ["Tropical"] = new[] { (3, "Acid Splash,Ray of Sickness,Web"), (5, "Stinking Cloud"), (7, "Polymorph"), (9, "Insect Plague") },
    };

    /// <summary>Circle of the Land spells for the chosen land, always prepared.</summary>
    public static List<string> LandSpells(Character c) =>
        c.ClassName == "Druid" && CharacterBuild.Subclass(c) == "Circle of the Land" && LandSpellTable.TryGetValue(One(c, "land"), out var rows)
            ? rows.Where(r => c.Level >= r.Level).SelectMany(r => r.Spells.Split(',')).ToList()
            : new();
}
