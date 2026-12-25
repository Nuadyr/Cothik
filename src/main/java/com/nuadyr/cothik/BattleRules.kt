package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Attack(val name: String, val hit: Int, val damage: String, val note: String)
data class Fight(val active: Boolean, val round: Int, val movement: Int, val actions: Int, val strikes: Int, val perAction: Int,
    val bonus: Boolean, val reaction: Boolean, val canAct: Boolean, val effects: List<String>, val attacks: List<Attack>,
    val ac: Int, val canStand: Boolean, val rollNote: String, val saveNotes: List<Pair<String, String>>)

/** What each Weapon Mastery does, in the app's own words. */
fun masteryText(mastery: String, mod: Int, pb: Int) = when (mastery) {
    "Cleave" -> "after a melee hit, attack a second creature within 5 ft of the first and in your reach; leave your modifier off its damage unless negative. Once a turn"
    "Graze" -> if (mod > 0) "on a miss, still deal $mod damage of the weapon's type" else "no damage on a miss, as your modifier isn't above 0"
    "Nick" -> "make the Light weapon's extra attack as part of the Attack action, not a Bonus Action. Once a turn"
    "Push" -> "on a hit, push a Large or smaller creature up to 10 ft straight away"
    "Sap" -> "on a hit, the creature has Disadvantage on its next attack roll before your next turn starts"
    "Slow" -> "on a hit that deals damage, its Speed drops 10 ft until your next turn starts (this doesn't stack)"
    "Topple" -> "on a hit, you can force a Constitution save, DC ${8 + mod + pb}; on a failure it falls Prone"
    "Vex" -> "on a hit that deals damage, you have Advantage on your next attack roll against it before your next turn ends"
    else -> ""
}

fun Core.fight(id: String): Fight {
    val c = load(id); val k = kit(id); val name = c.getString("ClassName"); val lv = c.getInt("Level")
    val b = c.optJSONObject("Battle") ?: JSONObject()
    val effects = b.optJSONArray("effects")?.strings() ?: emptyList()
    val conditions = c.optJSONArray("Conditions")?.strings() ?: emptyList()
    var speed = if (k.speed == 0 || "Unconscious" in conditions) 0 else k.speed + listOf("Longstrider", "Large Form").count { it in effects } * EFFECT_STRIDE
    if ("Haste" in effects) speed *= 2
    if ("Slow" in effects) speed /= 2
    val per = when (name) {
        "Fighter" -> if (lv >= 20) 4 else if (lv >= 11) 3 else if (lv >= 5) 2 else 1
        "Barbarian", "Monk", "Paladin", "Ranger" -> if (lv >= 5) 2 else 1
        else -> 1
    }
    val extra = progression.optJSONArray(name)?.getJSONObject(lv - 1)?.optJSONObject("extra")
    val tired = 2 * c.optInt("Exhaustion")
    val str = mod(c, 0); val dex = mod(c, 1); val pb = prof(lv)
    val weapons = equipment.getJSONArray("weapons").objects()
    val attacks = k.weapons.ifEmpty { starterWeapons(c) }.mapNotNull { n -> weapons.firstOrNull { it.getString("name") == n } }.map { w ->
        val tags = w.getJSONArray("properties").strings()
        val ranged = w.optBoolean("ranged")
        val monk = name == "Monk" && !ranged && (!w.optBoolean("martial") || "Light" in tags)
        val m = if ("Finesse" in tags || monk) maxOf(str, dex) else if (ranged) dex else str
        val wn = w.getString("name"); val magic = magicBonus(c, wn)
        val trained = weaponTrained(c, w)
        val versatile = if (w.isNull("versatile_dice")) "" else w.optString("versatile_dice")
        val own = if (twoHanded(c, wn) && versatile.isNotEmpty()) versatile else w.getString("dice"); val die = extra?.optInt("martial_arts_die") ?: 0
        val dice = if (monk && die > (own.substringAfter('d', "0").toIntOrNull() ?: 0)) "1d$die" else own
        val notes = mutableListOf(tags.joinToString())
        if (versatile.isNotEmpty()) notes += if (twoHanded(c, wn)) "Held in two hands" else "Two hands: $versatile"
        if (w.getString("name") in picked(c, "mastery")) notes += "Mastery, ${w.optString("mastery")}: ${masteryText(w.optString("mastery"), m, pb)}"
        if (name == "Rogue" && (ranged || "Finesse" in tags)) notes += "Sneak Attack once a turn: +${extra?.optInt("sneak_attack_dice")}d6"
        if (name == "Barbarian" && !ranged && m == str) notes += "While raging: +${extra?.optInt("rage_damage")} damage"
        if (critFrom(c) < 20) notes += "Critical Hit on ${critFrom(c)} to 20"
        if (per > 1) notes += "$per attacks per action"
        val archery = if (ranged && "Archery" in picked(c, "style")) 2 else 0
        Attack(w.getString("name"), m + (if (trained) pb else 0) + archery + magic - tired,
            "$dice${if (m + magic > 0) "+${m + magic}" else if (m + magic < 0) "${m + magic}" else ""} ${w.getString("damage_type")}",
            notes.filter { it.isNotEmpty() }.joinToString(". "))
    } + Attack("Unarmed Strike", pb - tired + if (name == "Monk") maxOf(str, dex) else str,
        if (name == "Monk") "1d${progression.getJSONArray(name).getJSONObject(lv - 1).optJSONObject("extra")?.optInt("martial_arts_die", 6)}+${maxOf(str, dex)} Bludgeoning"
        else "${maxOf(0, 1 + str)} Bludgeoning", "")
    val canAct = conditions.none { it in listOf("Incapacitated", "Paralyzed", "Petrified", "Stunned", "Unconscious") }
    val actions = 1 + (if ("Haste" in effects) 1 else 0) + b.optInt("extra") - b.optInt("acted")
    val untrained = k.warnings.any { it.startsWith("Not trained") }
    val tiredness = c.optInt("Exhaustion")
    val canStand = "Prone" in conditions && speed > 0 && speed * (1 + b.optInt("dashes")) - b.optInt("moved") >= speed / 2
    val saveNotes = listOf("Strength", "Dexterity").map { it to saveNote(conditions, effects, tiredness, untrained, it) }
    return Fight(b.optBoolean("active"), b.optInt("round", 1), maxOf(0, speed * (1 + b.optInt("dashes")) - b.optInt("moved")),
        maxOf(0, actions), b.optInt("strikes"), per, b.optBoolean("bonus"), b.optBoolean("reaction"), canAct, effects, attacks,
        battleAc(id, effects), canStand, attackNote(conditions, effects, tiredness, untrained), saveNotes)
}

fun Core.turn(id: String, action: String, value: String = "") {
    val c = load(id); val f = fight(id)
    var b = c.optJSONObject("Battle") ?: JSONObject()
    fun newTurn() = listOf("moved", "dashes", "acted", "extra", "strikes").forEach { b.put(it, 0) }.also {
        b.put("bonus", false).put("reaction", false)
        b.optJSONArray("effects")?.let { e -> b.put("effects", JSONArray(e.strings() - setOf("Dodging", "Disengaged"))) }
    }
    fun useAction() { b.put("acted", b.optInt("acted") + 1).put("strikes", 0) }
    when (action) {
        "stand" -> if (f.canStand) {
            val speed = f.movement + b.optInt("moved")
            b.put("moved", b.optInt("moved") + speed / (1 + b.optInt("dashes")) / 2)
            c.put("Conditions", JSONArray(c.getJSONArray("Conditions").strings() - "Prone"))
        }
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
