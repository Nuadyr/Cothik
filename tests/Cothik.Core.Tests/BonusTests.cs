using Cothik.Core;

namespace Cothik.Core.Tests;

public class BonusTests
{
    static readonly Ability[] Soldier = { Ability.Str, Ability.Dex, Ability.Con };

    static List<(string Label, int[] Bonus)> OptionsFor(string background) =>
        CharacterBuild.BonusOptions(new Character { Background = background });

    [Fact]
    public void NoBackgroundMeansNoBonusOptions()
    {
        Assert.Empty(OptionsFor(""));
        Assert.Empty(OptionsFor("Not A Background"));
    }

    [Fact]
    public void BackgroundBonusStaysOnItsThreeAbilities()
    {
        foreach (var option in OptionsFor("Soldier"))
            for (int i = 0; i < option.Bonus.Length; i++)
                if (!Soldier.Contains((Ability)i)) Assert.Equal(0, option.Bonus[i]);
    }

    [Fact]
    public void EveryOptionIsPlusTwoPlusOneOrPlusOneAcrossAllThree()
    {
        var options = OptionsFor("Soldier");
        Assert.Equal(7, options.Count); // 3 choices for the +2, 2 for the +1, and +1 on each
        Assert.Equal(7, options.Select(o => string.Join(",", o.Bonus)).Distinct().Count());
        foreach (var option in options)
        {
            var parts = option.Bonus.Where(b => b > 0).OrderByDescending(b => b).ToArray();
            Assert.True(parts.SequenceEqual(new[] { 2, 1 }) || parts.SequenceEqual(new[] { 1, 1, 1 }));
        }
    }

    [Fact]
    public void EveryBackgroundInTheDataHasSevenLegalOptionsOnItsListedAbilities()
    {
        foreach (var bg in GameData.BackgroundList)
        {
            var listed = bg.AbilityScores.Select(Abilities.FromName).Select(a => (int)a!.Value).ToHashSet();
            var options = OptionsFor(bg.Name);
            Assert.Equal(7, options.Count);
            foreach (var option in options)
                for (int i = 0; i < option.Bonus.Length; i++)
                    if (!listed.Contains(i)) Assert.Equal(0, option.Bonus[i]);
        }
    }
}
