package com.nuadyr.cothik
import org.json.JSONObject

/** Ported from the C# Dice, SpellBook and Magic Initiate picks. */

private val plainDice = Regex("^(\\d+)d(\\d+)$")
private val damageText = Regex("^(\\d+d\\d+)(\\s*\\+\\s*\\d+)?\\s*(.*)$")
private val upcastText = Regex("^\\+(\\d+(?:d\\d+)?) for each slot level above (\\d+)$")
private val cantripSteps = listOf(5, 11, 17)
private const val ABILITY_MARKER = " + spellcasting modifier"
val initiateLists = listOf("Cleric", "Druid", "Wizard")

fun cantripTier(level: Int) = 1 + cantripSteps.count { level >= it }

fun addDice(base: String, increase: String, steps: Int): String {
    if (steps <= 0) return base
    val b = plainDice.find(base.trim()); val i = plainDice.find(increase.trim())
    if (b != null && i != null && b.groupValues[2] == i.groupValues[2])
        return "${b.groupValues[1].toInt() + steps * i.groupValues[1].toInt()}d${b.groupValues[2]}"
    val flat = increase.toIntOrNull()
    val extra = if (i != null) "${steps * i.groupValues[1].toInt()}d${i.groupValues[2]}" else flat?.let { "${steps * it}" } ?: increase
    return "$base + $extra"
}

private fun Spell.upcastDice(dice: String, slot: Int): String {
    val m = upcastText.find(upcast) ?: return dice
    return addDice(dice, m.groupValues[1], slot - m.groupValues[2].toInt())
}

/** Cantrips scale by character level, other spells by the slot used. */
fun Spell.damageAt(characterLevel: Int, slot: Int): String {
    val m = damageText.find(damage) ?: return damage
    var dice = m.groupValues[1]
    val flat = m.groupValues[2].replace(" ", ""); val type = m.groupValues[3]
    if (beams) return "${cantripTier(characterLevel)} beam(s), $dice $type each"
    if (level == 0 && scales) dice = "${dice.substringBefore('d').toInt() * cantripTier(characterLevel)}d${dice.substringAfter('d')}"
    else if (level > 0) dice = upcastDice(dice, slot)
    return "$dice$flat $type".trim()
}

fun Spell.healingAt(slot: Int, modifier: Int): String {
    if (healing.isEmpty()) return ""
    val addModifier = healing.endsWith(ABILITY_MARKER)
    val dice = upcastDice(healing.removeSuffix(ABILITY_MARKER), slot)
    val sign = if (modifier < 0) "-" else "+"
    return if (addModifier) "$dice $sign ${kotlin.math.abs(modifier)}" else dice
}

/** The spell lists of each Magic Initiate the character has. */
fun Core.initiateSources(c: JSONObject) = allFeats(c).filter { it.startsWith("Magic Initiate") }
    .flatMap { f -> if ('(' in f) listOf(f.substringAfter('(').trimEnd(')')) else picked(c, "mi-list") }.distinct()

fun Core.featSpells(c: JSONObject) = initiateSources(c).flatMap { picked(c, "mi-cantrips-$it") + picked(c, "mi-spell-$it") }
