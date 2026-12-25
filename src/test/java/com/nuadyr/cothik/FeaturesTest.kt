package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.file.Files

/** Converted from the C# RulesTests and FeatureTests cases covering the ported code. */
class FeaturesTest {
    private val core = Core(Files.createTempDirectory("cothik").toFile()) { File("../data/$it").readText() }

    private fun hero(cls: String, level: Int = 1, species: String = "Human", choice: String = "", sub: String = "") =
        JSONObject().put("ClassName", cls).put("Level", level).put("Species", species).put("Background", "Soldier")
            .put("Subclass", sub).put("Feats", JSONArray())
            .put("Picks", JSONObject().put("species", JSONArray(listOf(choice))))

    @Test fun xpAndConcentration() {
        assertEquals(listOf(1, 1, 2, 20), listOf(0, 299, 300, 355000).map { levelForXp(it) })
        assertEquals(listOf(10, 15, 30), listOf(4, 30, 200).map { concentrationDc(it) })
    }

    @Test fun subclassFeaturesFollowLevel() {
        val names = core.subclassFeatures(hero("Fighter", 10, sub = "Champion")).map { it.name }
        assertTrue("Heroic Warrior" in names)
        assertFalse("Superior Critical" in names)
        assertTrue(core.subclassFeatures(hero("Fighter", 2, sub = "Champion")).isEmpty())
    }

    @Test fun extraAttacks() =
        assertEquals(listOf(1, 2, 3, 4), listOf(1, 5, 11, 20).map { core.attacksPerAction(hero("Fighter", it)) })

    @Test fun expertise() {
        assertEquals(1, expertiseAllowed("Wizard", 2))
        assertEquals(3, expertiseAllowed("Ranger", 9))
        assertEquals(listOf("Arcana"), expertiseOptions("Wizard", listOf("Stealth", "Arcana")))
    }

    @Test fun speciesSpellsFollowLevel() {
        assertEquals(listOf("Dancing Lights"), speciesSpells(hero("Fighter", 1, "Elf", "Drow")))
        assertEquals(listOf("Thaumaturgy", "Fire Bolt", "Hellish Rebuke"), speciesSpells(hero("Bard", 3, "Tiefling", "Infernal")))
    }

    @Test fun dwarfResistsPoison() = assertTrue("Poison" in core.resistances(hero("Fighter", species = "Dwarf")))

    @Test fun starterWeapons() {
        assertEquals(listOf("Greatsword", "Flail", "Javelin"), core.starterWeapons(hero("Fighter")))
        assertEquals(listOf("Scimitar", "Shortsword", "Longbow"),
            core.starterWeapons(hero("Fighter").put("StartingKit", "B")))
    }

    @Test fun backgroundFeatCounts() = assertTrue(core.hasFeat(hero("Fighter"), "Savage Attacker"))
}
