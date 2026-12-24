package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Kit(val ac: Int, val speed: Int, val armor: String, val shield: Boolean, val armors: List<String>,
    val weapons: List<String>, val allWeapons: List<String>, val items: List<String>, val coins: Map<String, Int>, val warnings: List<String>)

fun Core.kit(id: String): Kit {
    val c = load(id); val name = c.getString("ClassName"); val lv = c.getInt("Level")
    val armors = equipment.getJSONArray("armor").objects()
    val worn = armors.firstOrNull { it.getString("name") == c.optString("Armor") }
    val shieldData = armors.firstOrNull { it.getString("category") == "Shield" }
    val shield = c.optBoolean("Shield")
    val dex = mod(c, 1)
    val feat = (c.getJSONArray("Feats").strings() + picked(c, "style")).mapNotNull { feats[it.substringBefore(" (")]?.optJSONObject("effects") }
    var ac = if (worn != null) worn.getInt("base_ac") + when {
        !worn.optBoolean("dex_bonus") -> 0
        worn.isNull("max_dex_bonus") -> dex
        else -> minOf(dex, worn.getInt("max_dex_bonus"))
    } + feat.sumOf { it.optInt("ac_with_armor") }
    else 10 + dex + maxOf(0,
        if (name == "Barbarian") mod(c, 2) else 0,
        if (name == "Monk" && !shield) mod(c, 4) else 0,
        if (name == "Sorcerer" && lv >= 3 && c.optString("Subclass") == "Draconic Sorcery") mod(c, 5) else 0)
    // A Shield only adds to Armour Class if you're trained with it.
    val shieldTrained = cls(c).optString("armor_training").contains("Shield", true) ||
        "Lightly Armored" in c.getJSONArray("Feats").strings()
    if (shield && shieldTrained) ac += shieldData?.getInt("base_ac") ?: 2
    val heavy = worn?.getString("category") == "Heavy"
    val weak = worn != null && worn.optInt("strength_minimum") > score(c, 0)
    val lineage = picked(c, "species").firstOrNull() ?: ""
    var speed = species[c.getString("Species")]?.optInt("speed", 30) ?: 30
    if (lineage == "Wood Elf") speed = 35
    if (!heavy && ((name == "Barbarian" && lv >= 5) || (name == "Ranger" && lv >= 6))) speed += 10
    if (name == "Monk" && worn == null && !shield)
        speed += progression.getJSONArray(name).getJSONObject(lv - 1).optJSONObject("extra")?.optInt("unarmored_movement_bonus") ?: 0
    speed += feat.sumOf { it.optInt("speed") } - (if (weak) 10 else 0) - 5 * c.optInt("Exhaustion")
    if ((c.optJSONArray("Conditions")?.strings() ?: emptyList()).any { it in listOf("Grappled", "Restrained", "Paralyzed", "Petrified") }) speed = 0
    val training = cls(c).optString("armor_training")
    val warnings = mutableListOf<String>()
    listOfNotNull(worn, if (shield) shieldData else null).filter { val kind = it.getString("category"); val order = picked(c, "order").firstOrNull()
        !training.contains(kind, true) && !(kind == "Shield" && shieldTrained) && !(order == "Protector" && kind == "Heavy") && !(order == "Warden" && kind == "Medium") }.forEach {
        warnings += "Not trained with ${it.getString("name")}: disadvantage on Strength and Dexterity tests, and no spellcasting."
    }
    if (worn?.optBoolean("stealth_disadvantage") == true) warnings += "This armour gives disadvantage on Stealth checks."
    if (weak) warnings += "This armour needs more Strength, so your Speed is 10 ft lower."
    return Kit(ac, maxOf(0, speed), worn?.getString("name") ?: "None", shield,
        armors.filter { it.getString("category") != "Shield" }.map { it.getString("name") },
        c.optJSONArray("Weapons")?.strings() ?: emptyList(), equipment.getJSONArray("weapons").objects().map { it.getString("name") },
        c.optJSONArray("Items")?.strings() ?: emptyList(),
        listOf("CP", "SP", "EP", "GP", "PP").associateWith { c.optInt(it) }, warnings)
}

fun Core.setGear(id: String, key: String, value: Any) = save(id, load(id).put(key, if (value is List<*>) JSONArray(value) else value))
