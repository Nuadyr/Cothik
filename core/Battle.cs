using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cothik.Core;

public sealed class BattleState
{
    public bool Active { get; set; }
    public int Round { get; set; } = 1;
    public int BaseSpeed { get; set; } = 30;
    public int Moved { get; set; }
    public int Dashes { get; set; }
    public int ActionsUsed { get; set; }
    public int ExtraActions { get; set; }
    public int Attacks { get; set; }
    public bool BonusUsed { get; set; }
    public bool ReactionUsed { get; set; }
    public int SurgeUsed { get; set; }
    public int Exhaustion { get; set; }
    public int TempHp { get; set; }
    public List<string> Conditions { get; set; } = new();
    public List<string> Effects { get; set; } = new();
    /// <summary>Wearing armour without training. Set by the screen, not saved.</summary>
    [JsonIgnore] public bool Untrained { get; set; }

    public bool Has(string name) => Conditions.Contains(name) || Effects.Contains(name);
}

[JsonSerializable(typeof(BattleState))]
internal sealed partial class BattleJson : JsonSerializerContext { }

public static class Battle
{
    public static string Save(BattleState s) => JsonSerializer.Serialize(s, BattleJson.Default.BattleState);

    public static BattleState Load(string json)
    {
        if (string.IsNullOrEmpty(json)) return new();
        try { return JsonSerializer.Deserialize(json, BattleJson.Default.BattleState) ?? new(); }
        catch (JsonException) { return new(); }
    }

    public static readonly Dictionary<string, string> Conditions = new()
    {
        ["Blinded"] = "Your attacks have disadvantage; attacks on you have advantage.",
        ["Charmed"] = "You can't attack the charmer.",
        ["Deafened"] = "You can't hear.",
        ["Frightened"] = "Disadvantage while you see the source. Don't move closer.",
        ["Grappled"] = "Speed 0. Disadvantage attacking anyone but the grappler.",
        ["Incapacitated"] = "No actions or reactions. Concentration ends.",
        ["Invisible"] = "Your attacks have advantage.",
        ["Paralyzed"] = "Can't act or move. You fail STR and DEX saves.",
        ["Petrified"] = "Turned to stone. Can't act or move.",
        ["Poisoned"] = "Disadvantage on attacks and ability checks.",
        ["Prone"] = "Disadvantage on attacks. Standing costs half your speed.",
        ["Restrained"] = "Speed 0. Disadvantage on attacks and DEX saves.",
        ["Stunned"] = "Can't act. You fail STR and DEX saves.",
        ["Unconscious"] = "Can't act or move. You drop what you hold.",
    };

    public static readonly Dictionary<string, string> Effects = new()
    {
        ["Bless"] = "Add 1d4 to attacks and saves.",
        ["Bane"] = "Subtract 1d4 from attacks and saves.",
        ["Haste"] = "Double speed, +2 AC, one limited extra action.",
        ["Slow"] = "Half speed, -2 AC and DEX saves, no reactions.",
        ["Shield of Faith"] = "+2 AC.",
        ["Mage Armor"] = "AC is 13 + DEX modifier if unarmoured.",
        ["Longstrider"] = "+10 ft speed.",
        ["Large Form"] = "Large: +10 ft speed, advantage on Strength checks.",
        ["Faerie Fire"] = "Attacks on you have advantage.",
        ["Hex or Hunter's Mark"] = "Its caster deals extra damage to you.",
        ["Dodging"] = "Attacks on you have disadvantage; advantage on DEX saves.",
        ["Disengaged"] = "Your movement provokes no opportunity attacks.",
    };

    static readonly string[] Stops = { "Incapacitated", "Paralyzed", "Petrified", "Stunned", "Unconscious" };
    static readonly string[] Rooted = { "Grappled", "Paralyzed", "Petrified", "Restrained", "Unconscious" };

    public static bool CanAct(BattleState s) => !Stops.Any(s.Has);

    public static int Speed(BattleState s)
    {
        const int stride = 10, tired = 5;
        if (Rooted.Any(s.Has)) return 0;
        int speed = s.BaseSpeed + (s.Has("Longstrider") ? stride : 0) + (s.Has("Large Form") ? stride : 0) - tired * s.Exhaustion;
        if (s.Has("Haste")) speed *= 2;
        if (s.Has("Slow")) speed /= 2;
        return Math.Max(0, speed);
    }

