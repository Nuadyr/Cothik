using Cothik.Core;

namespace Cothik.Core.Tests;

public class BattleTests
{
    static Character Fighter(int level = 5) => new() { ClassName = "Fighter", Level = level };

    [Fact]
    public void FightIsSavedWithTheCharacterAndEnds()
    {
        var c = Fighter();
        var s = Battle.For(c);
        Assert.False(s.Active);
        Battle.Begin(s);
        s.Round = 3;
        Battle.Store(c, s);
        var back = CharacterStore.FromJson(CharacterStore.ToJson(c))!;
        Assert.True(Battle.For(back).Active);
        Assert.Equal(3, Battle.For(back).Round);
        Battle.End(back);
        Assert.False(Battle.For(back).Active);
    }

    [Fact]
    public void ExtraAttackUsesOneAction()
    {
        var s = Battle.For(Fighter());
        Battle.Begin(s);
        Assert.True(Battle.UseAttack(s, 2));
        Assert.True(Battle.UseAttack(s, 2));
        Assert.Equal(1, s.ActionsUsed);
        Assert.False(Battle.UseAttack(s, 2));
        Battle.MyTurn(s);
        Assert.Equal(1, Battle.ActionsLeft(s));
    }

    [Fact]
    public void StandingUpCostsHalfSpeed()
    {
        var c = Fighter();
        c.Conditions.Add("Prone");
        var s = Battle.For(c);
        Battle.Begin(s);
        Assert.True(Battle.StandUp(s));
        Assert.Equal(15, Battle.MovementLeft(s));
        Assert.Empty(c.Conditions);
    }

    [Fact]
    public void DroppingToZeroInAFightKnocksYouOut()
    {
        var c = Fighter(1);
        var s = Battle.For(c);
        Battle.Begin(s);
        Battle.Store(c, s);
        PlayState.Damage(c, 10);
        Battle.AfterHpChange(c, wasDown: false);
        Assert.Contains("Unconscious", c.Conditions);
        PlayState.Heal(c, 3);
        Battle.AfterHpChange(c, wasDown: true);
        Assert.DoesNotContain("Unconscious", c.Conditions);
        Assert.Contains("Prone", c.Conditions);
    }

    [Fact]
    public void EffectsChangeArmorClass()
    {
        var c = Fighter();
        var s = Battle.For(c);
        int ac = Battle.ArmorClass(c, s);
        s.Effects.Add("Shield of Faith");
        Assert.Equal(ac + 2, Battle.ArmorClass(c, s));
    }

    [Fact]
    public void SpeciesChoiceShowsInTheAbilityNote()
    {
        var dragon = new Character { ClassName = "Fighter", Species = "Dragonborn", SpeciesChoice = "Red" };
        Assert.Contains("Fire damage", LimitedUse.For(dragon).First(r => r.Id == "breath-weapon").Note);
        var goliath = new Character { ClassName = "Fighter", Species = "Goliath", SpeciesChoice = "Stone's Endurance (Stone Giant)" };
        Assert.Contains("less damage", LimitedUse.For(goliath).First(r => r.Id == "giant-ancestry-power").Note);
    }

    [Fact]
    public void SpeciesAbilitiesAreCounted()
    {
        var drow = new Character { ClassName = "Fighter", Level = 5, Species = "Elf", SpeciesChoice = "Drow" };
        var ids = LimitedUse.For(drow).Select(r => r.Id).ToList();
        Assert.Contains(LimitedUse.FreeCastId("Faerie Fire"), ids);
        Assert.Contains(LimitedUse.FreeCastId("Darkness"), ids);
        var dwarf = new Character { ClassName = "Fighter", Level = 5, Species = "Dwarf" };
        Assert.Equal(3, LimitedUse.For(dwarf).First(r => r.Id == "stonecunning").Max);
    }
}
