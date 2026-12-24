using Cothik.Core;

namespace Cothik.Core.Tests;

public class PicksTests
{
    [Fact]
    public void DivineOrderChangesTrainingAndCantrips()
    {
        var c = new Character { ClassName = "Cleric", Level = 1 };
        int cantrips = SpellBook.CantripsAllowed(c);
        Assert.False(Gear.WeaponTrained(c, "Longsword"));
        Picks.Set(c, "divine-order", new[] { "Protector" });
        Assert.True(Gear.WeaponTrained(c, "Longsword"));
        Picks.Set(c, "divine-order", new[] { "Thaumaturge" });
        Assert.Equal(cantrips + 1, SpellBook.CantripsAllowed(c));
        Assert.Equal(1, Picks.SkillExtra(c, "Religion"));
    }

    [Fact]
    public void WarlockAndSorcererCounts()
    {
        var w = new Character { ClassName = "Warlock", Level = 5 };
        Assert.Equal(5, Picks.For(w).First(p => p.Key == "invocations").Count);
        var s = new Character { ClassName = "Sorcerer", Level = 1 };
        Assert.Empty(Picks.For(s));
        s.Level = 10;
        Assert.Equal(4, Picks.Missing(s));
    }

    [Fact]
    public void MagicInitiateGivesSpellsAndAFreeCast()
    {
        var c = new Character { ClassName = "Fighter", Background = "Sage" };
        Picks.Set(c, "mi-cantrips-Wizard", new[] { "Fire Bolt", "Light" });
        Picks.Set(c, "mi-spell-Wizard", new[] { "Shield" });
        Assert.Contains("Shield", Effects.Granted(c));
        Assert.Contains(LimitedUse.FreeCastId("Shield"), LimitedUse.For(c).Select(r => r.Id));
    }

    [Fact]
    public void LandSpellsAreAlwaysPreparedAndAllExist()
    {
        var c = new Character { ClassName = "Druid", Level = 9, Subclass = "Circle of the Land" };
        foreach (var land in Picks.For(c).First(p => p.Key == "land").Options)
        {
            Picks.Set(c, "land", new[] { land.Name });
            foreach (var name in Picks.LandSpells(c)) Assert.NotNull(GameData.FindSpell(name));
        }
        Assert.Contains("Insect Plague", SpellBook.MySpells(c).Select(s => s.Name));
    }

    [Fact]
    public void ChangingClassDropsClassPicks()
    {
        var c = new Character { ClassName = "Cleric" };
        Picks.Set(c, "divine-order", new[] { "Protector" });
        Picks.ClearClass(c);
        Assert.Equal("", Picks.One(c, "divine-order"));
    }
}
