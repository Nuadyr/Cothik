using Cothik.Core;

namespace Cothik.Core.Tests;

public class SpellBookTests
{
    static Character Caster(string cls, int level, int mod = 16)
    {
        var c = new Character { ClassName = cls, Level = level };
        foreach (var a in Abilities.All) c.Set(a, 10);
        var ab = Rules.SpellcastingAbility(c);
        if (ab != null) c.Set(ab.Value, mod);
        return c;
    }

    [Fact]
    public void SlotTablesMatchTheClassTables()
    {
        Assert.Equal(new[] { 4, 3, 2, 0, 0, 0, 0, 0, 0 }, SpellBook.Slots(Caster("Wizard", 5)));
        Assert.Equal(4, SpellBook.CantripsAllowed(Caster("Wizard", 5)));
        Assert.Equal(9, SpellBook.PreparedAllowed(Caster("Wizard", 5)));
        // Paladins and Rangers are half casters from level 1.
        Assert.Equal(new[] { 2, 0, 0, 0, 0, 0, 0, 0, 0 }, SpellBook.Slots(Caster("Paladin", 1)));
        Assert.Equal(2, SpellBook.HighestSlotLevel(Caster("Paladin", 5)));
        // A Warlock has a few slots, all one level.
        var w = Caster("Warlock", 5);
        Assert.Equal(3, SpellBook.HighestSlotLevel(w));
        Assert.Equal(2, SpellBook.SlotsLeft(w, 3));
        Assert.Equal(0, SpellBook.SlotsLeft(w, 1));
        Assert.False(SpellBook.HasSlots(Caster("Fighter", 5)));
        Assert.True(SpellBook.IsCaster(Caster("Cleric", 1)));
        Assert.False(SpellBook.IsCaster(Caster("Barbarian", 5)));
    }

    [Fact]
    public void ThirdCastersNeedTheirSubclass()
    {
        var ek = new Character { ClassName = "Fighter", Level = 7, Subclass = "Eldritch Knight" };
        Assert.Equal(new[] { 4, 2, 0, 0, 0, 0, 0, 0, 0 }, SpellBook.Slots(ek));
        ek.Level = 3;
        Assert.Equal(new[] { 2, 0, 0, 0, 0, 0, 0, 0, 0 }, SpellBook.Slots(ek));
        Assert.Equal(2, SpellBook.CantripsAllowed(ek));
        ek.Subclass = "Champion";
        Assert.False(SpellBook.HasSlots(ek));
        var at = new Character { ClassName = "Rogue", Level = 13, Subclass = "Arcane Trickster" };
        Assert.Equal(3, SpellBook.HighestSlotLevel(at));
    }

    [Fact]
    public void SpendingAndRestoringSlots()
    {
        var c = Caster("Wizard", 3);
        Assert.True(SpellBook.SpendSlot(c, 2));
        Assert.True(SpellBook.SpendSlot(c, 2));
        Assert.False(SpellBook.SpendSlot(c, 2));
        Assert.Equal(0, SpellBook.SlotsLeft(c, 2));
        SpellBook.RestoreSlot(c, 2);
        Assert.Equal(1, SpellBook.SlotsLeft(c, 2));
        var bolt = GameData.FindSpell("Magic Missile")!;
        Assert.Equal(1, SpellBook.LowestSlotFor(c, bolt)); // a level 1 spell wants a level 1 slot first
        SpellBook.SpendSlot(c, 1); SpellBook.SpendSlot(c, 1); SpellBook.SpendSlot(c, 1); SpellBook.SpendSlot(c, 1);
        Assert.Equal(2, SpellBook.LowestSlotFor(c, bolt));
    }

    [Fact]
    public void PreparedAndCantripLimitsAreEnforced()
    {
        var c = Caster("Cleric", 1); // 3 cantrips, 4 prepared
        var cantrips = GameData.SearchSpells("Cleric", 0, null);
        foreach (var s in cantrips.Take(3)) { Assert.Null(SpellBook.CannotAdd(c, s)); SpellBook.Add(c, s); }
        Assert.Contains("already know 3 cantrips", SpellBook.CannotAdd(c, cantrips[3])!);
        var firsts = GameData.SearchSpells("Cleric", 1, null);
        foreach (var s in firsts.Take(SpellBook.PreparedAllowed(c))) SpellBook.Add(c, s);
        Assert.Contains("prepared", SpellBook.CannotAdd(c, firsts[SpellBook.PreparedAllowed(c)])!);
        var high = GameData.SearchSpells("Cleric", 5, null).First();
        Assert.Contains("can't use level 5", SpellBook.CannotAdd(c, high)!);
        SpellBook.Remove(c, firsts[0]);
        Assert.False(SpellBook.IsPrepared(c, firsts[0]));
        Assert.Equal(3 + SpellBook.PreparedAllowed(c) - 1, SpellBook.MySpells(c).Count);
    }

