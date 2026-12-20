using Cothik.Core;

namespace Cothik.Core.Tests;

public class PlayTests
{
    static Character Fighter(int level = 1, int con = 14)
    {
        var c = new Character { ClassName = "Fighter", Level = level };
        c.Set(Ability.Con, con);
        return c;
    }

    [Fact]
    public void TempHpAbsorbsDamageFirst()
    {
        var c = Fighter(); // max HP 10 + 2 = 12
        PlayState.GiveTempHp(c, 5);
        PlayState.Damage(c, 8);
        Assert.Equal(0, c.TempHp);
        Assert.Equal(9, Rules.CurrentHp(c));
    }

    [Fact]
    public void TempHpDoesNotStack()
    {
        var c = Fighter();
        PlayState.GiveTempHp(c, 5);
        PlayState.GiveTempHp(c, 3);
        Assert.Equal(5, c.TempHp);
        PlayState.GiveTempHp(c, 9);
        Assert.Equal(9, c.TempHp);
    }

    [Fact]
    public void DroppingToZeroAndMassiveDamage()
    {
        var c = Fighter();
        PlayState.Damage(c, 20); // 12 HP, 8 left over: down, not dead
        Assert.Equal(0, Rules.CurrentHp(c));
        Assert.Equal("Dying", PlayState.DeathStatus(c));
        var dead = Fighter();
        PlayState.Damage(dead, 24); // 12 left over equals the maximum: dead outright
        Assert.Equal("Dead", PlayState.DeathStatus(dead));
    }

    [Fact]
    public void DamageAtZeroIsADeathSaveFailure()
    {
        var c = Fighter();
        c.CurrentHp = 0;
        PlayState.Damage(c, 3);
        Assert.Equal(1, c.DeathFailures);
        PlayState.Damage(c, 3, critical: true);
        Assert.Equal(3, c.DeathFailures);
        Assert.True(PlayState.IsDead(c));
    }

    [Fact]
    public void HealingFromZeroClearsDeathSaves()
    {
        var c = Fighter();
        c.CurrentHp = 0;
        c.DeathFailures = 2;
        c.DeathSuccesses = 1;
        PlayState.Heal(c, 4);
        Assert.Equal(4, Rules.CurrentHp(c));
        Assert.Equal(0, c.DeathFailures);
        Assert.Equal(0, c.DeathSuccesses);
    }

    [Fact]
    public void DeathSavesTallyAndResolve()
    {
        var c = Fighter();
        c.CurrentHp = 0;
        PlayState.RecordDeathSave(c, DeathSave.Success);
        PlayState.RecordDeathSave(c, DeathSave.Success);
        Assert.Contains("Stable", PlayState.RecordDeathSave(c, DeathSave.Success));
        Assert.Equal("Stable", PlayState.DeathStatus(c));

        var d = Fighter();
        d.CurrentHp = 0;
        PlayState.RecordDeathSave(d, DeathSave.NaturalOne);
        Assert.Equal(2, d.DeathFailures);
        Assert.Contains("dies", PlayState.RecordDeathSave(d, DeathSave.Failure));

        var e = Fighter();
        e.CurrentHp = 0;
        e.DeathFailures = 2;
        PlayState.RecordDeathSave(e, DeathSave.NaturalTwenty);
        Assert.Equal(1, Rules.CurrentHp(e));
        Assert.Equal(0, e.DeathFailures);
    }

    [Fact]
    public void LongRestRestoresEverything()
    {
        var c = Fighter(5);
        c.CurrentHp = 3;
        c.TempHp = 4;
        c.Exhaustion = 2;
        c.HitDiceSpent = 3;
        LimitedUse.Spend(c, "second-wind", 2);
        PlayState.LongRest(c);
        Assert.Equal(Rules.MaxHp(c), Rules.CurrentHp(c));
        Assert.Equal(0, c.TempHp);
        Assert.Equal(1, c.Exhaustion);
        Assert.Equal(5, PlayState.HitDiceLeft(c));
        Assert.Empty(c.ResourceUsed);
    }

    [Fact]
    public void ShortRestReturnsOneSecondWindAndAllActionSurge()
    {
        var c = Fighter(5);
        LimitedUse.Spend(c, "second-wind", 3);
        LimitedUse.Spend(c, "action-surge", 1);
        PlayState.ShortRest(c);
        var sw = LimitedUse.For(c).First(r => r.Id == "second-wind");
        Assert.Equal(2, sw.Used); // one came back
        Assert.Equal(0, LimitedUse.For(c).First(r => r.Id == "action-surge").Used);
    }

