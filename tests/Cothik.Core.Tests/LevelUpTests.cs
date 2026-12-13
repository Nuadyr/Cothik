using Cothik.Core;

namespace Cothik.Core.Tests;

public class LevelUpTests
{
    static Character Make(string cls, int str = 10, int dex = 10, int con = 10, int intel = 10)
    {
        var c = new Character { ClassName = cls };
        c.Set(Ability.Str, str);
        c.Set(Ability.Dex, dex);
        c.Set(Ability.Con, con);
        c.Set(Ability.Int, intel);
        return c;
    }

    [Fact]
    public void LevelUpIsPendingOnlyWhenXpReachesTheNextThreshold()
    {
        var c = Make("Fighter");
        c.Xp = 299;
        Assert.False(LevelUp.Pending(c));
        c.Xp = 300;
        Assert.True(LevelUp.Pending(c));
        c.Level = 20;
        c.Xp = 355000;
        Assert.False(LevelUp.Pending(c));
    }

    [Fact]
    public void StepsDependOnClassLevelAndWhatIsAlreadyChosen()
    {
        var f = Make("Fighter");
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Features }, LevelUp.Steps(f, 2)); // Action Surge, Tactical Mind
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Subclass }, LevelUp.Steps(f, 3));
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Asi, LevelStep.Subclass }, LevelUp.Steps(f, 4)); // still no subclass

        f.Subclass = "Champion";
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Asi }, LevelUp.Steps(f, 4));
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Asi }, LevelUp.Steps(f, 6)); // Fighters get an extra improvement at 6
        Assert.Equal(new[] { LevelStep.HitPoints }, LevelUp.Steps(new Character { ClassName = "Wizard", Subclass = "x" }, 6));
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Asi }, LevelUp.Steps(new Character { ClassName = "Rogue", Subclass = "x" }, 10));
    }

    [Fact]
    public void AsiSuggestionFollowsTheCharactersOwnScores()
    {
        // Even main score: +2 straight into it.
        Assert.Equal(new[] { (Ability.Str, 2) }, LevelUp.SuggestAsi(Make("Fighter", str: 16, dex: 14)).Picks.ToArray());
        // Fighter's main abilities are Strength OR Dexterity: whichever the player made higher wins.
        Assert.Equal(Ability.Dex, LevelUp.SuggestAsi(Make("Fighter", str: 12, dex: 16)).Picks[0].Ability);
        // Odd main score: +1 there, +1 to an odd secondary score (Con 13 here).
        Assert.Equal(new[] { (Ability.Str, 1), (Ability.Con, 1) }, LevelUp.SuggestAsi(Make("Fighter", str: 15, dex: 14, con: 13)).Picks.ToArray());
        // Wizard at 19: +1 to reach 20, +1 to Constitution.
        Assert.Equal(new[] { (Ability.Int, 1), (Ability.Con, 1) }, LevelUp.SuggestAsi(Make("Wizard", intel: 19)).Picks.ToArray());
        // Main ability maxed: help Hit Points instead.
        Assert.Equal(new[] { (Ability.Con, 2) }, LevelUp.SuggestAsi(Make("Rogue", dex: 20, con: 14)).Picks.ToArray());
        Assert.Equal(new[] { (Ability.Con, 1) }, LevelUp.SuggestAsi(Make("Rogue", dex: 20, con: 19)).Picks.ToArray());
    }

    [Fact]
    public void ApplyingALevelUpdatesLevelXpHpAndScores()
    {
        var c = Make("Fighter", str: 19, con: 14); // level 1: Fighter d10 -> 10 + Con 2 = 12
        Assert.Equal(12, Rules.MaxHp(c));

        Assert.Equal(20, LevelUp.PreviewMaxHp(c, 2, null, Array.Empty<(Ability, int)>()));
        Assert.Equal(1, c.Level); // preview never touches the real character

        LevelUp.Apply(c, 2, null, Array.Empty<(Ability, int)>(), null, null);
        Assert.Equal(2, c.Level);
        Assert.Equal(300, c.Xp);
        Assert.Equal(20, Rules.MaxHp(c));
        Assert.Equal(20, Rules.CurrentHp(c)); // the new Hit Points are available straight away
    }

    [Fact]
    public void RolledHpFeatAndScoreCap()
    {
        var c = Make("Fighter", str: 19, con: 14);
        LevelUp.Apply(c, 4, 3, new[] { (Ability.Str, 2) }, null, "Champion"); // jumps from level 1; gaps use the fixed value
        Assert.Equal(4, c.Level);
        Assert.Equal(20, c.Get(Ability.Str)); // 19 + 2 stops at 20
        Assert.Equal("Champion", c.Subclass);
        Assert.Equal(new List<int> { 6, 6, 3 }, c.HpRolls);

        LevelUp.Apply(c, 5, null, Array.Empty<(Ability, int)>(), "Alert", null);
        Assert.Contains("Alert", c.Feats);
    }
}
