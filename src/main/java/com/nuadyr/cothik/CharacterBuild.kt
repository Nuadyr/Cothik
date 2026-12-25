package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

/** Ported from the C# CharacterBuild: standard set, point buy, typed scores, item scores and crit range. */

val standardArray = listOf(15, 14, 13, 12, 10, 8)
const val POINT_BUDGET = 27
const val POINT_MIN = 8
const val POINT_MAX = 15
const val TYPED_MIN = 3
const val SCORE_CAP = 30
private val pointCosts = listOf(0, 1, 2, 3, 4, 5, 7, 9)
private const val NORMAL_CRIT = 20
private const val IMPROVED_CRIT = 19
private const val SUPERIOR_CRIT = 18
private const val SUPERIOR_CRIT_LEVEL = 15

fun pointCost(score: Int) = pointCosts[score.coerceIn(POINT_MIN, POINT_MAX) - POINT_MIN]

fun critFrom(c: JSONObject) = when {
    c.getString("ClassName") != "Fighter" || subclassOf(c) != "Champion" -> NORMAL_CRIT
    c.getInt("Level") >= SUPERIOR_CRIT_LEVEL -> SUPERIOR_CRIT
    else -> IMPROVED_CRIT
}

private fun JSONObject.ints(key: String) = optJSONArray(key)?.let { a -> List(a.length()) { a.getInt(it) } }
private val noBonus = List(abilities.size) { 0 }

fun scoreMode(c: JSONObject) = c.optString("ScoreMode").ifEmpty { "manual" }
fun baseScores(c: JSONObject) = c.ints("BaseScores")
fun bonusScores(c: JSONObject) = c.ints("BonusScores") ?: noBonus
fun itemScore(c: JSONObject, i: Int) = c.ints("ItemScores")?.getOrNull(i) ?: 0
fun rawScore(c: JSONObject, i: Int) = c.getJSONArray("Scores").getInt(i)
fun pointsLeft(c: JSONObject) = POINT_BUDGET - (baseScores(c)?.sumOf { pointCost(it) } ?: 0)

/** Changes base and bonus while keeping level-up increases already in Scores. */
private fun apply(c: JSONObject, base: List<Int>, bonus: List<Int>) {
    val oldBase = baseScores(c); val oldBonus = bonusScores(c)
    val scores = List(abilities.size) { i ->
        base[i] + bonus[i] + if (oldBase == null) 0 else rawScore(c, i) - oldBase[i] - oldBonus[i]
    }
    c.put("Scores", JSONArray(scores)).put("BaseScores", JSONArray(base)).put("BonusScores", JSONArray(bonus))
}

fun Core.bonusOptions(c: JSONObject) = bonuses(c.getString("ClassName"), c.getString("Background"))

/** "array", "pointbuy" or "manual". Changing to a built mode resets level-up increases. */
fun Core.useScoreMode(id: String, mode: String) {
    val c = load(id)
    if (scoreMode(c) == mode) return
    c.put("ScoreMode", mode)
    c.remove("BaseScores")
    if (mode == "manual") c.remove("BonusScores") else {
        val suggested = call("suggest", mapOf("class" to c.getString("ClassName"), "background" to c.getString("Background")))
            .getJSONArray("scores").strings().map { it.toInt() }
        val base = if (mode == "array") suggested else List(abilities.size) { POINT_MIN }
        apply(c, base, bonusOptions(c).firstOrNull()?.second ?: noBonus)
    }
    save(id, c)
}

/** Standard set: swaps numbers. Point buy: false if out of range or over budget. Manual: sets the score. */
fun Core.setScore(id: String, ability: Int, value: Int): Boolean {
    val c = load(id)
    val base = baseScores(c)?.toMutableList()
    when (scoreMode(c)) {
        "array" -> {
            val other = base?.indexOf(value) ?: -1
            if (base == null || other < 0) return false
            base[other] = base[ability]; base[ability] = value
            apply(c, base, bonusScores(c))
        }
        "pointbuy" -> {
            if (base == null || value !in POINT_MIN..POINT_MAX) return false
            base[ability] = value
            if (base.sumOf { pointCost(it) } > POINT_BUDGET) return false
            apply(c, base, bonusScores(c))
        }
        else -> c.getJSONArray("Scores").put(ability, value.coerceIn(TYPED_MIN, SCORE_CAP))
    }
    save(id, c)
    return true
}

fun Core.setBonus(id: String, label: String) {
    val c = load(id)
    val bonus = bonusOptions(c).firstOrNull { it.first == label }?.second ?: return
    apply(c, baseScores(c) ?: return, bonus)
    save(id, c)
}

/** An item such as Gauntlets of Ogre Power. 0 means no item; it only helps while the own score is lower. */
fun Core.setItemScore(id: String, ability: Int, value: Int) {
    val c = load(id)
    val items = (c.ints("ItemScores") ?: noBonus).toMutableList()
    items[ability] = value.coerceIn(0, SCORE_CAP)
    save(id, c.put("ItemScores", JSONArray(items)))
}
