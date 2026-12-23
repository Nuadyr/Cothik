package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Attack(val name: String, val hit: Int, val damage: String, val note: String)
data class Fight(val active: Boolean, val round: Int, val movement: Int, val actions: Int, val strikes: Int, val perAction: Int,
    val bonus: Boolean, val reaction: Boolean, val canAct: Boolean, val effects: List<String>, val attacks: List<Attack>)

fun Core.fight(id: String): Fight {
    val c = load(id); val k = kit(id); val name = c.getString("ClassName"); val lv = c.getInt("Level")
    val b = c.optJSONObject("Battle") ?: JSONObject()
    val effects = b.optJSONArray("effects")?.strings() ?: emptyList()
    val conditions = c.optJSONArray("Conditions")?.strings() ?: emptyList()
    var speed = if (k.speed == 0 || "Unconscious" in conditions) 0 else k.speed + if ("Longstrider" in effects) 10 else 0
    if ("Haste" in effects) speed *= 2
    if ("Slow" in effects) speed /= 2
    val per = when (name) {
        "Fighter" -> if (lv >= 20) 4 else if (lv >= 11) 3 else if (lv >= 5) 2 else 1
        "Barbarian", "Monk", "Paladin", "Ranger" -> if (lv >= 5) 2 else 1
        else -> 1
    }
    val training = cls(c).optString("weapon_proficiencies")
    val str = mod(c, 0); val dex = mod(c, 1); val pb = prof(lv)
    val weapons = equipment.getJSONArray("weapons").objects()
    val attacks = k.weapons.mapNotNull { n -> weapons.firstOrNull { it.getString("name") == n } }.map { w ->
        val tags = w.getJSONArray("properties").strings()
        val m = if ("Finesse" in tags) maxOf(str, dex) else if (w.optBoolean("ranged")) dex else str
        val limited = "property" in training
        val trained = !w.optBoolean("martial") || (training.contains("Martial", true) &&
            (!limited || "Light" in tags || (training.contains("Finesse") && "Finesse" in tags))) || picked(c, "order").any { it == "Protector" || it == "Warden" }
        val bonus = if (m == 0) "" else if (m > 0) "+$m" else "$m"
        Attack(w.getString("name"), m + if (trained) pb else 0, "${w.getString("dice")}$bonus ${w.getString("damage_type")}",
            tags.joinToString())
    } + Attack("Unarmed Strike", pb + if (name == "Monk") maxOf(str, dex) else str,
        if (name == "Monk") "1d${progression.getJSONArray(name).getJSONObject(lv - 1).optJSONObject("extra")?.optInt("martial_arts_die", 6)}+${maxOf(str, dex)} Bludgeoning"
        else "${maxOf(0, 1 + str)} Bludgeoning", "")
    val canAct = conditions.none { it in listOf("Incapacitated", "Paralyzed", "Petrified", "Stunned", "Unconscious") }
    val actions = 1 + (if ("Haste" in effects) 1 else 0) + b.optInt("extra") - b.optInt("acted")
    return Fight(b.optBoolean("active"), b.optInt("round", 1), maxOf(0, speed * (1 + b.optInt("dashes")) - b.optInt("moved")),
        maxOf(0, actions), b.optInt("strikes"), per, b.optBoolean("bonus"), b.optBoolean("reaction"), canAct, effects, attacks)
}

fun Core.turn(id: String, action: String, value: String = "") {
    val c = load(id); val f = fight(id)
    var b = c.optJSONObject("Battle") ?: JSONObject()
    fun newTurn() = listOf("moved", "dashes", "acted", "extra", "strikes").forEach { b.put(it, 0) }.also { b.put("bonus", false).put("reaction", false) }
    fun useAction() { b.put("acted", b.optInt("acted") + 1).put("strikes", 0) }
    when (action) {
        "start" -> { b = JSONObject().put("active", true).put("round", 1) }
        "end" -> b = JSONObject()
        "next" -> { newTurn(); b.put("round", f.round + 1) }
        "move" -> b.put("moved", b.optInt("moved") + 5)
        "dash" -> if (f.canAct && f.actions > 0) { useAction(); b.put("dashes", b.optInt("dashes") + 1) }
        "action" -> if (f.canAct && f.actions > 0) useAction()
        "attack" -> if (f.canAct) {
            if (b.optInt("strikes") > 0) b.put("strikes", (f.strikes + 1) % f.perAction)
            else if (f.actions > 0) { useAction(); b.put("strikes", 1 % f.perAction) }
        }
        "surge" -> b.put("extra", b.optInt("extra") + 1)
        "bonus" -> b.put("bonus", !f.bonus)
        "reaction" -> b.put("reaction", !f.reaction)
        "effect" -> b.put("effects", JSONArray(if (value in f.effects) f.effects - value else f.effects + value))
    }
    save(id, c.put("Battle", b))
}
