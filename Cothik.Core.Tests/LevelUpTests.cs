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
        // A Wizard prepares one more spell at every level, so each level has a spells step.
        Assert.Equal(new[] { LevelStep.HitPoints, LevelStep.Spells }, LevelUp.Steps(new Character { ClassName = "Wizard", Subclass = "x" }, 6));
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

public class LevelUpPatchTests
{
    static Character Make(string cls, int level, params (Ability, int)[] scores)
    {
        var c = new Character { ClassName = cls, Level = level };
        foreach (var (a, v) in scores) c.Set(a, v);
        return c;
    }

    [Fact]
    public void LevelNineteenIsAnEpicBoon()
    {
        Assert.True(LevelUp.IsEpicBoonLevel(19));
        Assert.False(LevelUp.IsEpicBoonLevel(16));
        Assert.Contains("Boon of Combat Prowess", LevelUp.EpicBoonFeats());
        var c = Make("Fighter", 18, (Ability.Str, 20));
        LevelUp.Apply(c, 19, null, new[] { (Ability.Str, 1) }, "Boon of Combat Prowess", null, LevelUp.EpicMaxScore);
        Assert.Equal(21, c.Get(Ability.Str));
        var d = Make("Fighter", 18, (Ability.Str, 20));
        LevelUp.Apply(d, 19, null, new[] { (Ability.Str, 1) }, null, null); // a normal increase still stops at 20
        Assert.Equal(20, d.Get(Ability.Str));
    }

    [Fact]
    public void CapstonesRaiseScoresToAtMost25()
    {
        var b = Make("Barbarian", 19, (Ability.Str, 20), (Ability.Con, 18));
        LevelUp.Apply(b, 20, null, new (Ability, int)[0], null, null);
        Assert.Equal(24, b.Get(Ability.Str));
        Assert.Equal(22, b.Get(Ability.Con));
        var high = Make("Barbarian", 19, (Ability.Str, 23), (Ability.Con, 25));
        LevelUp.Apply(high, 20, null, new (Ability, int)[0], null, null);
        Assert.Equal(25, high.Get(Ability.Str));
        Assert.Equal(25, high.Get(Ability.Con));
        var m = Make("Monk", 19, (Ability.Dex, 20), (Ability.Wis, 16));
        LevelUp.Apply(m, 20, null, new (Ability, int)[0], null, null);
        Assert.Equal(24, m.Get(Ability.Dex));
        Assert.Equal(20, m.Get(Ability.Wis));
        var other = Make("Fighter", 19, (Ability.Str, 20));
        LevelUp.Apply(other, 20, null, new (Ability, int)[0], null, null);
        Assert.Equal(20, other.Get(Ability.Str));
    }

    [Fact]
    public void ItemScoresRaiseTheWorkingScoreButNotTheBase()
    {
        var c = Make("Fighter", 3, (Ability.Str, 12));
        c.ItemScores[(int)Ability.Str] = 19; // Gauntlets of Ogre Power
        Assert.Equal(19, c.Get(Ability.Str));
        Assert.Equal(12, c.Raw(Ability.Str));
        c.ItemScores[(int)Ability.Str] = 8; // lower than the character's own score: no effect
        Assert.Equal(12, c.Get(Ability.Str));
        c.ItemScores[(int)Ability.Str] = 19;
        LevelUp.Apply(c, 4, null, new[] { (Ability.Str, 2) }, null, null);
        Assert.Equal(14, c.Raw(Ability.Str)); // the item score is never baked into the saved score
        Assert.Equal(19, c.Get(Ability.Str));
    }

    [Fact]
    public void CastersGetASpellsStepWhenCountsGrow()
    {
        var cleric = Make("Cleric", 2);
        Assert.Contains(LevelStep.Spells, LevelUp.Steps(cleric, 3)); // 2nd-level slots open
        Assert.DoesNotContain(LevelStep.Spells, LevelUp.Steps(Make("Fighter", 2), 3));
        var ek = new Character { ClassName = "Fighter", Level = 2, Subclass = "Eldritch Knight" };
        Assert.Contains(LevelStep.Spells, LevelUp.Steps(ek, 3));
    }

    [Fact]
    public void FeatsAreOrganisedByCategory()
    {
        Assert.True(LevelUp.GeneralFeats().Count >= 30);
        Assert.DoesNotContain("Ability Score Improvement", LevelUp.GeneralFeats());
        Assert.Contains("Alert", GameData.Feats.Where(f => f.Category == "Origin").Select(f => f.Name));
        Assert.True(GameData.Feats.Where(f => f.Category == "General" && f.Name != "Ability Score Improvement").All(f => f.Effects.AsiAny));
    }
}

public class ScoreBuildTests
{
    [Fact]
    public void PointBuyCostsAndBudget()
    {
        Assert.Equal(0, CharacterBuild.PointCost(8));
        Assert.Equal(5, CharacterBuild.PointCost(13));
        Assert.Equal(7, CharacterBuild.PointCost(14));
        Assert.Equal(9, CharacterBuild.PointCost(15));
        var c = new Character { ClassName = "Fighter", Background = "Soldier" };
        CharacterBuild.UsePointBuy(c);
        Assert.True(CharacterBuild.IsPointBuy(c));
        Assert.Equal(27, CharacterBuild.PointsLeft(c));
        Assert.True(CharacterBuild.SetPointBuy(c, Ability.Str, 15));
        Assert.True(CharacterBuild.SetPointBuy(c, Ability.Dex, 15));
        Assert.True(CharacterBuild.SetPointBuy(c, Ability.Con, 15));
        Assert.Equal(0, CharacterBuild.PointsLeft(c));
        Assert.False(CharacterBuild.SetPointBuy(c, Ability.Wis, 9)); // nothing left to spend
        Assert.False(CharacterBuild.SetPointBuy(c, Ability.Int, 16)); // above 15
        Assert.False(CharacterBuild.SetPointBuy(c, Ability.Int, 7));
        Assert.True(CharacterBuild.SetPointBuy(c, Ability.Str, 8)); // gives 9 points back
        Assert.Equal(9, CharacterBuild.PointsLeft(c));
    }

