using Cothik.Core;

namespace Cothik.Core.Tests;

public class FeatureTests
{
    [Fact]
    public void EveryClassFeatureHasASummary()
    {
        foreach (var k in GameData.Classes)
            foreach (var f in k.Features!)
                Assert.True(f.Summary.Length > 10, $"{k.Name} {f.Name} has no summary");
        Assert.Equal(138, GameData.Classes.Sum(k => k.Features!.Count));
    }

    [Fact]
    public void SubclassFeaturesAreListedForTheSrdSubclasses()
    {
        var fighter = GameData.FindClass("Fighter")!;
        Assert.Equal(6, fighter.SubclassFeatures!["Champion"].Count);
        Assert.Equal(48, GameData.Classes.Sum(k => k.SubclassFeatures!.Count)); // all four subclasses of all twelve classes
        var c = new Character { ClassName = "Fighter", Level = 10, Subclass = "Champion" };
        Assert.Contains(Features.SubclassFeatures(c), f => f.Name == "Heroic Warrior");
        Assert.DoesNotContain(Features.SubclassFeatures(c), f => f.Name == "Superior Critical"); // level 15
        // A subclass we have no data for shows a pointer to the book instead of nothing.
        var psi = new Character { ClassName = "Fighter", Level = 10, Subclass = "Homebrew Warrior" };
        Assert.Contains(Features.Sections(psi), s => s.Lines.Any(l => l.Name.Contains("Player's Handbook")));
    }

    [Fact]
    public void LevelUpShowsSubclassFeaturesToo()
    {
        var c = new Character { ClassName = "Fighter", Level = 2, Subclass = "Champion" };
        Assert.Contains(LevelUp.Features(c, 3), f => f.Name == "Improved Critical");
    }

    [Fact]
    public void EveryClassHasATwentyLevelTable()
    {
        foreach (var k in GameData.Classes) Assert.Equal(20, GameData.Progression[k.Name].Count);
        Assert.Equal(20, GameData.Progression["Eldritch Knight"].Count);
    }

    [Fact]
    public void SpeciesAndFeatHitPointBonuses()
    {
        var human = new Character { ClassName = "Fighter", Level = 3, Species = "Human" };
        var dwarf = new Character { ClassName = "Fighter", Level = 3, Species = "Dwarf" };
        Assert.Equal(Rules.MaxHp(human) + 3, Rules.MaxHp(dwarf)); // Dwarven Toughness, +1 per level
        var tough = new Character { ClassName = "Fighter", Level = 3, Species = "Human" };
        tough.Feats.Add("Tough");
        Assert.Equal(Rules.MaxHp(human) + 6, Rules.MaxHp(tough)); // +2 per level
        var farmer = new Character { ClassName = "Fighter", Level = 3, Species = "Human", Background = "Farmer" };
        Assert.Equal(Rules.MaxHp(human) + 6, Rules.MaxHp(farmer)); // the Origin feat counts
    }

    [Fact]
    public void BackgroundFeatCountsAndAlertAddsProficiencyToInitiative()
    {
        var c = new Character { ClassName = "Rogue", Level = 5, Background = "Criminal" };
        c.Set(Ability.Dex, 14);
        Assert.True(Features.HasFeat(c, "Alert"));
        Assert.Equal(2 + 3, Rules.InitiativeBonus(c));
        var other = new Character { ClassName = "Rogue", Level = 5, Background = "Acolyte" };
        other.Set(Ability.Dex, 14);
        Assert.Equal(2, Rules.InitiativeBonus(other));
        Assert.True(Features.HasFeat(other, "Magic Initiate")); // "Magic Initiate (Cleric)"
    }

    [Fact]
    public void BackgroundSkillsAreGrantedAutomatically()
    {
        var c = new Character { ClassName = "Fighter", Background = "Acolyte" };
        Assert.True(Rules.HasSkill(c, "Insight"));
        Assert.True(Rules.HasSkill(c, "Religion"));
        Assert.False(Rules.HasSkill(c, "Athletics"));
        c.ExtraSkills.Add("Athletics");
        Assert.True(Rules.HasSkill(c, "Athletics"));
    }

