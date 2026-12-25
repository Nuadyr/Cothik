package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

/** Ported from the C# Gear: weapon training, magic bonuses and starting equipment. */

const val MAX_MAGIC_BONUS = 3
private val goldText = Regex("^(\\d+)\\s*GP$", RegexOption.IGNORE_CASE)
private val countedText = Regex("^(\\d+)\\s+(.*)$")

fun Core.weaponTrained(c: JSONObject, weapon: JSONObject): Boolean {
    val text = cls(c).optString("weapon_proficiencies")
    val martial = weapon.optBoolean("martial")
    if (martial && picked(c, "order").any { it == "Protector" || it == "Warden" }) return true
    if (!text.contains(if (martial) "Martial" else "Simple", true)) return false
    if (!martial || !text.contains("property", true)) return true
    val tags = weapon.getJSONArray("properties").strings()
    return "Light" in tags || (text.contains("Finesse") && "Finesse" in tags)
}

/** Weapon kinds this character may pick for Weapon Mastery. */
fun Core.masteryChoices(c: JSONObject) = equipment.getJSONArray("weapons").objects()
    .filter { weaponTrained(c, it) && !(c.getString("ClassName") == "Barbarian" && it.optBoolean("ranged")) }
    .map { it.getString("name") to it.getString("mastery") }

fun magicBonus(c: JSONObject, weapon: String) = c.optJSONObject("Magic")?.optInt(weapon) ?: 0
fun twoHanded(c: JSONObject, weapon: String) = c.optJSONArray("TwoHanded")?.strings()?.contains(weapon) == true

fun Core.cycleMagic(id: String, weapon: String) {
    val c = load(id)
    val map = c.optJSONObject("Magic") ?: JSONObject()
    save(id, c.put("Magic", map.put(weapon, (magicBonus(c, weapon) + 1) % (MAX_MAGIC_BONUS + 1))))
}

fun Core.toggleTwoHanded(id: String, weapon: String) {
    val c = load(id)
    val list = c.optJSONArray("TwoHanded")?.strings().orEmpty()
    save(id, c.put("TwoHanded", JSONArray(if (weapon in list) list - weapon else list + weapon)))
}

/** Splits "Greataxe, 4 Handaxes, Quiver" on commas that are outside brackets. */
fun splitKit(line: String): List<String> {
    var depth = 0
    val current = StringBuilder()
    val out = mutableListOf<String>()
    for (ch in line) {
        if (ch == '(') depth++
        if (ch == ')') depth--
        if (ch == ',' && depth == 0) { out += current.toString(); current.clear() } else current.append(ch)
    }
    out += current.toString()
    return out.map { it.trim() }.filter { it.isNotEmpty() }
}

/** Puts the class kit and the background's gear into the pack. Runs once per character. */
fun Core.applyStartingGear(id: String) {
    val c = load(id)
    if (c.optBoolean("StartingGearAdded")) return
    val letter = c.optString("StartingKit").trim().uppercase().ifEmpty { "A" }
    val kit = cls(c).optJSONArray("starting_equipment")?.strings().orEmpty().firstOrNull { it.startsWith("$letter:") }
    val bg = backgrounds[c.getString("Background")]
    val raw = splitKit(kit?.substringAfter(':').orEmpty()) + (bg?.optJSONArray("equipment_a")?.strings() ?: emptyList())
    var gold = bg?.optInt("gold_a") ?: 0
    val items = linkedMapOf<String, Int>()
    val weapons = equipment.getJSONArray("weapons").objects().map { it.getString("name") }
    val armors = equipment.getJSONArray("armor").objects().map { it.getString("name") }
    for (entry in raw) {
        val money = goldText.find(entry)
        if (money != null) { gold += money.groupValues[1].toInt(); continue }
        val counted = countedText.find(entry)
        val qty = counted?.groupValues?.get(1)?.toInt() ?: 1
        var name = counted?.groupValues?.get(2) ?: entry
        if (name.removeSuffix("s") in weapons) name = name.removeSuffix("s")
        if (name == "Shield") c.put("Shield", true)
        else if (name in armors && c.optString("Armor").let { it.isEmpty() || it == "None" }) c.put("Armor", name)
        items[name] = (items[name] ?: 0) + qty
    }
    val pack = c.optJSONArray("Items")?.strings().orEmpty() + items.map { (n, q) -> if (q > 1) "$n ×$q" else n }
    save(id, c.put("Items", JSONArray(pack)).put("GP", c.optInt("GP") + gold).put("StartingGearAdded", true))
}
