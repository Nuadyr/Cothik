package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

fun Core.kits(className: String): List<String> = classes[className]?.optJSONArray("starting_equipment")?.strings() ?: emptyList()

/** Fills armour, weapons, pack and coins from the chosen class option and the background. */
fun Core.startingGear(c: JSONObject, letter: String) {
    val kit = kits(c.getString("ClassName")).firstOrNull { it.startsWith("$letter:") } ?: return
    val bg = backgrounds[c.getString("Background")]
    val armorNames = equipment.getJSONArray("armor").objects().map { it.getString("name") }
    val weaponNames = equipment.getJSONArray("weapons").objects().map { it.getString("name") }
    val weapons = mutableListOf<String>(); val items = mutableListOf<String>()
    var gold = bg?.optInt("gold_a") ?: 0
    (kit.substringAfter(": ").split(", ") + (bg?.optJSONArray("equipment_a")?.strings() ?: emptyList())).forEach { raw ->
        val count = Regex("^(\\d+) ").find(raw)?.groupValues?.get(1)?.toInt()
        val name = if (count == null) raw else raw.substringAfter(' ')
        val weapon = weaponNames.firstOrNull { it == name || "${it}s" == name }
        when {
            name == "GP" -> gold += count ?: 0
            name == "Shield" -> c.put("Shield", true)
            name in armorNames -> c.put("Armor", name)
            weapon != null -> { weapons += weapon; if ((count ?: 1) > 1) items += "$name ×$count" }
            else -> items += if (count == null) raw else "$name ×$count"
        }
    }
    c.put("Weapons", JSONArray(weapons)).put("Items", JSONArray(items)).put("GP", gold)
}