    public static int MovementLeft(BattleState s) => Math.Max(0, Speed(s) * (1 + s.Dashes) - s.Moved);

    public static int AttacksPerAction(Character c) => c.ClassName switch
    {
        "Fighter" => c.Level >= 20 ? 4 : c.Level >= 11 ? 3 : c.Level >= 5 ? 2 : 1,
        "Barbarian" or "Monk" or "Paladin" or "Ranger" => c.Level >= 5 ? 2 : 1,
        _ => 1,
    };

    /// <summary>What changes the player's own attack roll right now.</summary>
    public static string AttackNote(BattleState s)
    {
        bool down = new[] { "Blinded", "Frightened", "Poisoned", "Prone", "Restrained", "Grappled" }.Any(s.Has) || s.Untrained;
        bool up = s.Has("Invisible");
        var notes = new List<string> { up == down ? "Roll one d20." : up ? "ADVANTAGE: roll two d20, keep the higher." : "DISADVANTAGE: roll two d20, keep the lower." };
        if (s.Has("Bless")) notes.Add("Add 1d4 (Bless).");
        if (s.Has("Bane")) notes.Add("Subtract 1d4 (Bane).");
        if (s.Exhaustion > 0) notes.Add($"Subtract {2 * s.Exhaustion} (exhaustion).");
        return string.Join(" ", notes);
    }

    /// <summary>What changes a saving throw right now. fails = no roll at all.</summary>
    public static string SaveNote(BattleState s, Ability a, out bool fails)
    {
        bool body = a is Ability.Str or Ability.Dex;
        fails = body && new[] { "Stunned", "Paralyzed", "Petrified", "Unconscious" }.Any(s.Has);
        if (fails) return "Automatic fail. Tell the DM, no roll needed.";
        bool dex = a == Ability.Dex;
        bool down = (dex && s.Has("Restrained")) || (body && s.Untrained);
        bool up = dex && (s.Has("Dodging") || s.Has("Haste"));
        var notes = new List<string> { up == down ? "Roll one d20." : up ? "ADVANTAGE: roll two d20, keep the higher." : "DISADVANTAGE: roll two d20, keep the lower." };
        if (s.Has("Bless")) notes.Add("Add 1d4 (Bless).");
        if (s.Has("Bane")) notes.Add("Subtract 1d4 (Bane).");
        if (dex && s.Has("Slow")) notes.Add("Subtract 2 (Slow).");
        if (s.Exhaustion > 0) notes.Add($"Subtract {2 * s.Exhaustion} (exhaustion).");
        return string.Join(" ", notes);
    }

    public static void StartTurn(BattleState s)
    {
        s.Moved = s.Dashes = s.ActionsUsed = s.ExtraActions = s.Attacks = 0;
        s.BonusUsed = s.ReactionUsed = false;
        s.Effects.Remove("Dodging");
        s.Effects.Remove("Disengaged");
    }

    /// <summary>Applies damage and says what the table needs to do next. endsFocus = concentration is lost outright.</summary>
    public static string Damage(Character c, BattleState s, int amount, string? focus, out bool endsFocus)
    {
        endsFocus = false;
        int soak = Math.Min(s.TempHp, amount);
        s.TempHp -= soak;
        int rest = amount - soak, hp = Rules.CurrentHp(c);
        if (hp == 0 && rest > 0) return "Hit at 0 HP: mark one failed death save (two if it was a critical).";
        c.CurrentHp = Math.Max(0, hp - rest);
        if (c.CurrentHp == 0)
        {
            endsFocus = focus != null;
            if (rest - hp >= Rules.MaxHp(c)) return "Massive damage: your character dies. Tell the DM.";
            foreach (var name in new[] { "Unconscious", "Prone" })
                if (!s.Has(name)) s.Conditions.Add(name);
            return "You're down. At the start of each turn, make a death save.";
        }
        return focus == null ? $"{amount} damage taken." : $"Roll a Constitution save, DC {Rules.ConcentrationDc(amount)}, to keep {focus}.";
    }
}
