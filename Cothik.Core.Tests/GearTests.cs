using Cothik.Core;

namespace Cothik.Core.Tests;

public class GearTests
{
    static Character Make(string cls, int dex = 10, string armor = "", bool shield = false, int str = 10, int con = 10, int wis = 10)
    {
        var c = new Character { ClassName = cls, Armor = armor, Shield = shield };
        c.Set(Ability.Dex, dex);
        c.Set(Ability.Str, str);
        c.Set(Ability.Con, con);
        c.Set(Ability.Wis, wis);
        return c;
    }

    [Fact]
    public void ArmorClassFollowsTheArmourTable()
    {
        Assert.Equal(18, Gear.ArmorClass(Make("Fighter", dex: 14, armor: "Chain Mail", shield: true, str: 15)).Ac); // 16 + shield 2
        Assert.Equal(14, Gear.ArmorClass(Make("Rogue", dex: 16, armor: "Leather Armor")).Ac); // 11 + 3
        Assert.Equal(17, Gear.ArmorClass(Make("Cleric", dex: 16, armor: "Half Plate Armor")).Ac); // 15 + Dex capped at 2
        Assert.Equal(18, Gear.ArmorClass(Make("Fighter", dex: 18, armor: "Plate Armor", str: 15)).Ac); // no Dex
        Assert.Equal(13, Gear.ArmorClass(Make("Wizard", dex: 16)).Ac); // 10 + 3
    }

    [Fact]
    public void UnarmoredDefenseUsesTheClassAbility()
    {
        Assert.Equal(15, Gear.ArmorClass(Make("Barbarian", dex: 14, con: 16)).Ac); // 10 + 2 + 3
        Assert.Equal(17, Gear.ArmorClass(Make("Barbarian", dex: 14, con: 16, shield: true)).Ac); // a shield is fine
        Assert.Equal(16, Gear.ArmorClass(Make("Monk", dex: 16, wis: 16)).Ac); // 10 + 3 + 3
        Assert.Equal(15, Gear.ArmorClass(Make("Monk", dex: 16, wis: 16, shield: true)).Ac); // a shield turns it off: 10 + 3 + 2
    }

    [Fact]
    public void DefenseStyleOnlyCountsInArmour()
    {
        var c = Make("Fighter", dex: 10, armor: "Chain Mail", str: 15);
        c.FightingStyle = "Defense";
        Assert.Equal(17, Gear.ArmorClass(c).Ac);
        c.Armor = "";
        Assert.Equal(10, Gear.ArmorClass(c).Ac);
        c.AcBonus = 2;
        Assert.Equal(12, Gear.ArmorClass(c).Ac);
    }

    [Fact]
    public void ArmourWarnings()
    {
        var c = Make("Wizard", armor: "Chain Mail", str: 10);
        var w = Gear.ArmorWarnings(c);
        Assert.Contains(w, x => x.Contains("not trained"));
        Assert.Contains(w, x => x.Contains("Strength 13"));
        Assert.Contains(w, x => x.Contains("Stealth"));
    }

    [Fact]
    public void SpeedAddsClassSpeciesAndFeatBonuses()
    {
        Assert.Equal(30, Gear.Speed(new Character { ClassName = "Fighter", Species = "Human" }));
        Assert.Equal(35, Gear.Speed(new Character { ClassName = "Fighter", Species = "Elf", SpeciesChoice = "Wood Elf" }));
        Assert.Equal(40, Gear.Speed(new Character { ClassName = "Barbarian", Level = 5, Species = "Human" }));
        Assert.Equal(30, Gear.Speed(new Character { ClassName = "Barbarian", Level = 5, Species = "Human", Armor = "Plate Armor" }.WithStr(15)));
        Assert.Equal(40, Gear.Speed(new Character { ClassName = "Monk", Level = 2, Species = "Human" })); // Unarmored Movement
        Assert.Equal(30, Gear.Speed(new Character { ClassName = "Monk", Level = 2, Species = "Human", Armor = "Leather Armor" }));
        var fast = new Character { ClassName = "Fighter", Species = "Human" };
        fast.Feats.Add("Speedy");
        Assert.Equal(40, Gear.Speed(fast));
    }