    [Fact]
    public void ExpertiseDoublesAndJackOfAllTradesHalves()
    {
        var rogue = new Character { ClassName = "Rogue", Level = 5 };
        rogue.Set(Ability.Dex, 16);
        rogue.SkillProficiencies.Add("Stealth");
        Assert.Equal(3 + 3, Rules.SkillBonus(rogue, "Stealth"));
        rogue.Expertise.Add("Stealth");
        Assert.Equal(3 + 6, Rules.SkillBonus(rogue, "Stealth"));
        rogue.Expertise.Add("Acrobatics"); // no proficiency, so no Expertise
        Assert.Equal(3, Rules.SkillBonus(rogue, "Acrobatics"));
        Assert.Equal(2, Rules.ExpertiseAllowed(rogue));
        rogue.Level = 6;
        Assert.Equal(4, Rules.ExpertiseAllowed(rogue));

        var bard = new Character { ClassName = "Bard", Level = 5 }; // proficiency +3, half rounds down to 1
        bard.Set(Ability.Dex, 14);
        Assert.Equal(2 + 1, Rules.SkillBonus(bard, "Acrobatics"));
        bard.Level = 1;
        Assert.Equal(2, Rules.SkillBonus(bard, "Acrobatics"));
        Assert.Equal(1, new[] { "Wizard" }.Select(n => Rules.ExpertiseAllowed(new Character { ClassName = n, Level = 2 })).Single());
    }

    [Fact]
    public void WizardScholarIsLimitedToKnowledgeSkills()
    {
        var w = new Character { ClassName = "Wizard", Level = 2 };
        w.SkillProficiencies.AddRange(new[] { "Arcana", "Perception" });
        Assert.Equal(new[] { "Arcana" }, Rules.ExpertiseOptions(w));
    }

    [Fact]
    public void SavingThrowSources()
    {
        var monk = new Character { ClassName = "Monk", Level = 14 };
        Assert.True(Abilities.All.All(a => Rules.SaveProficient(monk, a)));
        var rogue = new Character { ClassName = "Rogue", Level = 15 };
        Assert.True(Rules.SaveProficient(rogue, Ability.Wis));
        Assert.True(Rules.SaveProficient(rogue, Ability.Dex));
        Assert.False(Rules.SaveProficient(rogue, Ability.Str));
        var pal = new Character { ClassName = "Paladin", Level = 6 };
        pal.Set(Ability.Cha, 16);
        pal.Set(Ability.Str, 10);
        Assert.Equal(3, Rules.SaveBonus(pal, Ability.Str)); // Aura of Protection
        Conditions.Toggle(pal, "Incapacitated");
        Assert.Equal(0, Rules.SaveBonus(pal, Ability.Str));
    }

    [Fact]
    public void ResilientAddsASaveProficiency()
    {
        var c = new Character { ClassName = "Wizard", Level = 4 };
        c.Set(Ability.Con, 10);
        c.Set(Ability.Dex, 10);
        int before = Rules.SaveBonus(c, Ability.Dex);
        LevelUp.AddFeat(c, "Resilient (Dexterity)");
        Assert.Equal(before + 2, Rules.SaveBonus(c, Ability.Dex));
        Assert.Contains("Resilient", c.Feats.Single());
        LevelUp.RemoveFeat(c, "Resilient (Dexterity)");
        Assert.Equal(before, Rules.SaveBonus(c, Ability.Dex));
        Assert.Empty(c.Feats);
    }

    [Fact]
    public void ExtraSkillSlotsComeFromSpeciesFeatsAndSubclass()
    {
        Assert.Equal(1, Rules.ExtraSkillSlots(new Character { ClassName = "Fighter", Species = "Human" }));
        Assert.Equal(1, Rules.ExtraSkillSlots(new Character { ClassName = "Fighter", Species = "Elf" }));
        var skilled = new Character { ClassName = "Fighter", Species = "Dwarf", Background = "Charlatan" }; // Skilled
        Assert.Equal(3, Rules.ExtraSkillSlots(skilled));
        Assert.Equal(1, Rules.ExtraSkillSlots(new Character { ClassName = "Barbarian", Level = 3, Species = "Dwarf" })); // Primal Knowledge
    }

    [Fact]
    public void ResistancesComeFromSpeciesAndChoice()
    {
        Assert.Equal(new[] { "Poison" }, Features.Resistances(new Character { Species = "Dwarf" }));
        Assert.Equal(new[] { "Fire" }, Features.Resistances(new Character { Species = "Tiefling", SpeciesChoice = "Infernal" }));
        Assert.Equal(new[] { "Cold" }, Features.Resistances(new Character { Species = "Dragonborn", SpeciesChoice = "White" }));
        Assert.Equal(2, Features.Resistances(new Character { Species = "Aasimar" }).Count);
    }

