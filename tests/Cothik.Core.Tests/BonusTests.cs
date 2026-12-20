using Cothik.Core;

namespace Cothik.Core.Tests;

public class BonusTests
{
    static readonly Ability[] Soldier = { Ability.Str, Ability.Dex, Ability.Con };

    [Fact]
    public void BackgroundListsItsThreeAbilities()
    {
        Assert.Equal(Soldier, CharacterBuild.BonusAbilities(new Character { Background = "Soldier" }));
        Assert.Empty(CharacterBuild.BonusAbilities(new Character { Background = "" }));
    }

    [Fact]
    public void PickingTheOtherHolderSwapsTheTwo()
    {
        var start = CharacterBuild.SplitBonus(Ability.Str, Ability.Dex);
        Assert.Equal(CharacterBuild.SplitBonus(Ability.Dex, Ability.Str), CharacterBuild.MoveBonus(start, Ability.Dex, 2));
        Assert.Equal(CharacterBuild.SplitBonus(Ability.Dex, Ability.Str), CharacterBuild.MoveBonus(start, Ability.Str, 1));
    }

    [Fact]
    public void PickingTheThirdAbilityMovesOnlyThatPart()
    {
        var start = CharacterBuild.SplitBonus(Ability.Str, Ability.Dex);
        Assert.Equal(CharacterBuild.SplitBonus(Ability.Con, Ability.Dex), CharacterBuild.MoveBonus(start, Ability.Con, 2));
        Assert.Equal(CharacterBuild.SplitBonus(Ability.Str, Ability.Con), CharacterBuild.MoveBonus(start, Ability.Con, 1));
        Assert.Equal(start, CharacterBuild.MoveBonus(start, Ability.Str, 2));
    }

    [Fact]
    public void EveryChoiceTheScreenCanMakeIsALegalOption()
    {
        var c = new Character { Background = "Soldier" };
        var legal = CharacterBuild.BonusOptions(c).Select(o => string.Join(",", o.Bonus)).ToHashSet();
        Assert.Equal(7, legal.Count);
        Assert.Contains(string.Join(",", CharacterBuild.SpreadBonus(Soldier)), legal);
        foreach (var option in CharacterBuild.BonusOptions(c).Where(o => o.Bonus.Contains(2)))
            foreach (var to in Soldier)
                foreach (var amount in new[] { 1, 2 })
                    Assert.Contains(string.Join(",", CharacterBuild.MoveBonus(option.Bonus, to, amount)), legal);
    }
}
