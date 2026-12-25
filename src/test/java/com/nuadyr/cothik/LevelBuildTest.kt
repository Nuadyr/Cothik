package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import java.io.File
import java.nio.file.Files

/** Converted from the C# LevelUpTests and ScoreBuildTests. */
class LevelBuildTest {
    private val core = Core(Files.createTempDirectory("cothik").toFile()) { File("../data/$it").readText() }

    private fun hero(cls: String, level: Int = 1, scores: List<Int> = listOf(10, 10, 10, 10, 10, 10), edit: JSONObject.() -> Unit = {}): String {
        val id = "c${System.nanoTime()}"
        core.save(id, JSONObject().put("Name", "Aria").put("ClassName", cls).put("Level", level).put("Species", "Human")
            .put("Background", "Soldier").put("Subclass", "").put("Scores", JSONArray(scores)).put("HpRolls", JSONArray())
            .put("Feats", JSONArray()).put("ExtraSaves", JSONArray()).apply(edit))
        return id
    }
    private fun suggest(cls: String, vararg scores: Int) = core.suggestAsi(core.load(hero(cls, scores = scores.toList()))).picks

    @Test fun pendingNeedsEnoughXp() {
        assertFalse(levelPending(core.load(hero("Fighter") { put("Xp", 299) })))
        assertTrue(levelPending(core.load(hero("Fighter") { put("Xp", 300) })))
    }

    @Test fun asiFollowsOwnScores() {
        assertEquals(listOf("Strength", "Strength"), suggest("Fighter", 16, 14, 10, 10, 10, 10))
        assertEquals(listOf("Strength", "Constitution"), suggest("Fighter", 15, 14, 13, 10, 10, 10))
        assertEquals(listOf("Constitution"), suggest("Rogue", 10, 20, 19, 10, 10, 10))
    }

    @Test fun levelNineteenBoonAndCapstone() {
        val boon = hero("Fighter", 18, listOf(20, 10, 10, 10, 10, 10))
        core.call("level_up", mapOf("id" to boon, "feat" to "Boon of Combat Prowess", "a1" to "Strength"))
        assertEquals(21, core.score(core.load(boon), 0))
        val raging = hero("Barbarian", 19, listOf(20, 10, 18, 10, 10, 10))
        core.call("level_up", mapOf("id" to raging))
        assertEquals(listOf(24, 22), listOf(0, 2).map { core.score(core.load(raging), it) })
    }

    @Test fun championCritRange() {
        assertEquals(19, critFrom(core.load(hero("Fighter", 3) { put("Subclass", "Champion") })))
        assertEquals(18, critFrom(core.load(hero("Fighter", 15) { put("Subclass", "Champion") })))
        assertEquals(20, critFrom(core.load(hero("Fighter", 3))))
    }

    @Test fun pointBuyStaysWithinBudget() {
        val id = hero("Fighter")
        core.useScoreMode(id, "pointbuy")
        assertEquals(27, pointsLeft(core.load(id)))
        assertTrue((0..2).all { core.setScore(id, it, 15) })
        assertFalse(core.setScore(id, 4, 9))
        assertFalse(core.setScore(id, 3, 16))
    }

    @Test fun arraySwapsAndKeepsLevelIncreases() {
        val id = hero("Fighter", 3)
        core.useScoreMode(id, "array")
        val c = core.load(id)
        c.getJSONArray("Scores").put(0, rawScore(c, 0) + 2)
        core.save(id, c)
        val before = rawScore(core.load(id), 0) - baseScores(core.load(id))!![0]
        core.setScore(id, 0, 8)
        val after = core.load(id)
        assertEquals(8, baseScores(after)!![0])
        assertEquals(8 + before, rawScore(after, 0))
    }

    @Test fun itemScoreOnlyRaises() {
        val id = hero("Fighter", scores = listOf(12, 10, 10, 10, 10, 10))
        core.setItemScore(id, 0, 19)
        assertEquals(19, core.score(core.load(id), 0))
        assertEquals(12, rawScore(core.load(id), 0))
        core.setItemScore(id, 0, 8)
        assertEquals(12, core.score(core.load(id), 0))
    }
}