    [Fact]
    public void CastingSpendsASlotAndSwapsConcentration()
    {
        var c = Caster("Wizard", 3);
        var bless = GameData.FindSpell("Hold Person") ?? GameData.Spells.First(s => s.Concentration && s.Level == 2);
        var other = GameData.Spells.First(s => s.Concentration && s.Level == 1);
        Assert.Equal("", SpellBook.Cast(c, other, 1));
        Assert.Equal(other.Name, c.Concentrating);
        Assert.Contains("stopped concentrating", SpellBook.Cast(c, bless, 2));
        Assert.Equal(bless.Name, c.Concentrating);
        Assert.Equal(1, c.SlotsUsed[0]);
        Assert.Equal(1, c.SlotsUsed[1]);
        Assert.Contains("No level 3", SpellBook.Cast(c, GameData.Spells.First(s => s.Level == 3), 3));
        // Cantrips cost nothing.
        var cantrip = GameData.Spells.First(s => s.Level == 0 && !s.Concentration);
        Assert.Equal("", SpellBook.Cast(c, cantrip, 0));
        Assert.Equal(1, c.SlotsUsed[0]);
    }

    [Fact]
    public void CantripsGrowAtLevels5And11And17()
    {
        var bolt = GameData.FindSpell("Fire Bolt")!;
        Assert.Equal("1d10 Fire", SpellBook.Damage(Caster("Wizard", 4), bolt, null));
        Assert.Equal("2d10 Fire", SpellBook.Damage(Caster("Wizard", 5), bolt, null));
        Assert.Equal("3d10 Fire", SpellBook.Damage(Caster("Wizard", 11), bolt, null));
        Assert.Equal("4d10 Fire", SpellBook.Damage(Caster("Wizard", 17), bolt, null));
        var blast = GameData.FindSpell("Eldritch Blast")!;
        Assert.Equal("1 beam(s), 1d10 Force each", SpellBook.Damage(Caster("Warlock", 4), blast, null));
        Assert.Equal("3 beam(s), 1d10 Force each", SpellBook.Damage(Caster("Warlock", 11), blast, null));
    }

    [Fact]
    public void HigherSlotsScaleDamageAndHealing()
    {
        var wiz = Caster("Wizard", 9);
        var fireball = GameData.FindSpell("Fireball")!;
        Assert.Equal("8d6 Fire", SpellBook.Damage(wiz, fireball, 3));
        Assert.Equal("10d6 Fire", SpellBook.Damage(wiz, fireball, 5));
        var cleric = Caster("Cleric", 5, mod: 16); // Wisdom 16 = +3
        var cure = GameData.FindSpell("Cure Wounds")!;
        Assert.Equal("2d8 + 3", SpellBook.Healing(cleric, cure, 1));
        Assert.Equal("6d8 + 3", SpellBook.Healing(cleric, cure, 3));
        Assert.Null(SpellBook.Healing(cleric, fireball, null));
        Assert.Equal("2d4 + 3", SpellBook.Healing(cleric, GameData.FindSpell("Healing Word")!, null));
    }

    [Fact]
    public void SpellPromptShowsScaledNumbers()
    {
        var wiz = Caster("Wizard", 9);
        var p = Advisor.SpellPrompt(wiz, GameData.FindSpell("Fireball")!, 4);
        Assert.Contains(p.Tips, t => t.StartsWith("Damage: 9d6 Fire"));
        Assert.Contains("level 3, cast at level 4", p.Title);
        var cleric = Caster("Cleric", 3);
        var heal = Advisor.SpellPrompt(cleric, GameData.FindSpell("Cure Wounds")!);
        Assert.Contains("2d8 + 3", heal.Roll);
        Assert.Contains("regains that many", heal.Then);
    }

    [Fact]
    public void SpellDataHintsAreInPlace()
    {
        Assert.Equal(8, GameData.Spells.Count(s => s.Healing != null));
        Assert.True(GameData.Spells.Count(s => s.Upcast != null) > 90);
        Assert.True(GameData.Spells.Where(s => s.Level == 0 && s.Damage != null && s.Name != "Eldritch Blast").All(s => s.CantripScaling));
    }
}
