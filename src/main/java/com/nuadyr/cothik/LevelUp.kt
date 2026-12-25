package com.nuadyr.cothik
import org.json.JSONObject

/** Ported from the C# LevelUp: where the two ability points go, and whether XP allows a level. */

private const val MAX_SCORE = 20
private const val MAX_LEVEL = 20

data class AsiSuggestion(val picks: List<String>, val reason: String)

fun levelPending(c: JSONObject) = c.getInt("Level") < MAX_LEVEL && levelForXp(c.optInt("Xp")) > c.getInt("Level")

fun Core.suggestAsi(c: JSONObject): AsiSuggestion {
    val cls = c.getString("ClassName")
    fun raw(a: String) = rawScore(c, abilities.indexOf(a))
    val main = primary(cls)
    val below = main.filter { raw(it) < MAX_SCORE }.sortedByDescending { raw(it) }
    val con = "Constitution"
    if (below.isEmpty()) return if (raw(con) < MAX_SCORE)
        AsiSuggestion(List(minOf(2, MAX_SCORE - raw(con))) { con },
            "Your $cls's main abilities are already at $MAX_SCORE, so extra Hit Points from Constitution help most.")
    else AsiSuggestion(emptyList(), "Your main abilities and Constitution are already at $MAX_SCORE. Consider a feat.")
    val top = below.first(); val score = raw(top)
    val why = if (main.size > 1) "$top is your highest of the $cls's main abilities ($score)."
        else "$top is the $cls's main ability ($score)."
    if (score % 2 == 0 && score <= MAX_SCORE - 2) return AsiSuggestion(listOf(top, top), "$why +2 raises its modifier straight away.")
    val others = (main.filter { it != top } + con).distinct().filter { raw(it) < MAX_SCORE }
    val second = others.firstOrNull { raw(it) % 2 == 1 } ?: others.firstOrNull() ?: return AsiSuggestion(listOf(top), why)
    return AsiSuggestion(listOf(top, second), "$why +1 there and +1 to $second (${raw(second)}) uses both points well.")
}
