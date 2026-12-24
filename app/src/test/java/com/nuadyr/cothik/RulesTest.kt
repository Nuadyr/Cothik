package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.file.Files

/** Converted from tests/Cothik.Core.Tests/RulesTests.cs, plus PlayTests basics. */
class RulesTest {
    private val dir = Files.createTempDirectory("cothik").toFile()
    private val core = Core(dir) { File("../data/$it").readText() }

    private fun make(cls: String, level: Int = 1, scores: List<Int> = listOf(16, 14, 14, 10, 10, 10), edit: JSONObject.() -> Unit = {}): String {
        val id = core.call("create", mapOf("name" to "Aria", "class" to cls, "species" to "Elf", "background" to "Soldier",
            "scores" to scores.map { it.toString() })).getJSONArray("list").getJSONObject(0).getString("id")
        val f = File(dir, "$id.json")
        f.writeText(JSONObject(f.readText()).put("Level", level).apply(edit).toString())
        return id
    }
    private fun attack(id: String, weapon: String) = core.apply { setGear(id, "Weapons", listOf(weapon)) }.fight(id).attacks.first()

    @Test fun proficiencyByLevel() = assertEquals(listOf(2, 2, 3, 3, 4, 4, 5, 5, 6, 6), listOf(1, 4, 5, 8, 9, 12, 13, 16, 17, 20).map { core.prof(it) })

    @Test fun hitPoints() {
        val id = make("Wizard", scores = listOf(10, 10, 14, 10, 10, 10))
        assertEquals(8, core.play(id).max)
        assertEquals(20, core.play(make("Wizard", 3, listOf(10, 10, 14, 10, 10, 10))).max)
        assertEquals(19, core.play(make("Wizard", 3, listOf(10, 10, 14, 10, 10, 10)) { put("HpRolls", JSONArray(listOf(6, 1))) }).max)
    }

    @Test fun zeroHitPointsIsKeptAndHealingStopsAtMaximum() {
        val id = make("Fighter")
        core.act(id, "damage", "${core.play(id).max}")
        assertEquals(0, core.play(id).hp)
        core.act(id, "heal", "999")
        assertEquals(core.play(id).max, core.play(id).hp)
    }

    @Test fun deathSaves() {
        val id = make("Fighter")
        core.act(id, "damage", "12")
        repeat(3) { core.act(id, "success") }
        assertTrue(core.play(id).stable)
        core.act(id, "damage", "1")
        assertEquals(1, core.play(id).fails)
    }

    @Test fun fighterSavesAndAttack() {
        val id = make("Fighter")
        assertTrue(core.sheet(JSONObject(core.backup(id))).any { it == "Strength 16 (+3) · Save +5 proficient" })
        val sword = attack(id, "Longsword")
        assertEquals(5, sword.hit)
        assertTrue(sword.damage.startsWith("1d8+3"))
    }

    @Test fun rogueAndMonkMartialWeaponsAreLimited() {
        assertEquals(3, attack(make("Rogue"), "Greatsword").hit)
        assertEquals(5, attack(make("Rogue"), "Rapier").hit)
        assertEquals(3, attack(make("Monk"), "Longsword").hit)
        assertEquals(5, attack(make("Monk"), "Scimitar").hit)
    }

    @Test fun arcaneTricksterHasMageHand() {
        val magic = core.magic(make("Rogue", 3) { put("Subclass", "Arcane Trickster") })!!
        assertEquals(3, magic.cantrips)
        assertEquals(listOf("Mage Hand"), magic.mine.map { it.name })
    }

    @Test fun rollsAreInstructionsOnly() {
        assertEquals("Roll one d20, add +5", rollText(5, 0))
        assertEquals("Roll two d20s, use the lower, subtract 2", rollText(-2, 2))
    }

    @Test fun dataLoads() {
        val o = core.call("options")
        assertEquals(listOf(12, 10, 16), listOf("classes", "species", "backgrounds").map { o.getJSONArray(it).length() })
        assertTrue(core.spells.size > 300)
    }

    @Test fun backupRestores() = assertEquals("Aria", core.restore(core.backup(make("Bard"))))

    @Test fun everyClassLevelsToTwenty() = core.call("options").getJSONArray("classes").strings().forEach { cls ->
        val id = make(cls)
        repeat(19) { core.call("level_up", mapOf("id" to id, "a1" to "Strength", "a2" to "Dexterity")) }
        assertTrue(core.sheet(JSONObject(core.backup(id))).first().startsWith("Level 20"))
    }

    @Test fun startingGearFillsArmourWeaponsAndCoins() {
        val kit = core.kit(make("Fighter"))
        assertEquals("Chain Mail", kit.armor)
        assertEquals(listOf("Greatsword", "Flail", "Javelin", "Spear", "Shortbow"), kit.weapons)
        assertTrue(kit.coins.getValue("GP") >= 4)
    }