    [Fact]
    public void ClassNumbers()
    {
        Assert.Equal(1, Features.AttacksPerAction(new Character { ClassName = "Fighter", Level = 4 }));
        Assert.Equal(2, Features.AttacksPerAction(new Character { ClassName = "Fighter", Level = 5 }));
        Assert.Equal(3, Features.AttacksPerAction(new Character { ClassName = "Fighter", Level = 11 }));
        Assert.Equal(4, Features.AttacksPerAction(new Character { ClassName = "Fighter", Level = 20 }));
        Assert.Equal(2, Features.AttacksPerAction(new Character { ClassName = "Monk", Level = 5 }));
        Assert.Equal(1, Features.AttacksPerAction(new Character { ClassName = "Wizard", Level = 20 }));
        Assert.Equal(3, Features.SneakAttackDice(new Character { ClassName = "Rogue", Level = 5 }));
        Assert.Equal(2, Features.RageDamage(new Character { ClassName = "Barbarian", Level = 1 }));
        Assert.Equal(3, Features.RageDamage(new Character { ClassName = "Barbarian", Level = 9 }));
        Assert.Equal(8, Features.MartialArtsDie(new Character { ClassName = "Monk", Level = 5 }));
    }

    [Fact]
    public void FeaturesPageSections()
    {
        var c = new Character { ClassName = "Fighter", Level = 3, Subclass = "Champion", Species = "Elf", SpeciesChoice = "Wood Elf", Background = "Criminal" };
        var sections = Features.Sections(c);
        Assert.Equal("Fighter features", sections[0].Title);
        Assert.Contains(sections, s => s.Title == "Champion");
        Assert.Contains(sections, s => s.Title == "Elf" && s.Lines[0].Name.Contains("Wood Elf"));
        Assert.Contains(sections, s => s.Title == "Feats" && s.Lines.Any(l => l.Name == "Alert"));
    }
}

public class ChoiceTests
{
    [Fact]
    public void FightingStylesAreCountedPerClassAndSubclass()
    {
        Assert.Equal(1, Features.FightingStylesAllowed(new Character { ClassName = "Fighter", Level = 1 }));
        Assert.Equal(0, Features.FightingStylesAllowed(new Character { ClassName = "Paladin", Level = 1 }));
        Assert.Equal(1, Features.FightingStylesAllowed(new Character { ClassName = "Paladin", Level = 2 }));
        Assert.Equal(2, Features.FightingStylesAllowed(new Character { ClassName = "Fighter", Level = 7, Subclass = "Champion" }));
        var c = new Character { ClassName = "Fighter", Level = 7, Subclass = "Champion", FightingStyle = "Defense;Dueling" };
        Assert.Equal(2, Features.FightingStyles(c).Count);
        Assert.True(Features.HasFeat(c, "Dueling"));
        Assert.True(Features.HasFeat(c, "Defense"));
    }

    [Fact]
    public void HumanVersatileFeatCounts()
    {
        var c = new Character { ClassName = "Fighter", Species = "Human", SpeciesFeat = "Tough", Level = 2 };
        Assert.True(Features.HasFeat(c, "Tough"));
        Assert.Equal(Rules.MaxHp(new Character { ClassName = "Fighter", Species = "Human", Level = 2 }) + 4, Rules.MaxHp(c));
    }
}

public class SubclassDataTests
{
    [Fact]
    public void EverySubclassHasFeaturesAtValidLevels()
    {
        foreach (var k in GameData.Classes)
            foreach (var sub in k.Subclasses!)
            {
                Assert.True(k.SubclassFeatures!.ContainsKey(sub), $"{k.Name}: {sub} has no features");
                var list = k.SubclassFeatures[sub];
                Assert.True(list.Count >= 4, $"{sub} has {list.Count} features");
                Assert.True(list.All(f => f.Level >= 3 && f.Level <= 20 && f.Name.Length > 0 && f.Summary.Length > 15), $"{sub} has a bad feature");
                Assert.True(list.Min(f => f.Level) == 3, $"{sub} should start at level 3");
            }
    }

    [Fact]
    public void UncheckedSubclassesAreFlaggedAndTheRestAreNot()
    {
        var flagged = GameData.Classes.SelectMany(k => k.UnverifiedSubclasses ?? new List<string>()).OrderBy(x => x).ToList();
        Assert.Equal(new[] { "Aberrant Sorcery", "Circle of the Stars", "Clockwork Sorcery", "Fey Wanderer", "Path of the Zealot", "Psi Warrior", "Soulknife", "Warrior of Mercy" }, flagged);
        var c = new Character { ClassName = "Fighter", Level = 3, Subclass = "Psi Warrior" };
        Assert.Contains(Features.Sections(c), s => s.Lines.Any(l => l.Name == "Check these in your book"));
        var champion = new Character { ClassName = "Fighter", Level = 3, Subclass = "Champion" };
        Assert.DoesNotContain(Features.Sections(champion), s => s.Lines.Any(l => l.Name == "Check these in your book"));
    }

