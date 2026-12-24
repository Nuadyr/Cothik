package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Use(val id: String, val name: String, val max: Int, val used: Int, val refresh: String)
data class Play(val hp: Int, val max: Int, val temp: Int, val wins: Int, val fails: Int, val stable: Boolean,
    val inspired: Boolean, val exhaustion: Int, val conditions: List<String>, val focus: String,
    val dice: Int, val die: Int, val uses: List<Use>, val saveDc: Int)

private fun Core.uses(c: JSONObject): List<Use> {
    val name = c.getString("ClassName"); val lv = c.getInt("Level"); val sub = c.optString("Subclass")
    val row = progression.optJSONArray(name)?.getJSONObject(lv - 1)?.optJSONObject("extra")
    fun x(k: String) = row?.optInt(k) ?: 0
    fun m(i: Int) = maxOf(1, mod(c, i))
    val out = mutableListOf<Triple<String, Int, String>>()
    fun add(n: String, max: Int, r: String = "long", from: Int = 1) { if (lv >= from && max > 0 && out.none { it.first == n }) out += Triple(n, max, r) }
    when (name) {
        "Barbarian" -> add("Rage", x("rage_count"), "short1")
        "Bard" -> add("Bardic Inspiration", m(5), if (lv >= 5) "short" else "long")
        "Cleric" -> { add("Channel Divinity", x("channel_divinity_charges"), "short1"); add("Divine Intervention", 1, from = 10) }
        "Druid" -> add("Wild Shape", x("wild_shape_uses"), "short1")
        "Fighter" -> { add("Second Wind", x("second_wind_uses"), "short1"); add("Action Surge", x("action_surge_uses"), "short"); add("Indomitable", x("indomitable_uses")) }
        "Monk" -> { add("Focus Points", x("focus_points"), "short"); add("Uncanny Metabolism", 1, from = 2) }
        "Paladin" -> { add("Lay On Hands", 5 * lv); add("Free Divine Smite", 1, from = 2); add("Channel Divinity", x("channel_divinity_charges"), "short1") }
        "Ranger" -> { add("Free Hunter's Mark", x("favored_enemies")); add("Tireless", m(4), from = 10); add("Nature's Veil", m(4), from = 14) }
        "Rogue" -> add("Stroke of Luck", 1, "short", 20)
        "Sorcerer" -> { add("Sorcery Points", x("sorcery_points")); add("Innate Sorcery", 2) }
        "Warlock" -> { add("Magical Cunning", 1, from = 2); listOf(11, 13, 15, 17).forEachIndexed { i, at -> add("Mystic Arcanum (level ${6 + i})", 1, from = at) } }
        "Wizard" -> add("Arcane Recovery", 1)
    }
    when (sub) {
        "Path of the Berserker" -> add("Intimidating Presence", 1, from = 14)
        "Circle of the Land" -> add("Natural Recovery", 1, from = 6)
        "Warrior of the Open Hand" -> add("Wholeness of Body", m(4), from = 6)
        "Oath of Devotion" -> add("Holy Nimbus", 1, from = 20)
        "Draconic Sorcery" -> add("Dragon Wings", 1, from = 14)
        "Fiend Patron" -> { add("Dark One's Own Luck", m(5), from = 6); add("Hurl Through Hell", 1, from = 14) }
    }
    val sp = species[c.getString("Species")]
    val data = listOfNotNull(sp?.optJSONArray("resources") ?: sp?.optJSONObject("effects")?.optJSONArray("resources")) +
        c.getJSONArray("Feats").strings().mapNotNull { feats[it.substringBefore(" (")]?.optJSONObject("effects")?.optJSONArray("resources") }
    data.flatMap { it.objects() }.forEach {
        val n = it.getString("name")
        add(n, it.optString("uses").let { u -> if (u.equals("pb", true)) prof(lv) else u.toIntOrNull() ?: 1 },
            it.optString("refresh", "long"), if (n == "Celestial Revelation") 3 else 1)
    }
    when (c.getString("Species")) {
        "Dwarf" -> add("Stonecunning", prof(lv))
        "Dragonborn" -> add("Draconic Flight", 1, from = 5)
        "Goliath" -> add("Large Form", 1, from = 5)
    }
    val used = c.optJSONObject("Used")
    return out.map { (n, max, r) -> Use(n, n, max, (used?.optInt(n) ?: 0).coerceIn(0, max), r) }
}

/** What each condition does, in the app's own words. */
fun conditionText(name: String) = when (name) {
    "Blinded" -> "You can't see and fail checks that need sight. Attacks against you have Advantage; yours have Disadvantage."
    "Charmed" -> "You can't attack or harm the charmer, who has Advantage on social checks with you."
    "Deafened" -> "You can't hear and fail checks that need hearing."
    "Frightened" -> "Disadvantage on checks and attacks while the source is in sight. You can't willingly move closer to it."
    "Grappled" -> "Speed 0. Disadvantage attacking anyone but the grappler, who can drag you."
    "Incapacitated" -> "No actions, Bonus Actions, Reactions or speech. Concentration ends. Disadvantage on Initiative."
    "Invisible" -> "Effects needing sight can't target you. Advantage on your attacks and Initiative; Disadvantage on attacks against you."
    "Paralyzed" -> "Incapacitated, Speed 0, fail Strength and Dexterity saves. Attacks have Advantage and are critical hits from within 5 ft."
    "Petrified" -> "Turned to stone: Incapacitated, Speed 0, fail Strength and Dexterity saves. Attacks have Advantage. Resist all damage; immune to Poisoned."
    "Poisoned" -> "Disadvantage on attacks and ability checks."
    "Prone" -> "Crawl, or spend half your Speed to stand. Your attacks have Disadvantage. Attacks from within 5 ft have Advantage, from further Disadvantage."
    "Restrained" -> "Speed 0. Your attacks and Dexterity saves have Disadvantage; attacks against you have Advantage."
    "Stunned" -> "Incapacitated and fail Strength and Dexterity saves. Attacks against you have Advantage."
    "Unconscious" -> "Incapacitated and Prone, Speed 0, fail Strength and Dexterity saves. Attacks have Advantage and are critical hits from within 5 ft."
    else -> ""
}

