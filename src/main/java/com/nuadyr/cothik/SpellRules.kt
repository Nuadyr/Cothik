package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Spell(val name: String, val level: Int, val info: String, val concentration: Boolean, val damage: String,
    val upcast: String, val scales: Boolean, val ritual: Boolean)
data class Magic(val dc: Int, val attack: Int, val total: List<Int>, val used: List<Int>, val cantrips: Int, val prepared: Int,
    val mine: List<Spell>, val available: List<Spell>, val level: Int)

fun Core.magic(id: String): Magic? {
    val c = load(id); val name = c.getString("ClassName"); val lv = c.getInt("Level"); val sub = c.optString("Subclass")
    val third = lv >= 3 && ((name == "Fighter" && sub == "Eldritch Knight") || (name == "Rogue" && sub == "Arcane Trickster"))
    val row = progression.optJSONArray(if (third) sub else name)?.getJSONObject(lv - 1) ?: return null
    val total = row.getJSONArray("slots").strings().map { it.toInt() }
    val cantrips = row.optInt("cantrips") + (if (picked(c, "order").any { it == "Thaumaturge" || it == "Magician" }) 1 else 0) +
        (if (third && name == "Rogue") 1 else 0); val prepared = row.optInt("prepared")
    if (total.all { it == 0 } && cantrips == 0 && prepared == 0) return null
    val ability = when { third || name == "Wizard" -> 3; name in listOf("Cleric", "Druid", "Ranger") -> 4; else -> 5 }
    val list = if (third) "Wizard" else name
    val highest = total.indexOfLast { it > 0 } + 1
    val all = spells.map { s ->
        val info = listOf("school", "casting_time", "range", "duration", "components").map { s.optString(it) }.joinToString(" · ") +
            (if (s.isNull("save")) "" else " · ${s.getString("save")} save") +
            (if (s.isNull("spell_attack")) "" else " · spell attack") + " · page ${s.optInt("page")}"
        fun text(k: String) = if (s.isNull(k)) "" else s.optString(k)
        Spell(s.getString("name"), s.getInt("level"), info, s.optBoolean("concentration"), text("damage"), text("upcast"),
            s.optBoolean("cantrip_scaling"), s.optBoolean("ritual")) to s.getJSONArray("classes").strings()
    }.sortedWith(compareBy({ it.first.level }, { it.first.name }))
    val known = c.optJSONArray("Spells")?.strings() ?: emptyList()
    val used = c.optJSONArray("SlotsUsed")
    return Magic(8 + prof(lv) + mod(c, ability), prof(lv) + mod(c, ability), total, List(9) { used?.optInt(it) ?: 0 }, cantrips, prepared,
        all.map { it.first }.filter { it.name in known || it.name in landSpells(c) || (third && name == "Rogue" && it.name == "Mage Hand") }, all.filter { list in it.second && it.first.level <= highest }.map { it.first }, lv)
}

/** Damage for a cantrip at this character level, or a spell in this slot. */
fun Spell.damageAt(characterLevel: Int, slot: Int): String {
    val m = Regex("^(\\d+)d(\\d+)(.*)$").find(damage) ?: return damage
    var count = m.groupValues[1].toInt()
    if (level == 0 && scales) count *= 1 + listOf(5, 11, 17).count { characterLevel >= it }
    val up = Regex("^\\+(\\d+)d(\\d+) for each slot level above (\\d+)$").find(upcast)
    if (up != null && up.groupValues[2] == m.groupValues[2]) count += up.groupValues[1].toInt() * maxOf(0, slot - up.groupValues[3].toInt())
    return "${count}d${m.groupValues[2]}${m.groupValues[3]}"
}

fun Core.toggleSpell(id: String, spell: String) {
    val c = load(id); val known = c.optJSONArray("Spells")?.strings() ?: emptyList()
    save(id, c.put("Spells", JSONArray(if (spell in known) known - spell else known + spell)))
}

fun Core.slot(id: String, level: Int, by: Int) {
    val m = magic(id) ?: return
    val used = m.used.toMutableList()
    used[level - 1] = (used[level - 1] + by).coerceIn(0, m.total[level - 1])
    save(id, load(id).put("SlotsUsed", JSONArray(used)))
}

fun Core.cast(id: String, s: Spell, level: Int) {
    if (level > 0) slot(id, level, 1)
    if (s.concentration) save(id, load(id).put("Concentration", s.name))
}
