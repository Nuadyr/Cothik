using System.Text.RegularExpressions;

namespace Cothik.Core;

/// <summary>Armour, Armor Class, Speed, weapons and what the character carries.</summary>
public static class Gear
{
    static string S(int n) => Rules.Signed(n);

    public static ArmorData? FindArmor(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null
        : GameData.Equipment.Armor.FirstOrDefault(a => a.Category != "Shield" && string.Equals(a.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    public static ArmorData? ShieldData => GameData.Equipment.Armor.FirstOrDefault(a => a.Category == "Shield");

    public static WeaponData? FindWeaponData(string? name) =>
        GameData.Equipment.Weapons.FirstOrDefault(w => string.Equals(w.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IEnumerable<string> BodyArmorNames => GameData.Equipment.Armor.Where(a => a.Category != "Shield").Select(a => a.Name);

    // ---- Armor Class

    /// <summary>Armor Class and the sum behind it, for example "Chain Mail 16 + Shield 2".</summary>
    public static (int Ac, string How) ArmorClass(Character c)
    {
        var armor = FindArmor(c.Armor);
        int dex = Rules.AbilityBonus(c, Ability.Dex);
        int ac;
        var parts = new List<string>();

        if (armor != null)
        {
            int d = armor.DexBonus ? (armor.MaxDexBonus.HasValue ? Math.Min(dex, armor.MaxDexBonus.Value) : dex) : 0;
            ac = armor.BaseAc + d;
            parts.Add($"{armor.Name} {armor.BaseAc}");
            if (armor.DexBonus && d != 0) parts.Add($"Dex {S(d)}");
        }
        else
        {
            ac = 10 + dex;
            string how = $"10, Dex {S(dex)}";
            // Unarmoured Defense options. The best one counts.
            var alts = new List<(int Ac, string How)>();
            if (c.ClassName == "Barbarian")
                alts.Add((10 + dex + Rules.AbilityBonus(c, Ability.Con), $"10, Dex {S(dex)}, Con {S(Rules.AbilityBonus(c, Ability.Con))}"));
            if (c.ClassName == "Monk" && !c.Shield)
                alts.Add((10 + dex + Rules.AbilityBonus(c, Ability.Wis), $"10, Dex {S(dex)}, Wis {S(Rules.AbilityBonus(c, Ability.Wis))}"));
            if (c.ClassName == "Bard" && !c.Shield && Features.HasSubclassFeature(c, "Dazzling Footwork"))
                alts.Add((10 + dex + Rules.AbilityBonus(c, Ability.Cha), $"10, Dex {S(dex)}, Cha {S(Rules.AbilityBonus(c, Ability.Cha))}"));
            if (c.ClassName == "Sorcerer" && Features.HasSubclassFeature(c, "Draconic Resilience"))
                alts.Add((10 + dex + Rules.AbilityBonus(c, Ability.Cha), $"10, Dex {S(dex)}, Cha {S(Rules.AbilityBonus(c, Ability.Cha))}"));
            foreach (var a in alts) if (a.Ac > ac) { ac = a.Ac; how = a.How; }
            parts.Add(how);
        }

        var shield = ShieldData;
        if (c.Shield && shield != null)
        {
            ac += shield.BaseAc;
            parts.Add($"Shield {shield.BaseAc}");
        }
        int style = armor != null ? Features.FeatSum(c, e => e.AcWithArmor) : 0;
        if (style > 0) { ac += style; parts.Add($"Defense {S(style)}"); }
        if (c.AcBonus != 0) { ac += c.AcBonus; parts.Add($"Other {S(c.AcBonus)}"); }
        return (ac, string.Join(", ", parts));
    }

    /// <summary>Is the character trained with this armour (or a shield)? Based on the class list.</summary>
    public static bool ArmorTrained(Character c, ArmorData a)
    {
        var text = Features.Class(c)?.ArmorTraining ?? "";
        string word = a.Category == "Shield" ? "Shield" : a.Category;
        return text.Contains(word, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Plain warnings about the worn armour and shield. Empty when all is well.</summary>
    public static List<string> ArmorWarnings(Character c)
    {
        var list = new List<string>();
        var armor = FindArmor(c.Armor);
        if (armor != null)
        {
            if (!ArmorTrained(c, armor))
                list.Add("You are not trained with this armour: disadvantage on D20 Tests with Strength or Dexterity, and you can't cast spells in it.");
            if (armor.StealthDisadvantage) list.Add("This armour gives disadvantage on Dexterity (Stealth) checks.");
            if (armor.StrengthMinimum > c.Get(Ability.Str))
                list.Add($"This armour needs Strength {armor.StrengthMinimum}. Below that your Speed drops by 10 ft.");
        }
        var shield = ShieldData;
        if (c.Shield && shield != null && !ArmorTrained(c, shield))
            list.Add("You are not trained with Shields: disadvantage on D20 Tests with Strength or Dexterity, and you can't cast spells.");
        return list;
    }

    // ---- Speed

    public static int Speed(Character c)
    {
        var sp = Features.Species(c);
        int speed = sp?.Speed ?? 30;
        if (sp?.Choice?.Speed != null && sp.Choice.Speed.TryGetValue(c.SpeciesChoice ?? "", out var s)) speed = s;
        var armor = FindArmor(c.Armor);
        bool heavy = armor?.Category == "Heavy";
        bool unarmoured = armor == null && !c.Shield;
        if (c.ClassName == "Barbarian" && c.Level >= 5 && !heavy) speed += 10;
        if (c.ClassName == "Ranger" && c.Level >= 6 && !heavy) speed += 10;
        if (c.ClassName == "Monk" && unarmoured) speed += Features.Attribute(c, "unarmored_movement_bonus");
        speed += Features.FeatSum(c, e => e.Speed);
        speed += c.SpeedBonus;
        if (armor != null && armor.StrengthMinimum > c.Get(Ability.Str)) speed -= 10;
        speed -= 5 * c.Exhaustion;
        if (Conditions.ZeroesSpeed(c)) return 0;
        return Math.Max(0, speed);
    }

    // ---- Weapons

    static readonly Regex DiceText = new(@"^(\d+)d(\d+)$", RegexOptions.Compiled);

    /// <summary>Are Unarmed Strikes and Monk weapons (Simple melee, or Martial melee with Light) what this attack uses?</summary>
    public static bool IsMonkAttack(Weapon w)
    {
        if (string.Equals(w.Name, "Unarmed Strike", StringComparison.OrdinalIgnoreCase)) return true;
        var d = FindWeaponData(w.Name);
        return d != null && !d.Ranged && (!d.Martial || d.Has("Light"));
    }

    /// <summary>Martial Arts needs no armour and no shield.</summary>
    public static bool MartialArtsActive(Character c) =>
        c.ClassName == "Monk" && FindArmor(c.Armor) == null && !c.Shield;

    /// <summary>The ability this attack uses. A Monk can use the better of Strength and Dexterity for Monk attacks.</summary>
    public static Ability AttackAbility(Character c, Weapon w)
    {
        if (MartialArtsActive(c) && IsMonkAttack(w))
            return Rules.AbilityBonus(c, Ability.Dex) >= Rules.AbilityBonus(c, Ability.Str) ? Ability.Dex : Ability.Str;
        return w.UsesDex ? Ability.Dex : Ability.Str;
    }

    /// <summary>Damage dice for an attack: the versatile die in two hands, or the Martial Arts die when it is bigger.</summary>
    public static string DamageDice(Character c, Weapon w)
    {
        string dice = (w.DamageDice ?? "").Trim();
        var data = FindWeaponData(w.Name);
        if (w.TwoHanded && data?.VersatileDice != null) dice = data.VersatileDice;
        int martial = MartialArtsActive(c) ? Features.MartialArtsDie(c) : 0;
        if (martial > 0 && IsMonkAttack(w))
        {
            if (dice == "1" || dice.Length == 0) return $"1d{martial}";
            var m = DiceText.Match(dice);
            if (m.Success && int.Parse(m.Groups[1].Value) == 1 && int.Parse(m.Groups[2].Value) < martial) return $"1d{martial}";
        }
        return dice;
    }

    public static int DamageBonus(Character c, Weapon w) =>
        Rules.AbilityBonus(c, AttackAbility(c, w)) + w.MagicBonus;

    /// <summary>Is the character proficient with this weapon, going by the class list?</summary>
    public static bool WeaponTrained(Character c, string weaponName)
    {
        var text = Features.Class(c)?.WeaponProficiencies ?? "";
        var data = FindWeaponData(weaponName);
        bool martial = data?.Martial ?? Rules.FindWeapon(weaponName)?.Martial ?? false;
        bool simple = text.Contains("Simple", StringComparison.OrdinalIgnoreCase);
        bool mart = text.Contains("Martial", StringComparison.OrdinalIgnoreCase);
        if (!(martial ? mart : simple)) return false;
        if (martial && text.Contains("with the", StringComparison.OrdinalIgnoreCase))
        {
            // "Martial weapons with the Light property" (Monk) or "Finesse or Light property" (Rogue).
            bool light = text.Contains("Light", StringComparison.OrdinalIgnoreCase);
            bool finesse = text.Contains("Finesse", StringComparison.OrdinalIgnoreCase);
            return data != null && ((light && data.Has("Light")) || (finesse && data.Has("Finesse")));
        }
        return true;
    }

    /// <summary>The weapon kinds this class may pick for Weapon Mastery.</summary>
    public static List<string> MasteryChoices(Character c)
    {
        var all = GameData.Equipment.Weapons.Where(w => WeaponTrained(c, w.Name));
        if (c.ClassName == "Barbarian") all = all.Where(w => !w.Ranged);
        return all.Select(w => w.Name).OrderBy(n => n).ToList();
    }

    static readonly Dictionary<string, string> MasteryText = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Cleave"] = "On a melee hit, make a melee attack against a second creature within 5 ft of the first (once per turn). No ability modifier on that damage.",
        ["Graze"] = "If you miss, you still deal damage equal to the ability modifier you used.",
        ["Nick"] = "The extra Light-weapon attack is made as part of the Attack action instead of a Bonus Action (once per turn).",
        ["Push"] = "On a hit you can push a Large or smaller target up to 10 ft straight away.",
        ["Sap"] = "On a hit the target has disadvantage on its next attack roll before the start of your next turn.",
        ["Slow"] = "On a hit that deals damage, the target's Speed drops by 10 ft until the start of your next turn.",
        ["Topple"] = "On a hit the target makes a Constitution save (DC 8 + your modifier + proficiency bonus) or falls Prone.",
        ["Vex"] = "On a hit that deals damage, you have advantage on your next attack roll against that target before the end of your next turn.",
    };

    public static string MasteryHint(string mastery) => MasteryText.TryGetValue(mastery, out var t) ? t : "";

    /// <summary>The mastery property to remind the player of for this attack, or "" if they don't have mastery with it.</summary>
    public static string ActiveMastery(Character c, Weapon w)
    {
        var data = FindWeaponData(w.Name);
        if (data == null) return "";
        return c.WeaponMasteries.Any(m => m.Equals(w.Name, StringComparison.OrdinalIgnoreCase)) ? data.Mastery : "";
    }

    // ---- Carried gear

    public static int AttunedCount(Character c) => c.Inventory.Count(i => i.Attuned);

    public static void AddItem(Character c, string name, int qty = 1)
    {
        name = name.Trim();
        if (name.Length == 0 || qty <= 0) return;
        var hit = c.Inventory.FirstOrDefault(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        if (hit != null) hit.Qty += qty;
        else c.Inventory.Add(new InventoryItem { Name = name, Qty = qty });
    }

    static readonly Regex Counted = new(@"^(\d+)\s+(.*)$", RegexOptions.Compiled);

    /// <summary>
    /// Puts the starting kit and the background's gear into the pack: items, coins, armour and shield worn.
    /// Safe to run once; the caller decides when (a button).
    /// </summary>
    public static void ApplyStartingGear(Character c, bool backgroundItems = true)
    {
        var items = new List<string>();
        int gold = 0;
        string letter = Rules.EffectiveKit(c);
        var kit = Rules.StarterKits(c).FirstOrDefault(k => k.StartsWith(letter + ":", StringComparison.Ordinal));
        if (kit != null) items.AddRange(SplitKit(kit[(letter.Length + 1)..]));
        var bg = GameData.FindBackground(c.Background);
        if (bg != null)
        {
            // The background has its own two options: its items (A) or gold instead (B).
            if (backgroundItems) { items.AddRange(bg.EquipmentA); gold += bg.GoldA; }
            else gold += bg.GoldB;
        }
        foreach (var raw in items)
        {
            var t = raw.Trim();
            var gp = Regex.Match(t, @"^(\d+)\s*GP$", RegexOptions.IgnoreCase);
            if (gp.Success) { gold += int.Parse(gp.Groups[1].Value); continue; }
            var m = Counted.Match(t);
            string name = m.Success ? m.Groups[2].Value : t;
            int qty = m.Success ? int.Parse(m.Groups[1].Value) : 1;
            if (name.Equals("Shield", StringComparison.OrdinalIgnoreCase)) { c.Shield = true; AddItem(c, "Shield"); continue; }
            var armor = FindArmor(name);
            if (armor != null && string.IsNullOrEmpty(c.Armor)) c.Armor = armor.Name;
            // "5 Daggers" -> "Dagger" so it matches the weapon list.
            string single = qty > 1 && name.EndsWith('s') && FindWeaponData(name[..^1]) != null ? name[..^1] : name;
            AddItem(c, single, qty);
        }
        c.Gp += gold;
    }

    /// <summary>"Greataxe, 4 Handaxes, Explorer's Pack, 15 GP" into items. Brackets stay with their item.</summary>
    static IEnumerable<string> SplitKit(string line)
    {
        int depth = 0;
        var cur = new System.Text.StringBuilder();
        foreach (char ch in line)
        {
            if (ch == '(') depth++;
            if (ch == ')') depth--;
            if (ch == ',' && depth == 0) { yield return cur.ToString().Trim(); cur.Clear(); }
            else cur.Append(ch);
        }
        if (cur.Length > 0) yield return cur.ToString().Trim();
    }
}