fun Core.play(id: String): Play {
    val c = load(id); val max = maxHp(c)
    return Play(c.optInt("Hp", max).coerceIn(0, max), max, c.optInt("TempHp"), c.optInt("Successes"), c.optInt("Failures"),
        c.optBoolean("Stable"), c.optBoolean("Inspiration"), c.optInt("Exhaustion"),
        c.optJSONArray("Conditions")?.strings() ?: emptyList(), c.optString("Concentration"),
        c.getInt("Level") - c.optInt("HitDiceSpent"), cls(c).getInt("hit_die"), uses(c), c.optInt("ConcentrationDc"))
}

fun Core.act(id: String, action: String, value: String = "") {
    val c = load(id); val s = play(id); val n = (value.toIntOrNull() ?: 0).coerceAtLeast(0)
    var hp = s.hp; var temp = s.temp; var wins = s.wins; var fails = s.fails; var stable = s.stable
    val used = c.optJSONObject("Used") ?: JSONObject()
    fun clear() { wins = 0; fails = 0; stable = false }
    fun heal(by: Int) { if (by > 0 && fails < 3) { if (hp == 0) clear(); hp = minOf(s.max, hp + by) } }
    when (action) {
        "damage", "critical" -> if (n > 0) {
            if (s.focus.isNotBlank()) c.put("ConcentrationDc", (n / 2).coerceIn(10, 30))
            if (hp == 0) { stable = false; fails = minOf(3, fails + if (action == "critical") 2 else 1) }
            else {
                val rest = n - minOf(temp, n); temp -= minOf(temp, n)
                if (rest >= hp) { val over = rest - hp; hp = 0; clear(); if (over >= s.max) fails = 3 } else hp -= rest
            }
        }
        "heal" -> heal(n)
        "held" -> c.remove("ConcentrationDc")
        "lost" -> c.remove("Concentration")
        "temp" -> temp = maxOf(temp, n)
        "success" -> if (hp == 0) { wins++; if (wins >= 3) { clear(); stable = true } }
        "failure" -> if (hp == 0) fails = minOf(3, fails + 1)
        "nat1" -> if (hp == 0) fails = minOf(3, fails + 2)
        "nat20" -> if (hp == 0) { hp = 1; clear() }
        "inspiration" -> c.put("Inspiration", !s.inspired)
        "exhaustion" -> c.put("Exhaustion", (s.exhaustion + (value.toIntOrNull() ?: 0)).coerceIn(0, 6))
        "condition" -> c.put("Conditions", JSONArray(if (value in s.conditions) s.conditions - value else s.conditions + value))
        "concentrate" -> c.put("Concentration", value)
        "hitdie" -> if (s.dice > 0 && hp < s.max) { c.put("HitDiceSpent", c.optInt("HitDiceSpent") + 1); heal(maxOf(1, (if (n > 0) minOf(n, s.die) else s.die / 2 + 1) + mod(c, 2))) }
        "use", "restore" -> s.uses.firstOrNull { it.id == value }?.let { used.put(value, (it.used + if (action == "use") 1 else -1).coerceIn(0, it.max)) }
        "short" -> if (hp > 0) {
            if (c.getString("ClassName") == "Warlock") c.remove("SlotsUsed")
            s.uses.forEach { if (it.refresh == "short") used.remove(it.id) else if (it.refresh == "short1" && it.used > 0) used.put(it.id, it.used - 1) }
            if (c.getString("ClassName") == "Ranger" && c.getInt("Level") >= 10) c.put("Exhaustion", maxOf(0, s.exhaustion - 1))
        }
        "long" -> if (hp > 0) {
            c.remove("SlotsUsed")
            hp = s.max; temp = 0; clear(); c.put("HitDiceSpent", 0).put("Exhaustion", maxOf(0, s.exhaustion - 1))
            s.uses.forEach { used.remove(it.id) }
            if (species[c.getString("Species")]?.optJSONObject("effects")?.optBoolean("heroic_inspiration_on_long_rest") == true) c.put("Inspiration", true)
        }
    }
    // 0 Hit Points knocks you Unconscious; regaining any wakes you, still Prone.
    var conditions = c.optJSONArray("Conditions")?.strings() ?: emptyList()
    if (hp == 0 && s.hp > 0) conditions = (conditions + "Unconscious" + "Prone").distinct()
    if (hp > 0 && s.hp == 0) conditions = conditions - "Unconscious"
    c.put("Conditions", JSONArray(conditions))
    val dead = fails >= 3 || c.optInt("Exhaustion") >= 6
    if (hp == 0 || dead || conditions.any { it in listOf("Incapacitated", "Paralyzed", "Petrified", "Stunned", "Unconscious") }) c.remove("Concentration")
    if (c.optString("Concentration").isBlank()) c.remove("ConcentrationDc")
    save(id, c.put("Hp", hp).put("TempHp", temp).put("Successes", wins).put("Failures", fails).put("Stable", stable).put("Used", used))
}
