using Cothik.Core;

namespace Cothik.Core.Tests;

public class RulesTests
{
    static Character Fighter()
    {
        var c = new Character { ClassName = "Fighter" };
        c.Set(Ability.Str, 16);
        c.Set(Ability.Dex, 14);
        c.SkillProficiencies.Add("Athletics");
        c.Weapons.Add(new Weapon { Name = "Longsword", DamageDice = "1d8", UsesDex = false, Proficient = true });
        return c;
    }

    [Fact]
    public void ModifiersMatchTable()
    {
        Assert.Equal(-5, Rules.AbilityMod(1));
        Assert.Equal(-1, Rules.AbilityMod(8));
        Assert.Equal(0, Rules.AbilityMod(10));
        Assert.Equal(0, Rules.AbilityMod(11));
        Assert.Equal(3, Rules.AbilityMod(16));
        Assert.Equal(10, Rules.AbilityMod(30));
    }

    [Fact]
    public void WeaponAttackBonusUsesRightAbilityAndProficiency()
    {
        var c = Fighter(); // STR 16 (+3), DEX 14 (+2), level 1 (proficiency +2)
        var sword = c.Weapons[0];
        Assert.Equal(5, Rules.WeaponAttackBonus(c, sword));
        sword.Proficient = false;
        Assert.Equal(3, Rules.WeaponAttackBonus(c, sword));
        sword.UsesDex = true;
        Assert.Equal(2, Rules.WeaponAttackBonus(c, sword));
    }

    [Fact]
    public void PlayWeaponsComeFromTheChosenKit()
    {
        var f = new Character { ClassName = "Fighter" }; // no choice yet = option A
        var a = Rules.PlayWeapons(f).Select(w => w.Name).ToList();
        Assert.Equal(new[] { "Greatsword", "Flail", "Javelin" }, a);

        f.StartingKit = "B";
        var b = Rules.PlayWeapons(f).Select(w => w.Name).ToList();
        Assert.Equal(new[] { "Scimitar", "Shortsword", "Longbow" }, b);

        f.StartingKit = "C"; // gold instead of gear
        Assert.Equal(new[] { "Unarmed Strike" }, Rules.PlayWeapons(f).Select(w => w.Name).ToArray());

        var rogue = Rules.PlayWeapons(new Character { ClassName = "Rogue" });
        Assert.Contains(rogue, w => w.Name == "Dagger" && w.UsesDex);
        Assert.Equal(rogue.Count, rogue.Select(w => w.Name).Distinct().Count());

        var own = Fighter(); // a hand-added Longsword replaces the kit
        Assert.Single(Rules.PlayWeapons(own));
    }

    [Fact]
    public void ProficiencyAndXp()
    {
        int[] levels = { 1, 4, 5, 8, 9, 12, 13, 16, 17, 20 };
        int[] expected = { 2, 2, 3, 3, 4, 4, 5, 5, 6, 6 };
        Assert.Equal(expected, levels.Select(Rules.ProficiencyBonus).ToArray());
        Assert.Equal(1, Rules.LevelForXp(0));
        Assert.Equal(1, Rules.LevelForXp(299));
        Assert.Equal(2, Rules.LevelForXp(300));
        Assert.Equal(20, Rules.LevelForXp(355000));
    }

    [Fact]
    public void HitPoints()
    {
        var c = new Character { ClassName = "Wizard" };
        c.Set(Ability.Con, 14);
        Assert.Equal(6 + 2, Rules.MaxHp(c));
        c.Level = 3;
        Assert.Equal(8 + 2 * (4 + 2), Rules.MaxHp(c)); // fixed value for a d6 is 4
        c.HpRolls = new List<int> { 6, 1 };
        Assert.Equal(8 + (6 + 2) + (1 + 2), Rules.MaxHp(c));
        Assert.Equal(new[] { 7, 6, 5, 4 }, new[] { 12, 10, 8, 6 }.Select(Rules.FixedHpPerLevel).ToArray());
    }

    [Fact]
    public void ZeroHpIsKeptAndNewCharacterStartsFull()
    {
        var c = new Character { ClassName = "Fighter" };
        Assert.Null(c.CurrentHp);
        Assert.Equal(Rules.MaxHp(c), Rules.CurrentHp(c));
        c.CurrentHp = 0;
        Assert.Equal(0, Rules.CurrentHp(c));
        c.CurrentHp = 999;
        Assert.Equal(Rules.MaxHp(c), Rules.CurrentHp(c));
    }

    [Fact]
    public void Concentration()
    {
        Assert.Equal(10, Rules.ConcentrationDc(4));
        Assert.Equal(15, Rules.ConcentrationDc(30));
        Assert.Equal(30, Rules.ConcentrationDc(200));
    }

    [Fact]
    public void FighterSavesUseProficiency()
    {
        var c = Fighter();
        Assert.Equal(5, Rules.SaveBonus(c, Ability.Str));
        Assert.Equal(2, Rules.SaveBonus(c, Ability.Dex));
    }

