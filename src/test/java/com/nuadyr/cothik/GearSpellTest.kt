package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.file.Files

/** Converted from the C# GearTests, PicksTests and SpellBookTests. */
class GearSpellTest {
    private val core = Core(Files.createTempDirectory("cothik").toFile()) { File("../data/$it").readText() }

    private fun make(cls: String, level: Int = 1, background: String = "Soldier"): String {
        val id = "c${System.nanoTime()}"
        core.save(id, JSONObject().put("Name", "Aria").put("ClassName", cls).put("Level", level).put("Species", "Human")
            .put("Background", background).put("Scores", JSONArray(listOf(16, 14, 14, 10, 16, 10))).put("HpRolls", JSONArray())
            .put("Feats", JSONArray()).put("ExtraSaves", JSONArray()))
        return id
    }
    private fun spell(name: String) = core.magic(make("Cleric", 9))!!.available.firstOrNull { it.name == name }
        ?: core.magic(make("Wizard", 17))!!.available.firstOrNull { it.name == name }
        ?: core.magic(make("Warlock", 9))!!.available.first { it.name == name }

    @Test fun startingGearRunsOnce() {
        val id = make("Cleric", background = "Acolyte")
        core.applyStartingGear(id); core.applyStartingGear(id)
        val kit = core.kit(id)
        assertEquals("Chain Shirt", kit.armor)
        assertTrue(kit.shield)
        assertEquals(15, kit.coins["GP"])
        assertTrue("Mace" in kit.items)
    }

    @Test fun splitKitKeepsBrackets() = assertEquals(listOf("Robe", "Parchment (10, spare)"), splitKit("Robe, Parchment (10, spare)"))

    @Test fun masteryFollowsTraining() {
        val rogue = core.masteryChoices(core.load(make("Rogue"))).map { it.first }
        assertTrue("Rapier" in rogue)
        assertFalse("Longsword" in rogue)
        assertFalse("Longbow" in core.masteryChoices(core.load(make("Barbarian"))).map { it.first })
    }

    @Test fun magicBonusAndTwoHands() {
        val id = make("Fighter")
        core.setGear(id, "Weapons", listOf("Longsword"))
        core.cycleMagic(id, "Longsword"); core.toggleTwoHanded(id, "Longsword")
        val sword = core.fight(id).attacks.first()
        assertEquals(6, sword.hit)
        assertTrue(sword.damage.startsWith("1d10+4"))
    }

    @Test fun cantripsAndUpcasts() {
        assertEquals("1d10 Fire", spell("Fire Bolt").damageAt(4, 0))
        assertEquals("3d10 Fire", spell("Fire Bolt").damageAt(11, 0))
        assertEquals("3 beam(s), 1d10 Force each", spell("Eldritch Blast").damageAt(11, 0))
        assertEquals("10d6 Fire", spell("Fireball").damageAt(9, 5))
        assertEquals("6d8 + 3", spell("Cure Wounds").healingAt(3, 3))
    }

    @Test fun magicInitiateGivesSpellsAndAFreeCast() {
        val id = make("Wizard", background = "Sage")
        val pick = core.picks(id).first { it.key == "mi-spell-Wizard" }
        core.togglePick(id, pick, "Shield")
        assertTrue("Shield" in core.magic(id)!!.granted)
        assertTrue(core.play(id).uses.any { it.id == "Free Shield" })
    }
}
