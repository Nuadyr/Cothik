package com.nuadyr.cothik
import org.json.JSONObject

data class Check(val name: String, val bonus: Int, val notes: List<String>)

fun Core.checks(id: String): List<Check> {
    val c = load(id); val lines = sheet(c)
    val tired = c.optInt("Exhaustion")
    val cond = c.optJSONArray("Conditions")?.strings() ?: emptyList()
    fun check(name: String, bonus: Int, extra: List<String> = emptyList()) = Check(name, bonus,
        extra + if (tired > 0) listOf("Exhaustion is already taken off.") else emptyList())
    val poor = cond.filter { it == "Poisoned" || it == "Frightened" }.map { "Disadvantage: $it." }
    val saves = lines.mapNotNull { Regex("^(\\w+) \\d+ \\(([+-]\\d+)\\) · Save ([+-]\\d+)").find(it)?.destructured }
    val skillLines = lines.mapNotNull { Regex("^([A-Za-z ]+) ([+-]\\d+)( proficient)?$").find(it)?.destructured }
    val init = lines.firstNotNullOf { Regex("^Initiative ([+-]\\d+)").find(it) }.groupValues[1].toInt()
    val slow = cond.filter { it in listOf("Incapacitated", "Paralyzed", "Petrified", "Stunned", "Unconscious") }.map { "Disadvantage: $it." }
    val quick = if ("Invisible" in cond) listOf("Advantage: Invisible.") else emptyList()
    return listOf(check("Initiative", init, poor + slow + quick), check("Death save", -2 * tired, listOf("10 or higher succeeds.")),
        check("Concentration", saves.first { it.component1() == "Constitution" }.component3().toInt(), listOf("DC is 10 or half the damage, whichever is higher, up to 30."))) +
        saves.map { (a, _, save) ->
            val physical = a == "Strength" || a == "Dexterity"
            check("$a save", save.toInt(),
                if (physical && cond.any { it in listOf("Paralyzed", "Stunned", "Unconscious", "Petrified") }) listOf("You automatically fail this save.")
                else if (a == "Dexterity" && "Restrained" in cond) listOf("Disadvantage: Restrained.") else emptyList())
        } +
        saves.map { (a, mod, _) -> check("$a check", mod.toInt(), poor) } +
        skillLines.map { (n, bonus, _) -> check(n, bonus.toInt(), poor) }
}

fun Core.detail(id: String, key: String): String = load(id).let { c ->
    if (key == "Name") c.getString("Name") else c.optJSONObject("Details")?.optString(key) ?: ""
}

fun Core.setDetail(id: String, key: String, value: String) {
    val c = load(id)
    if (key == "Name") { if (value.isNotBlank()) c.put("Name", value) }
    else c.put("Details", (c.optJSONObject("Details") ?: JSONObject()).put(key, value))
    save(id, c)
}

/** The app never rolls: it says what to roll with your own dice. */
fun rollText(bonus: Int, mode: Int): String {
    val dice = when (mode) { 1 -> "Roll two d20s, use the higher"; 2 -> "Roll two d20s, use the lower"; else -> "Roll one d20" }
    return dice + when { bonus > 0 -> ", add +$bonus"; bonus < 0 -> ", subtract ${-bonus}"; else -> "" }
}