    [Fact]
    public void SignedFormatting()
    {
        Assert.Equal("+0", Rules.Signed(0));
        Assert.Equal("+5", Rules.Signed(5));
        Assert.Equal("-2", Rules.Signed(-2));
    }

    [Fact]
    public void AthleticsCheckText()
    {
        var p = Advisor.SkillCheck(Fighter(), "Athletics");
        Assert.Contains("+5", p.Then);
        Assert.Equal("Roll one d20", p.Roll);
    }

    [Fact]
    public void WeaponAttackText()
    {
        var f = Fighter();
        var p = Advisor.WeaponAttack(f, f.Weapons[0]);
        Assert.Contains("+5 to hit", p.Roll);
        Assert.Contains("1d8", p.Roll);
        Assert.Contains("+3", p.Roll);
    }

    [Fact]
    public void OnlyDeathSaveForcesItsDetailOpen()
    {
        // The app collapses roll details by default; the death-save rules (natural 1 / natural 20) must never be hidden.
        Assert.True(Advisor.DeathSave().ExpandDetails);
        Assert.NotEmpty(Advisor.DeathSave().Tips);
        Assert.False(Advisor.SkillCheck(Fighter(), "Athletics").ExpandDetails);
        Assert.False(Advisor.Initiative(Fighter()).ExpandDetails);
    }

    [Fact]
    public void WeaponAttackWithBlankWeaponDoesNotThrow()
    {
        // A weapon with no name or dice typed in yet must still produce a usable prompt.
        var p = Advisor.WeaponAttack(new Character(), new Weapon());
        Assert.Contains("weapon dice", p.Roll);
    }

    [Fact]
    public void DataLoadsAndSpellPromptsWork()
    {
        Assert.Equal(12, GameData.Classes.Count);
        Assert.True(GameData.Spells.Count > 300);
        var fb = GameData.FindSpell("Fireball");
        Assert.NotNull(fb);
        Assert.Equal(3, fb!.Level);
        Assert.Equal("Dexterity", fb.Save);
        var w = new Character { ClassName = "Wizard" };
        w.Set(Ability.Int, 16); // DC = 8 + 3 + 2
        Assert.Contains("DC 13", Advisor.SpellPrompt(w, fb).Then);
        Assert.NotEmpty(GameData.SearchSpells("Wizard", 0, ""));
        Assert.Equal(GameData.Spells.Count, GameData.SearchSpells("All", null, "").Count);
    }

    [Fact]
    public void CharacterJsonRoundTripAndMissingFields()
    {
        var c = Fighter();
        c.Name = "Aria";
        c.CurrentHp = 0;
        var back = CharacterStore.FromJson(CharacterStore.ToJson(c));
        Assert.NotNull(back);
        Assert.Equal("Aria", back!.Name);
        Assert.Equal(0, back.CurrentHp);
        Assert.Equal(16, back.Get(Ability.Str));
        Assert.Single(back.Weapons);

        var partial = CharacterStore.FromJson("{\"name\":\"Old save\",\"level\":4}");
        Assert.NotNull(partial);
        Assert.Equal("Old save", partial!.Name);
        Assert.Equal(4, partial.Level);
        Assert.Equal(6, partial.Scores.Length);
        Assert.Null(CharacterStore.FromJson("not json"));
    }

    [Fact]
    public void PickerListsAreComplete()
    {
        Assert.Equal(10, Rules.Species.Length);
        Assert.Equal(16, Rules.Backgrounds.Length);
        Assert.Equal(Rules.Species.Length, Rules.Species.Distinct().Count());
        Assert.Equal(Rules.Backgrounds.Length, Rules.Backgrounds.Distinct().Count());
    }

    [Fact]
    public void EveryWeaponUsesADiceChoiceTheFormOffers()
    {
        Assert.Equal(Rules.WeaponList.Length, Rules.WeaponList.Select(w => w.Name).Distinct().Count());
        foreach (var w in Rules.WeaponList) Assert.Contains(w.Dice, Rules.DamageDice);
    }

    [Fact]
    public void WeaponDefaults()
    {
        Assert.Equal("2d6", Rules.FindWeapon("greatsword")!.Dice);
        Assert.True(Rules.FindWeapon("Rapier")!.UsesDexByDefault);
        Assert.True(Rules.FindWeapon("Longbow")!.UsesDexByDefault);
        Assert.False(Rules.FindWeapon("Longsword")!.UsesDexByDefault);
        Assert.Null(Rules.FindWeapon("Nope"));
        var wizard = new Character { ClassName = "Wizard" };
        Assert.True(Rules.WeaponDefaultProficient(wizard, Rules.FindWeapon("Dagger")!));
        Assert.False(Rules.WeaponDefaultProficient(wizard, Rules.FindWeapon("Longsword")!));
        var fighter = new Character { ClassName = "Fighter" };
        Assert.True(Rules.WeaponDefaultProficient(fighter, Rules.FindWeapon("Longsword")!));
    }
}
