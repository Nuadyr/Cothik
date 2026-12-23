package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

fun Core.backup(id: String): String = load(id).toString(2)

/** Reads a backup from this app or the old C# app. Returns the character's name. */
fun Core.restore(text: String): String {
    val c = JSONObject(text)
    require(c.getString("ClassName") in classes.keys && c.getJSONArray("Scores").length() == 6)
    val name = c.getString("Name"); c.getInt("Level")
    listOf("HpRolls", "Feats", "ExtraSaves", "SkillProficiencies").forEach { if (!c.has(it)) c.put(it, JSONArray()) }
    fun move(from: String, to: String) { if (c.has(from) && !c.isNull(from)) c.put(to, c.remove(from)) }
    move("CurrentHp", "Hp"); move("HeroicInspiration", "Inspiration"); move("DeathSuccesses", "Successes"); move("DeathFailures", "Failures")
    listOf("Cp", "Sp", "Ep", "Gp", "Pp").forEach { move(it, it.uppercase()) }
    if (c.has("PreparedSpells") || c.has("KnownCantrips")) c.put("Spells",
        JSONArray(listOf("KnownCantrips", "PreparedSpells").flatMap { c.optJSONArray(it)?.strings() ?: emptyList() }))
    listOf("Weapons", "Items").forEach { key ->
        val a = c.optJSONArray(key) ?: return@forEach
        c.put(key, JSONArray((0 until a.length()).map { i ->
            val o = a.optJSONObject(i) ?: return@map a.getString(i)
            val qty = o.optInt("Qty", 1)
            o.optString("Name") + if (qty > 1) " ×$qty" else ""
        }))
    }
    val picks = c.optJSONObject("Picks") ?: JSONObject()
    listOf("SpeciesChoice" to "species", "FightingStyle" to "style").forEach { (from, to) ->
        if (c.optString(from).isNotEmpty()) picks.put(to, JSONArray(listOf(c.getString(from))))
    }
    listOf("Expertise" to "expertise", "WeaponMasteries" to "mastery").forEach { (from, to) -> c.optJSONArray(from)?.let { picks.put(to, it) } }
    val details = c.optJSONObject("Details") ?: JSONObject()
    listOf("Languages" to "Languages", "ToolProficiencies" to "Tools").forEach { (from, to) -> c.optJSONArray(from)?.let { details.put(to, it.strings().joinToString()) } }
    if (c.optString("Notes").isNotEmpty()) details.put("Notes", c.getString("Notes"))
    save("c" + System.currentTimeMillis(), c.put("Picks", picks).put("Details", details))
    return name
}
