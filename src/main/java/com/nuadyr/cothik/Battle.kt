package com.nuadyr.cothik
import org.json.JSONObject

/** Ported from the C# Battle and LimitedUse: effects on you, roll notes, knock-outs and ability notes. */

const val EFFECT_STRIDE = 10
private const val MAGE_ARMOR_BASE = 13
private const val AC_STEP = 2
private const val EXHAUSTION_STEP = 2

val conditionText = mapOf(
    "Blinded" to "Your attacks have disadvantage; attacks on you have advantage.",
    "Charmed" to "You can't attack the charmer.",
    "Deafened" to "You can't hear.",
    "Frightened" to "Disadvantage while you see the source. Don't move closer.",
    "Grappled" to "Speed 0. Disadvantage attacking anyone but the grappler.",
    "Incapacitated" to "No actions or reactions. Concentration ends.",
    "Invisible" to "Your attacks have advantage.",
    "Paralyzed" to "Can't act or move. You fail STR and DEX saves.",
    "Petrified" to "Turned to stone. Can't act or move.",
    "Poisoned" to "Disadvantage on attacks and ability checks.",
    "Prone" to "Disadvantage on attacks. Standing costs half your speed.",
    "Restrained" to "Speed 0. Disadvantage on attacks and DEX saves.",
    "Stunned" to "Can't act. You fail STR and DEX saves.",
    "Unconscious" to "Can't act or move. You drop what you hold.",
)

val effectText = mapOf(
    "Bless" to "Add 1d4 to attacks and saves.",
    "Bane" to "Subtract 1d4 from attacks and saves.",
    "Haste" to "Double speed, +2 AC, one limited extra action.",
    "Slow" to "Half speed, -2 AC and DEX saves, no reactions.",
    "Shield of Faith" to "+2 AC.",
    "Mage Armor" to "AC is 13 + DEX modifier if unarmoured.",
    "Longstrider" to "+10 ft speed.",
    "Large Form" to "Large: +10 ft speed, advantage on Strength checks.",
    "Faerie Fire" to "Attacks on you have advantage.",
    "Hex or Hunter's Mark" to "Its caster deals extra damage to you.",
    "Dodging" to "Attacks on you have disadvantage; advantage on DEX saves.",
    "Disengaged" to "Your movement provokes no opportunity attacks.",
)

private fun rollWords(up: Boolean, down: Boolean) = when {
    up == down -> "Roll one d20."
    up -> "ADVANTAGE: roll two d20, keep the higher."
    else -> "DISADVANTAGE: roll two d20, keep the lower."
}

private fun common(effects: List<String>, exhaustion: Int) = listOfNotNull(
    "Add 1d4 (Bless).".takeIf { "Bless" in effects },
    "Subtract 1d4 (Bane).".takeIf { "Bane" in effects },
    "Subtract ${EXHAUSTION_STEP * exhaustion} (exhaustion, already in the number).".takeIf { exhaustion > 0 },
)

fun attackNote(conditions: List<String>, effects: List<String>, exhaustion: Int, untrained: Boolean): String {
    val down = untrained || conditions.any { it in listOf("Blinded", "Frightened", "Poisoned", "Prone", "Restrained", "Grappled") }
    return (listOf(rollWords("Invisible" in conditions, down)) + common(effects, exhaustion)).joinToString(" ")
}

fun saveNote(conditions: List<String>, effects: List<String>, exhaustion: Int, untrained: Boolean, ability: String): String {
    val body = ability == "Strength" || ability == "Dexterity"
    val dex = ability == "Dexterity"
    if (body && conditions.any { it in listOf("Stunned", "Paralyzed", "Petrified", "Unconscious") })
        return "Automatic fail. Tell the DM, no roll needed."
    val down = (dex && "Restrained" in conditions) || (body && untrained)
    val up = dex && ("Dodging" in effects || "Haste" in effects)
    val slow = "Subtract $AC_STEP (Slow).".takeIf { dex && "Slow" in effects }
    return (listOf(rollWords(up, down)) + common(effects, exhaustion) + listOfNotNull(slow)).joinToString(" ")
}

fun Core.battleAc(id: String, effects: List<String>): Int {
    val c = load(id); val k = kit(id)
    var ac = k.ac
    if ("Mage Armor" in effects && k.armor == "None") {
        val shield = if (k.shield) AC_STEP else 0
        ac = maxOf(ac, MAGE_ARMOR_BASE + mod(c, 1) + shield)
    }
    if ("Shield of Faith" in effects) ac += AC_STEP
    if ("Haste" in effects) ac += AC_STEP
    if ("Slow" in effects) ac -= AC_STEP
    return ac
}

/** During a fight, falling to 0 HP knocks you out and prone; healing from 0 wakes you. */
fun knockOut(c: JSONObject, before: Int, after: Int, conditions: List<String>): List<String> = when {
    c.optJSONObject("Battle")?.optBoolean("active") != true -> conditions
    before > 0 && after == 0 -> (conditions + listOf("Unconscious", "Prone")).distinct()
    before == 0 && after > 0 -> conditions - "Unconscious"
    else -> conditions
}

fun Core.useNote(c: JSONObject, name: String): String {
    val level = c.getInt("Level"); val pb = prof(level)
    val extra = progression.optJSONArray(c.getString("ClassName"))?.getJSONObject(level - 1)?.optJSONObject("extra")
    return when (name) {
        "Rage" -> "Bonus Action, lasts 1 minute. Extra damage +${extra?.optInt("rage_damage")}."
        "Bardic Inspiration" -> "Gives a d${extra?.optInt("bardic_inspiration_die")} to an ally."
        "Divine Intervention" -> "Cast a Cleric spell of level 5 or lower free."
        "Second Wind" -> "Heal 1d10 + $level."
        "Lay On Hands" -> "A pool of Hit Points. Spend as many as you like."
        "Tireless" -> "Temporary HP: 1d8 + Wisdom."
        "Arcane Recovery" -> "Recover slots worth up to ${(level + 1) / 2} levels on a Short Rest."
        "Intimidating Presence" -> "A Rage use restores it."
        "Dragon Wings" -> "3 Sorcery Points restore it."
        "Hurl Through Hell" -> "A Pact slot restores it."
        "Healing Hands" -> "Touch a creature. Roll ${pb}d4: it regains that many Hit Points."
        "Celestial Revelation" -> "Pick wings, radiance or shroud. Lasts 1 minute."
        "Stonecunning" -> "Bonus Action: Tremorsense 60 ft for 10 minutes while touching stone."
        "Draconic Flight" -> "Bonus Action: fly at your Speed for 10 minutes."
        "Large Form" -> "Bonus Action: Large for 10 minutes, +10 ft Speed, advantage on Strength checks."
        "Adrenaline Rush" -> "Dash and gain $pb temporary Hit Points."
        "Relentless Endurance" -> "At 0 Hit Points, drop to 1 instead."
        "Speak with Animals" -> "Cast it without a spell slot."
        else -> if (name.startsWith("Free ")) "Cast it without a spell slot." else ""
    }
}

/** Species spells of level 1 or higher get one free cast each. */
fun Core.freeCasts(c: JSONObject): List<String> {
    val levelled = (speciesSpells(c) + featSpells(c)).distinct().filter { n -> spells.any { it.getString("name") == n && it.getInt("level") > 0 } }
    return levelled.filter { it != "Speak with Animals" }.map { "Free $it" }
}
