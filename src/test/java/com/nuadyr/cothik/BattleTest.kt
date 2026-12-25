package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.file.Files

/** Converted from the C# BattleTests and PlayTests. */
class BattleTest {
    private val dir = Files.createTempDirectory("cothik").toFile()
    private val core = Core(dir) { File("../data/$it").readText() }

    private fun make(cls: String = "Fighter", level: Int = 1, species: String = "Human", choice: String = ""): String {
        val id = "c${System.nanoTime()}"
        core.save(id, JSONObject().put("Name", "Aria").put("ClassName", cls).put("Level", level).put("Species", species)
            .put("Background", "Soldier").put("Scores", JSONArray(listOf(10, 14, 14, 10, 10, 10))).put("HpRolls", JSONArray())
            .put("Feats", JSONArray()).put("ExtraSaves", JSONArray()).put("Picks", JSONObject().put("species", JSONArray(listOf(choice)))))
        return id
    }
    private fun uses(id: String) = core.play(id).uses.associateBy { it.name }

    @Test fun extraAttackUsesOneAction() {
        val id = make(level = 5)
        core.turn(id, "start")
        core.turn(id, "attack"); core.turn(id, "attack")
        assertEquals(0, core.fight(id).actions)
        core.turn(id, "next")
        assertEquals(1, core.fight(id).actions)
    }

    @Test fun standingUpCostsHalfSpeed() {
        val id = make()
        core.turn(id, "start")
        core.act(id, "condition", "Prone")
        core.turn(id, "stand")
        assertEquals(15, core.fight(id).movement)
        assertTrue(core.play(id).conditions.isEmpty())
    }

    @Test fun droppingToZeroInAFightKnocksYouOut() {
        val id = make()
        core.turn(id, "start")
        core.act(id, "damage", "12")
        assertTrue("Unconscious" in core.play(id).conditions)
        core.act(id, "heal", "3")
        assertEquals(listOf("Prone"), core.play(id).conditions)
    }

    @Test fun effectsChangeArmorClassAndDodgeEnds() {
        val id = make()
        val ac = core.fight(id).ac
        core.turn(id, "start")
        core.turn(id, "effect", "Shield of Faith"); core.turn(id, "effect", "Dodging")
        assertEquals(ac + 2, core.fight(id).ac)
        core.turn(id, "next")
        assertEquals(listOf("Shield of Faith"), core.fight(id).effects)
    }

    @Test fun rollNotes() {
        assertTrue(attackNote(listOf("Poisoned"), emptyList(), 0, false).startsWith("DISADVANTAGE"))
        assertTrue(saveNote(listOf("Stunned"), emptyList(), 0, false, "Strength").startsWith("Automatic fail"))
        assertTrue(saveNote(emptyList(), listOf("Dodging"), 0, false, "Dexterity").startsWith("ADVANTAGE"))
    }

    @Test fun speciesAbilitiesAreCounted() {
        val drow = uses(make(level = 5, species = "Elf", choice = "Drow"))
        assertTrue("Free Faerie Fire" in drow && "Free Darkness" in drow)
        assertEquals(3, uses(make(level = 5, species = "Dwarf")).getValue("Stonecunning").max)
    }

    @Test fun classResourcesFollowTheClassTables() {
        val fighter = uses(make(level = 17))
        assertEquals(listOf(4, 2, 3), listOf("Second Wind", "Action Surge", "Indomitable").map { fighter.getValue(it).max })
        assertEquals(25, uses(make("Paladin", 5)).getValue("Lay On Hands").max)
    }

    @Test fun tempHitPointsAbsorbAndDoNotStack() {
        val id = make()
        core.act(id, "temp", "5"); core.act(id, "temp", "3")
        assertEquals(5, core.play(id).temp)
        core.act(id, "damage", "8")
        assertEquals(9, core.play(id).hp)
    }

    @Test fun massiveDamageKills() {
        val id = make()
        core.act(id, "damage", "24")
        assertEquals(3, core.play(id).fails)
    }

    @Test fun shortRestReturnsOneSecondWind() {
        val id = make(level = 5)
        repeat(3) { core.act(id, "use", "Second Wind") }
        core.act(id, "short")
        assertEquals(2, uses(id).getValue("Second Wind").used)
    }

    @Test fun longRestGivesHumanInspiration() {
        val id = make()
        core.act(id, "long")
        assertTrue(core.play(id).inspired)
    }
}