    [Fact]
    public void PointBuyKeepsTheBackgroundBonusOnTop()
    {
        var c = new Character { ClassName = "Fighter", Background = "Soldier" };
        CharacterBuild.UsePointBuy(c);
        int bonusTotal = c.BonusScores!.Sum();
        Assert.Equal(3, bonusTotal);
        CharacterBuild.SetPointBuy(c, Ability.Str, 15);
        Assert.Equal(15 + c.BonusScores![(int)Ability.Str], c.Get(Ability.Str));
    }

    [Fact]
    public void ManualScoresAreFree()
    {
        var c = new Character { ClassName = "Fighter", Background = "Soldier" };
        CharacterBuild.UseArray(c);
        Assert.Equal("array", c.ScoreMode);
        CharacterBuild.UseManual(c);
        Assert.True(CharacterBuild.IsManual(c));
        Assert.Null(c.BaseScores);
        c.Set(Ability.Str, 18);
        Assert.Equal(18, c.Get(Ability.Str));
        Assert.True(CharacterBuild.IsManual(new Character())); // old saves with no build are manual
    }
}

public class LibraryTests
{
    static string Temp() => Path.Combine(Path.GetTempPath(), "cothik-test-" + Guid.NewGuid().ToString("N")[..8]);

    [Fact]
    public void CreateListLoadSwitchAndDelete()
    {
        var dir = Temp();
        var lib = new CharacterLibrary(dir);
        var a = lib.Create(new Character { Name = "Nuadyr", ClassName = "Monk", Level = 3 });
        var b = lib.Create(new Character { Name = "Maenyth", ClassName = "Druid", Level = 2 });
        Assert.Equal(2, lib.List().Count);
        lib.CurrentId = b;
        Assert.Equal(b, lib.CurrentId);
        Assert.Equal("Nuadyr", lib.Load(a)!.Name);
        var edited = lib.Load(a)!;
        edited.Gp = 40;
        lib.Save(a, edited);
        Assert.Equal(40, lib.Load(a)!.Gp);
        Assert.True(lib.Delete(b));
        Assert.Null(lib.CurrentId);
        Assert.Single(lib.List());
        Assert.False(lib.Delete("../etc/passwd"));
        Assert.Null(lib.Load("../x"));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void ExportAndImportRoundTrip()
    {
        var dir = Temp();
        var lib = new CharacterLibrary(dir);
        var c = new Character { Name = "Nuadyr the Bold", ClassName = "Monk", Level = 3, Gp = 12 };
        c.Inventory.Add(new InventoryItem { Name = "Rope", Qty = 2 });
        var id = lib.Create(c);
        var text = lib.Export(id)!;
        Assert.Equal("Nuadyr-the-Bold.cothik.json", CharacterLibrary.ExportFileName(c));
        var other = new CharacterLibrary(Temp());
        var imported = other.Import(text)!;
        var back = other.Load(imported)!;
        Assert.Equal("Nuadyr the Bold", back.Name);
        Assert.Equal(2, back.Inventory.Single().Qty);
        Assert.Equal(12, back.Gp);
        Assert.Null(other.Import("not a character"));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void OldSingleFileSaveMovesIntoTheLibrary()
    {
        var dir = Temp();
        Directory.CreateDirectory(dir);
        var legacy = Path.Combine(dir, "character.json");
        File.WriteAllText(legacy, CharacterStore.ToJson(new Character { Name = "Old save", ClassName = "Rogue", Level = 4 }));
        var lib = new CharacterLibrary(Path.Combine(dir, "characters"));
        var id = lib.MigrateLegacy(legacy);
        Assert.NotNull(id);
        Assert.Equal(id, lib.CurrentId);
        Assert.Equal("Old save", lib.Load(id!)!.Name);
        Assert.False(File.Exists(legacy));
        Assert.Null(lib.MigrateLegacy(legacy)); // nothing left to move
        Directory.Delete(dir, true);
    }

    [Fact]
    public void NewFieldsSurviveSavingAndOldSavesStillLoad()
    {
        var c = new Character { Name = "Full", ClassName = "Cleric", Level = 5, Armor = "Chain Mail", Shield = true, TempHp = 3, Exhaustion = 1 };
        c.Conditions.Add("Prone");
        c.SlotsUsed[1] = 2;
        c.PreparedSpells.Add("Bless");
        c.ResourceUsed["channel-divinity"] = 1;
        c.ItemScores[0] = 19;
        var back = CharacterStore.FromJson(CharacterStore.ToJson(c))!;
        Assert.Equal("Chain Mail", back.Armor);
        Assert.Equal(2, back.SlotsUsed[1]);
        Assert.Equal(1, back.ResourceUsed["channel-divinity"]);
        Assert.Equal(19, back.Get(Ability.Str));
        // A save from the old version has none of the new fields.
        var old = CharacterStore.FromJson("{\"name\":\"Old\",\"class_name\":\"Fighter\",\"level\":3,\"scores\":[16,14,14,10,10,10]}")!;
        Assert.Empty(old.Inventory);
        Assert.Equal(9, old.SlotsUsed.Length);
        Assert.Equal(16, old.Get(Ability.Str));
        Assert.True(Gear.ArmorClass(old).Ac >= 10);
    }
}