    [Fact]
    public void WarlockSlotsReturnOnAShortRest()
    {
        var c = new Character { ClassName = "Warlock", Level = 5 };
        SpellBook.SpendSlot(c, 3);
        PlayState.ShortRest(c);
        Assert.Equal(2, SpellBook.SlotsLeft(c, 3));
    }

    [Fact]
    public void RestsCannotSpendMoreHitDiceThanLevel()
    {
        var c = Fighter(2);
        Assert.True(PlayState.SpendHitDie(c));
        Assert.True(PlayState.SpendHitDie(c));
        Assert.False(PlayState.SpendHitDie(c));
    }

    [Fact]
    public void ClassResourcesFollowTheClassTables()
    {
        var f = Fighter(17);
        var names = LimitedUse.For(f).ToDictionary(r => r.Id, r => r.Max);
        Assert.Equal(4, names["second-wind"]);
        Assert.Equal(2, names["action-surge"]);
        Assert.Equal(3, names["indomitable"]);

        var b = new Character { ClassName = "Barbarian", Level = 3 };
        Assert.Equal(3, LimitedUse.For(b).First(r => r.Id == "rage").Max);

        var m = new Character { ClassName = "Monk", Level = 5 };
        Assert.Equal(5, LimitedUse.For(m).First(r => r.Id == "focus-points").Max);

        var p = new Character { ClassName = "Paladin", Level = 5 };
        Assert.Equal(25, LimitedUse.For(p).First(r => r.Id == "lay-on-hands").Max);

        var bard = new Character { ClassName = "Bard", Level = 1 };
        bard.Set(Ability.Cha, 16);
        var bi = LimitedUse.For(bard).First(r => r.Id == "bardic-inspiration");
        Assert.Equal(3, bi.Max);
        Assert.Equal("long", bi.Refresh);
        bard.Level = 5;
        Assert.Equal("short", LimitedUse.For(bard).First(r => r.Id == "bardic-inspiration").Refresh);
    }

    [Fact]
    public void SpeciesAndFeatResourcesUseProficiencyBonus()
    {
        var c = new Character { ClassName = "Fighter", Level = 5, Species = "Dragonborn" };
        Assert.Equal(3, LimitedUse.For(c).First(r => r.Id == "breath-weapon").Max);
        c.Feats.Add("Lucky");
        Assert.Equal(3, LimitedUse.For(c).First(r => r.Id == "luck-points").Max);
    }

    [Fact]
    public void HumanGainsHeroicInspirationOnALongRest()
    {
        var c = new Character { ClassName = "Fighter", Species = "Human" };
        PlayState.LongRest(c);
        Assert.True(c.HeroicInspiration);
    }

    [Fact]
    public void ExhaustionLowersD20RollsAndSpeed()
    {
        var c = new Character { ClassName = "Fighter", Species = "Human" };
        c.Set(Ability.Dex, 14);
        int before = Rules.SkillBonus(c, "Acrobatics");
        c.Exhaustion = 2;
        Assert.Equal(before - 4, Rules.SkillBonus(c, "Acrobatics"));
        Assert.Equal(20, Gear.Speed(c));
        Assert.Equal(Rules.InitiativeBonus(c), 2 - 4);
    }

    [Fact]
    public void ConditionsGiveClearNotes()
    {
        var c = Fighter();
        Conditions.Toggle(c, "Poisoned");
        Assert.Contains("Poisoned", Conditions.AttackNotes(c).Single());
        Assert.Contains("Poisoned", Conditions.CheckNotes(c).Single());
        Conditions.Toggle(c, "Restrained");
        Assert.Contains("Restrained", Conditions.SaveNotes(c, Ability.Dex).Single());
        Assert.Equal(0, Gear.Speed(c));
        Conditions.Toggle(c, "Restrained");
        Assert.True(Gear.Speed(c) > 0);
        Conditions.Toggle(c, "Poisoned");
        Assert.Empty(c.Conditions);
    }

    [Fact]
    public void ConcentrationPromptShowsTheDcAfterDamage()
    {
        var c = new Character { ClassName = "Wizard" };
        Assert.Contains("15 after 30 damage", Advisor.Concentration(c, 30).Then);
        Assert.Contains("10 after 4 damage", Advisor.Concentration(c, 4).Then);
    }
}