    [Fact]
    public void WeaponTrainingHonoursLightAndFinesseLimits()
    {
        var monk = Make("Monk");
        Assert.True(Gear.WeaponTrained(monk, "Spear"));
        Assert.True(Gear.WeaponTrained(monk, "Shortsword")); // Martial, Light
        Assert.False(Gear.WeaponTrained(monk, "Greatsword"));
        Assert.False(Gear.WeaponTrained(monk, "Longsword"));
        var rogue = Make("Rogue");
        Assert.True(Gear.WeaponTrained(rogue, "Rapier")); // Finesse
        Assert.True(Gear.WeaponTrained(rogue, "Shortsword"));
        Assert.False(Gear.WeaponTrained(rogue, "Longsword"));
        Assert.True(Gear.WeaponTrained(Make("Fighter"), "Greatsword"));
        Assert.False(Gear.WeaponTrained(Make("Wizard"), "Longsword"));
        Assert.True(Rules.WeaponDefaultProficient(monk, Rules.FindWeapon("Dagger")!));
        Assert.False(Rules.WeaponDefaultProficient(monk, Rules.FindWeapon("Greatsword")!));
    }

    [Fact]
    public void MonkMartialArtsDieReplacesUnarmedDamage()
    {
        var m = Make("Monk", dex: 16, str: 10);
        m.Level = 1;
        var unarmed = new Weapon { Name = "Unarmed Strike", DamageDice = "1", UsesDex = false, Proficient = true };
        Assert.Equal("1d6", Gear.DamageDice(m, unarmed));
        Assert.Equal(Ability.Dex, Gear.AttackAbility(m, unarmed));
        Assert.Equal(3 + 2, Rules.WeaponAttackBonus(m, unarmed));
        m.Level = 5;
        Assert.Equal("1d8", Gear.DamageDice(m, unarmed));
        var spear = new Weapon { Name = "Spear", DamageDice = "1d6", UsesDex = false, Proficient = true };
        Assert.Equal("1d8", Gear.DamageDice(m, spear)); // the bigger die wins
        var shortsword = new Weapon { Name = "Greatsword", DamageDice = "2d6", Proficient = false };
        Assert.Equal("2d6", Gear.DamageDice(m, shortsword)); // not a Monk weapon
        // Non-Monks keep the flat 1.
        Assert.Equal("1", Gear.DamageDice(Make("Fighter"), unarmed));
    }

    [Fact]
    public void VersatileWeaponsUseTheBiggerDieInTwoHands()
    {
        var f = Make("Fighter", str: 16);
        var sword = new Weapon { Name = "Longsword", DamageDice = "1d8", Proficient = true };
        Assert.Equal("1d8", Gear.DamageDice(f, sword));
        sword.TwoHanded = true;
        Assert.Equal("1d10", Gear.DamageDice(f, sword));
        var trident = new Weapon { Name = "Trident", DamageDice = "1d8", TwoHanded = true };
        Assert.Equal("1d10", Gear.DamageDice(f, trident));
    }

    [Fact]
    public void MagicBonusAndArcheryAddToTheAttack()
    {
        var f = Make("Fighter", dex: 16);
        var bow = new Weapon { Name = "Longbow", DamageDice = "1d8", UsesDex = true, Proficient = true, MagicBonus = 1 };
        Assert.Equal(3 + 2 + 1, Rules.WeaponAttackBonus(f, bow));
        f.FightingStyle = "Archery";
        Assert.Equal(3 + 2 + 1 + 2, Rules.WeaponAttackBonus(f, bow));
        Assert.Equal(3 + 1, Gear.DamageBonus(f, bow)); // Archery is to hit only
        var sword = new Weapon { Name = "Longsword", DamageDice = "1d8", Proficient = true };
        Assert.Equal(0 + 2, Rules.WeaponAttackBonus(f, sword)); // Archery is for ranged weapons only
    }

