namespace Cothik.Core;

/// <summary>2024 Player's Handbook species: traits (summarised) and the choices under each.</summary>
public static class SpeciesData
{
    public sealed record Info(int Speed, string Sizes, string Traits, string ChoiceLabel = "", (string Name, string Gives)[]? Choices = null);

    static (string, string)[] Dragons(params (string Colour, string Damage)[] d) =>
        d.Select(x => (x.Colour, $"{x.Damage} damage for your breath weapon and resistance.")).ToArray();

    public static readonly Dictionary<string, Info> All = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Aasimar"] = new(30, "Medium,Small", "Darkvision 60 ft. Resist necrotic and radiant. Healing Hands. Light cantrip. Celestial Revelation at level 3: pick wings, radiance or shroud each time you use it."),
        ["Dragonborn"] = new(30, "Medium", "Darkvision 60 ft. Breath Weapon. Damage resistance from your ancestry. Draconic Flight at level 5.", "Draconic ancestry",
            Dragons(("Black", "Acid"), ("Blue", "Lightning"), ("Brass", "Fire"), ("Bronze", "Lightning"), ("Copper", "Acid"), ("Gold", "Fire"), ("Green", "Poison"), ("Red", "Fire"), ("Silver", "Cold"), ("White", "Cold"))),
        ["Dwarf"] = new(30, "Medium", "Darkvision 120 ft. Resist poison; advantage against being Poisoned. +1 Hit Point per level. Stonecunning."),
        ["Elf"] = new(30, "Medium", "Darkvision 60 ft. Advantage against being Charmed. Keen Senses. Trance: a 4-hour long rest.", "Elven lineage",
            new[] { ("Drow", "Darkvision 120 ft, Dancing Lights. Faerie Fire at 3, Darkness at 5."),
                    ("High Elf", "Prestidigitation. Detect Magic at 3, Misty Step at 5."),
                    ("Wood Elf", "Speed 35 ft, Druidcraft. Longstrider at 3, Pass without Trace at 5.") }),
        ["Gnome"] = new(30, "Small", "Darkvision 60 ft. Advantage on Intelligence, Wisdom and Charisma saves.", "Gnomish lineage",
            new[] { ("Forest Gnome", "Minor Illusion and Speak with Animals."), ("Rock Gnome", "Mending, Prestidigitation and tiny clockwork devices.") }),
        ["Goliath"] = new(35, "Medium", "Speed 35 ft. Powerful Build. Large Form at level 5.", "Giant ancestry",
            new[] { ("Cloud's Jaunt", "Bonus action: teleport 30 ft."), ("Fire's Burn", "Extra 1d10 fire damage on a hit."), ("Frost's Chill", "Extra 1d6 cold damage and slow the target."),
                    ("Hill's Tumble", "Knock a target Prone on a hit."), ("Stone's Endurance", "Reaction: reduce damage by 1d12 + CON."), ("Storm's Thunder", "Reaction: 1d8 thunder back at an attacker.") }),
        ["Halfling"] = new(30, "Small", "Brave. Halfling Nimbleness. Luck: reroll a 1 on a d20 test. Naturally Stealthy."),
        ["Human"] = new(30, "Medium,Small", "Heroic Inspiration after a long rest. One extra skill. One extra Origin feat."),
        ["Orc"] = new(30, "Medium", "Darkvision 120 ft. Adrenaline Rush. Relentless Endurance: drop to 1 HP instead of 0 once per long rest."),
        ["Tiefling"] = new(30, "Medium,Small", "Darkvision 60 ft. Thaumaturgy cantrip.", "Fiendish legacy",
            new[] { ("Abyssal", "Resist poison, Poison Spray. Ray of Sickness at 3, Hold Person at 5."),
                    ("Chthonic", "Resist necrotic, Chill Touch. False Life at 3, Ray of Enfeeblement at 5."),
                    ("Infernal", "Resist fire, Fire Bolt. Hellish Rebuke at 3, Darkness at 5.") }),
    };

    public static readonly string[] OriginFeats = { "Alert", "Crafter", "Healer", "Lucky", "Magic Initiate", "Musician", "Savage Attacker", "Skilled", "Tavern Brawler", "Tough" };
    static readonly string[] KeenSenses = { "Insight", "Perception", "Survival" };

    public static Info? Find(Character c) => All.GetValueOrDefault(c.Species.Trim());

    public static string Choice(Character c) => c.Sheet.GetValueOrDefault("sp_choice", "");

    public static int Speed(Character c) => Choice(c) == "Wood Elf" && c.Species == "Elf" ? 35 : Find(c)?.Speed ?? 30;

    public static string[] SkillOptions(Character c) =>
        c.Species == "Elf" ? KeenSenses : c.Species == "Human" ? Rules.Skills.Select(s => s.Name).ToArray() : Array.Empty<string>();
}