    @Test fun monkDieReplacesSmallerWeaponDie() {
        assertTrue(attack(make("Monk", 11), "Dagger").damage.startsWith("1d10+3"))
    }

    @Test fun exhaustionLowersSheetAndAttacks() {
        val id = make("Fighter") { put("Exhaustion", 2) }
        assertEquals(1, attack(id, "Longsword").hit)
        assertTrue(core.sheet(JSONObject(core.backup(id))).any { it.startsWith("Strength 16 (+3) · Save +1") })
        assertEquals(1, core.checks(id).first { it.name == "Strength save" }.bonus)
    }

    @Test fun zeroHitPointsKnocksOutAndEndsConcentration() {
        val id = make("Wizard")
        core.act(id, "concentrate", "Bless")
        core.act(id, "damage", "${core.play(id).max}")
        assertTrue(core.play(id).conditions.contains("Unconscious"))
        assertEquals("", core.play(id).focus)
        core.act(id, "heal", "1")
        assertEquals(listOf("Prone"), core.play(id).conditions)
    }

    @Test fun damageWhileConcentratingAsksForASave() {
        val id = make("Fighter", 20)
        core.act(id, "concentrate", "Bless")
        core.act(id, "damage", "7")
        assertEquals(10, core.play(id).saveDc)
        core.act(id, "damage", "30")
        assertEquals(15, core.play(id).saveDc)
        core.act(id, "lost")
        assertEquals(0, core.play(id).saveDc)
    }

    @Test fun generalFeatRaisesOnlyItsOwnAbilities() {
        val id = make("Fighter", 3)
        val info = core.call("level", mapOf("id" to id)).getJSONObject("allowed")
        val feat = info.keys().asSequence().first { info.getJSONArray(it).length() < 6 }
        val wrong = abilities.first { it !in info.getJSONArray(feat).strings() }
        val before = JSONObject(core.backup(id)).getJSONArray("Scores").toString()
        core.call("level_up", mapOf("id" to id, "feat" to feat, "a1" to wrong))
        assertEquals(before, JSONObject(core.backup(id)).getJSONArray("Scores").toString())
    }

    @Test fun ritualCastingUsesNoSlot() {
        val id = make("Wizard")
        val spell = core.magic(id)!!.available.first { it.ritual && it.level == 1 }
        core.cast(id, spell, 0)
        assertEquals(0, core.magic(id)!!.used.sum())
    }

    @Test fun featPrerequisitesAreOffered() {
        assertTrue(core.call("level", mapOf("id" to make("Fighter", 3))).getJSONObject("needs").length() > 30)
    }

    @Test fun noRestingAtZeroHitPoints() {
        val id = make("Fighter")
        core.act(id, "damage", "${core.play(id).max}")
        core.act(id, "long")
        assertEquals(0, core.play(id).hp)
    }

    @Test fun grappleDcAndConditionText() {
        assertTrue(core.fight(make("Fighter")).attacks.last().note.endsWith("DC 13"))
        listOf("Blinded", "Prone", "Stunned", "Unconscious").forEach { assertTrue(conditionText(it).isNotEmpty()) }
    }

    @Test fun untrainedShieldAddsNothing() {
        fun gain(cls: String): Int { val id = make(cls); core.setGear(id, "Armor", "None")
            core.setGear(id, "Shield", false); val bare = core.kit(id).ac; core.setGear(id, "Shield", true); return core.kit(id).ac - bare }
        assertEquals(0, gain("Wizard"))
        assertEquals(2, gain("Fighter"))
    }

    @Test fun humanSetupAsksForSkillFeatAndLanguages() {
        val id = make("Fighter") { put("Species", "Human") }
        assertTrue(core.picks(id).map { it.key }.containsAll(listOf("languages", "humanSkill", "humanFeat", "skills", "style", "mastery")))
        val feat = core.picks(id).first { it.key == "humanFeat" }
        val before = core.play(id).max
        core.togglePick(id, feat, "Tough")
        assertEquals(before + 2, core.play(id).max)
    }

    @Test fun backgroundFeatCounts() {
        assertEquals(core.play(make("Fighter")).max + 2, core.play(make("Fighter") { put("Background", "Farmer") }).max)
        val acolyte = make("Fighter") { put("Background", "Acolyte") }
        assertEquals(2, core.picks(acolyte).first { it.key == "miCantrips" }.count)
    }

    @Test fun creationOffersSkillsForEveryClass() {
        core.call("options").getJSONArray("classes").strings().forEach { cls ->
            val ask = core.preview(cls, "Human", "Soldier", emptyMap()).asks.first { it.key == "skills" }
            assertTrue(cls, ask.options.size >= ask.count && "Athletics" !in ask.options)
        }
    }

    @Test fun chosenSkillsReachTheSheet() {
        val id = make("Bard")
        core.savePicks(id, mapOf("skills" to listOf("Stealth")))
        assertTrue(core.sheet(JSONObject(core.backup(id))).any { it.startsWith("Stealth") && it.endsWith("proficient") })
    }
}