    [Fact]
    public void AttackPromptShowsMasteryExtraAttackAndSneakAttack()
    {
        var f = Make("Fighter", str: 16);
        f.Level = 5;
        f.WeaponMasteries.Add("Greatsword");
        var p = Advisor.WeaponAttack(f, new Weapon { Name = "Greatsword", DamageDice = "2d6", Proficient = true });
        Assert.Contains(p.Tips, t => t.StartsWith("Mastery, Graze"));
        Assert.Contains(p.Tips, t => t.Contains("2 attacks"));

        var r = Make("Rogue", dex: 16);
        r.Level = 5;
        var q = Advisor.WeaponAttack(r, new Weapon { Name = "Rapier", DamageDice = "1d8", UsesDex = true, Proficient = true });
        Assert.Contains(q.Tips, t => t.Contains("3d6"));
        var longsword = Advisor.WeaponAttack(r, new Weapon { Name = "Longsword", DamageDice = "1d8", Proficient = false });
        Assert.DoesNotContain(longsword.Tips, t => t.Contains("Sneak Attack"));
    }

    [Fact]
    public void RageDamageAndUnarmedGrappleDc()
    {
        var b = Make("Barbarian", str: 16);
        b.Level = 9;
        var p = Advisor.WeaponAttack(b, new Weapon { Name = "Greataxe", DamageDice = "1d12", Proficient = true });
        Assert.Contains(p.Tips, t => t.Contains("+3 to the damage"));
        var u = Advisor.WeaponAttack(b, new Weapon { Name = "Unarmed Strike", DamageDice = "1", Proficient = true });
        Assert.Contains(u.Tips, t => t.Contains("DC 15")); // 8 + Str 3 + proficiency 4
    }

    [Fact]
    public void MonkStarterWeaponsStartWithUnarmedStrike()
    {
        var m = Make("Monk");
        var w = Rules.StarterWeapons(m);
        Assert.Equal("Unarmed Strike", w[0].Name);
        Assert.True(w.Count > 1);
    }

    [Fact]
    public void StartingGearFillsThePackCoinsAndArmour()
    {
        var c = new Character { ClassName = "Cleric", Background = "Acolyte", StartingKit = "A" };
        Gear.ApplyStartingGear(c);
        Assert.Equal("Chain Shirt", c.Armor);
        Assert.True(c.Shield);
        Assert.Equal(7 + 8, c.Gp);
        Assert.Contains(c.Inventory, i => i.Name == "Mace");
        Assert.Contains(c.Inventory, i => i.Name.StartsWith("Book"));
        var gold = new Character { ClassName = "Cleric", Background = "Acolyte", StartingKit = "B" };
        Gear.ApplyStartingGear(gold, backgroundItems: false);
        Assert.Equal(110 + 50, gold.Gp);
        Assert.Equal("", gold.Armor);
        var rogue = new Character { ClassName = "Rogue", StartingKit = "A" };
        Gear.ApplyStartingGear(rogue);
        Assert.Equal(2, rogue.Inventory.First(i => i.Name == "Dagger").Qty); // "2 Daggers"
    }

    [Fact]
    public void MasteryChoicesFollowTheClass()
    {
        var barb = Make("Barbarian");
        var options = Gear.MasteryChoices(barb);
        Assert.Contains("Greataxe", options);
        Assert.DoesNotContain("Longbow", options); // melee only
        var rogue = Gear.MasteryChoices(Make("Rogue"));
        Assert.Contains("Rapier", rogue);
        Assert.DoesNotContain("Longsword", rogue);
        Assert.Equal(2, Features.WeaponMasteryCount(new Character { ClassName = "Barbarian", Level = 1 }));
        Assert.Equal(3, Features.WeaponMasteryCount(new Character { ClassName = "Fighter", Level = 1 }));
    }

    [Fact]
    public void EquipmentDataIsComplete()
    {
        Assert.Equal(13, GameData.Equipment.Armor.Count); // 12 armours and the Shield
        Assert.Equal(36, GameData.Equipment.Weapons.Count);
        Assert.True(GameData.Equipment.Weapons.All(w => w.Mastery.Length > 0 && w.Dice.Length > 0));
        Assert.Equal("Common", GameData.Equipment.StandardLanguages[0]);
        Assert.Contains("Thieves' Tools", GameData.Equipment.Tools);
    }

    [Fact]
    public void InventoryMergesSameItems()
    {
        var c = new Character();
        Gear.AddItem(c, "Rope", 1);
        Gear.AddItem(c, "rope", 2);
        Assert.Equal(3, c.Inventory.Single().Qty);
    }
}

static class TestExtensions
{
    public static Character WithStr(this Character c, int str) { c.Set(Ability.Str, str); return c; }
}