    [Fact]
    public void SubclassResourcesFollowTheirRules()
    {
        var bm = new Character { ClassName = "Fighter", Level = 7, Subclass = "Battle Master" };
        Assert.Equal(5, LimitedUse.For(bm).First(r => r.Id == "superiority-dice").Max);
        bm.Level = 3;
        Assert.Equal(4, LimitedUse.For(bm).First(r => r.Id == "superiority-dice").Max);
        bm.Level = 15;
        Assert.Equal(6, LimitedUse.For(bm).First(r => r.Id == "superiority-dice").Max);

        var light = new Character { ClassName = "Cleric", Level = 3, Subclass = "Light Domain" };
        light.Set(Ability.Wis, 16);
        var flare = LimitedUse.For(light).First(r => r.Id == "warding-flare");
        Assert.Equal(3, flare.Max);
        Assert.Equal("long", flare.Refresh);
        light.Level = 6;
        Assert.Equal("short", LimitedUse.For(light).First(r => r.Id == "warding-flare").Refresh); // returns on a Short Rest from level 6

        var celestial = new Character { ClassName = "Warlock", Level = 5, Subclass = "Celestial Patron" };
        Assert.Equal(6, LimitedUse.For(celestial).First(r => r.Id == "healing-light").Max); // 1 + level
        var diviner = new Character { ClassName = "Wizard", Level = 14, Subclass = "Diviner" };
        Assert.Equal(3, LimitedUse.For(diviner).First(r => r.Id == "portent-dice").Max);
        diviner.Level = 3;
        Assert.Equal(2, LimitedUse.For(diviner).First(r => r.Id == "portent-dice").Max);
        Assert.DoesNotContain(LimitedUse.For(new Character { ClassName = "Wizard", Level = 3, Subclass = "Evoker" }), r => r.Id == "portent-dice");
    }

    [Fact]
    public void SubclassNumbersReachTheRolls()
    {
        // Valor bards attack twice from level 6.
        var valor = new Character { ClassName = "Bard", Level = 6, Subclass = "College of Valor" };
        Assert.Equal(2, Features.AttacksPerAction(valor));
        Assert.Equal(1, Features.AttacksPerAction(new Character { ClassName = "Bard", Level = 6, Subclass = "College of Lore" }));
        // Dance bards without armour or a shield: 10 + Dex + Cha.
        var dance = new Character { ClassName = "Bard", Level = 3, Subclass = "College of Dance" };
        dance.Set(Ability.Dex, 14); dance.Set(Ability.Cha, 16);
        Assert.Equal(10 + 2 + 3, Gear.ArmorClass(dance).Ac);
        dance.Shield = true;
        Assert.Equal(10 + 2 + 2, Gear.ArmorClass(dance).Ac);
        // Gloom Stalkers add Wisdom to Initiative and gain Wisdom save proficiency at 7.
        var gloom = new Character { ClassName = "Ranger", Level = 7, Subclass = "Gloom Stalker" };
        gloom.Set(Ability.Dex, 14); gloom.Set(Ability.Wis, 16);
        Assert.Equal(2 + 3, Rules.InitiativeBonus(gloom));
        Assert.True(Rules.SaveProficient(gloom, Ability.Wis));
        gloom.Level = 6;
        Assert.False(Rules.SaveProficient(gloom, Ability.Wis));
        Assert.Contains(Advisor.Initiative(new Character { ClassName = "Rogue", Level = 3, Subclass = "Assassin" }).Tips, t => t.StartsWith("Assassinate"));
    }

    [Fact]
    public void MartialArtsNeedsNoArmourOrShield()
    {
        var m = new Character { ClassName = "Monk", Level = 5 };
        m.Set(Ability.Dex, 16);
        var unarmed = new Weapon { Name = "Unarmed Strike", DamageDice = "1", Proficient = true };
        Assert.Equal("1d8", Gear.DamageDice(m, unarmed));
        m.Shield = true;
        Assert.Equal("1", Gear.DamageDice(m, unarmed));
        Assert.Equal(Ability.Str, Gear.AttackAbility(m, unarmed));
        m.Shield = false;
        m.Armor = "Leather Armor";
        Assert.Equal("1", Gear.DamageDice(m, unarmed));
    }

    [Fact]
    public void ThirdCasterTablesMatchTheBook()
    {
        var ek = new Character { ClassName = "Fighter", Level = 16, Subclass = "Eldritch Knight" };
        Assert.Equal(new[] { 4, 3, 3, 0, 0, 0, 0, 0, 0 }, SpellBook.Slots(ek));
        ek.Level = 19;
        Assert.Equal(new[] { 4, 3, 3, 1, 0, 0, 0, 0, 0 }, SpellBook.Slots(ek));
        Assert.Equal(11, SpellBook.PreparedAllowed(new Character { ClassName = "Rogue", Level = 17, Subclass = "Arcane Trickster" }));
    }
}
