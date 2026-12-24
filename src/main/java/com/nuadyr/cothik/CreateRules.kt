package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

/** A choice made while creating: stored under [key], pick [count] of [options]. */
data class Ask(val key: String, val label: String, val count: Int, val options: List<String>)
data class Preview(val traits: List<String>, val fixedSkills: List<String>, val asks: List<Ask>)

fun Core.preview(className: String, speciesName: String, background: String, picks: Map<String, List<String>>): Preview {
    val k = classes[className]; val s = species[speciesName]
    val fixed = backgrounds[background]?.optJSONArray("skill_proficiencies")?.strings() ?: emptyList()
    val all = skills.map { it.first }
    val asks = mutableListOf<Ask>()
    s?.optJSONObject("choice")?.let { asks += Ask("species", it.getString("label"), 1, it.getJSONArray("options").strings()) }
    val options = (k?.optJSONArray("skill_options")?.strings() ?: emptyList()).ifEmpty { all }
    asks += Ask("skills", "Class skills", k?.optInt("skill_choices") ?: 0, options - fixed.toSet())
    val taken = fixed + (picks["skills"] ?: emptyList())
    if (speciesName == "Elf") asks += Ask("elfSkill", "Keen Senses skill", 1, listOf("Insight", "Perception", "Survival") - taken.toSet())
    if (speciesName == "Human") asks += Ask("humanSkill", "Skillful: one extra skill", 1, all - taken.toSet())
    val traits = s?.optJSONArray("trait_summaries")?.strings() ?: s?.optJSONArray("traits")?.strings() ?: emptyList()
    return Preview(traits, fixed, asks.filter { it.count > 0 })
}

fun Core.savePicks(id: String, picks: Map<String, List<String>>) {
    val c = load(id)
    val all = c.optJSONObject("Picks") ?: JSONObject()
    picks.forEach { (key, chosen) -> all.put(key, JSONArray(chosen)) }
    save(id, c.put("Picks", all))
}
