package com.nuadyr.cothik
import org.json.JSONObject

/** Ported from the C# Rules, Features and Effects: what class, species, feats and subclass add up to. */

private const val SUBCLASS_LEVEL = 3
private const val MAX_LEVEL = 20
private const val CONCENTRATION_MIN_DC = 10
private const val CONCENTRATION_MAX_DC = 30
private val knowledgeSkills = listOf("Arcana", "History", "Investigation", "Medicine", "Nature", "Religion")

fun subclassOf(c: JSONObject) = if (c.getInt("Level") >= SUBCLASS_LEVEL) c.optString("Subclass").trim() else ""
fun levelForXp(xp: Int) = xpFor.indexOfLast { xp >= it } + 1
fun concentrationDc(damage: Int) = (damage / 2).coerceIn(CONCENTRATION_MIN_DC, CONCENTRATION_MAX_DC)

// ---- Features

data class Feature(val name: String, val summary: String, val level: Int)

private fun JSONObject.features(c: JSONObject) = optJSONObject("subclass_features")?.optJSONArray(subclassOf(c))
    ?.objects().orEmpty()

private fun reached(list: List<JSONObject>, level: Int) = list.filter { it.getInt("level") <= level }
    .map { Feature(it.getString("name"), it.optString("summary"), it.getInt("level")) }

fun Core.classFeatures(c: JSONObject) = reached(cls(c).optJSONArray("features")?.objects().orEmpty(), c.getInt("Level"))
fun Core.subclassFeatures(c: JSONObject) = reached(cls(c).features(c), c.getInt("Level"))

fun Core.attacksPerAction(c: JSONObject): Int {
    val names = classFeatures(c).map { it.name }
    return when {
        "Three Extra Attacks" in names -> 4
        "Two Extra Attacks" in names -> 3
        "Extra Attack" in names -> 2
        else -> 1
    }
}

// ---- Feats

/** Background feat, a species feat pick, taken feats and Fighting Styles. */
fun Core.allFeats(c: JSONObject): List<String> = (
    listOfNotNull(backgrounds[c.getString("Background")]?.optString("feat")) +
        picked(c, "species").filter { it.substringBefore(" (") in feats } +
        c.optJSONArray("Feats")?.strings().orEmpty() + picked(c, "style")
    ).filter { it.isNotBlank() }.distinctBy { it.lowercase() }

fun Core.hasFeat(c: JSONObject, name: String) =
    allFeats(c).any { it.equals(name, true) || it.startsWith("$name (", true) }

// ---- Expertise

fun expertiseAllowed(className: String, level: Int) = when (className) {
    "Rogue" -> if (level >= 6) 4 else 2
    "Bard" -> if (level >= 9) 4 else if (level >= 2) 2 else 0
    "Ranger" -> if (level >= 9) 3 else if (level >= 2) 1 else 0
    "Wizard" -> if (level >= 2) 1 else 0
    else -> 0
}

fun expertiseOptions(className: String, trained: List<String>) =
    trained.distinct().filter { className != "Wizard" || it in knowledgeSkills }

// ---- Species

private val speciesSpellTable = mapOf(
    "Drow" to listOf("Dancing Lights" to 1, "Faerie Fire" to 3, "Darkness" to 5),
    "High Elf" to listOf("Prestidigitation" to 1, "Detect Magic" to 3, "Misty Step" to 5),
    "Wood Elf" to listOf("Druidcraft" to 1, "Longstrider" to 3, "Pass without Trace" to 5),
    "Forest Gnome" to listOf("Minor Illusion" to 1, "Speak with Animals" to 1),
    "Rock Gnome" to listOf("Mending" to 1, "Prestidigitation" to 1),
    "Abyssal" to listOf("Poison Spray" to 1, "Ray of Sickness" to 3, "Hold Person" to 5),
    "Chthonic" to listOf("Chill Touch" to 1, "False Life" to 3, "Ray of Enfeeblement" to 5),
    "Infernal" to listOf("Fire Bolt" to 1, "Hellish Rebuke" to 3, "Darkness" to 5),
)

fun speciesSpells(c: JSONObject): List<String> {
    val fixed = when (c.getString("Species")) {
        "Aasimar" -> listOf("Light" to 1)
        "Tiefling" -> listOf("Thaumaturgy" to 1)
        else -> emptyList()
    }
    val chosen = speciesSpellTable[picked(c, "species").firstOrNull()].orEmpty()
    return (fixed + chosen).filter { c.getInt("Level") >= it.second }.map { it.first }
}

fun Core.resistances(c: JSONObject): List<String> {
    val sp = species[c.getString("Species")] ?: return emptyList()
    val fixed = sp.optJSONObject("effects")?.optJSONArray("resistances")?.strings().orEmpty()
    val chosen = sp.optJSONObject("choice")?.optJSONObject("resistance")
        ?.optString(picked(c, "species").firstOrNull() ?: "").orEmpty()
    val fiend = if (c.getString("ClassName") == "Warlock" && c.getInt("Level") >= 10 && subclassOf(c) == "Fiend Patron")
        picked(c, "fiend-resist") else emptyList()
    return (fixed + chosen + fiend).filter { it.isNotEmpty() }.distinct()
}

// ---- Starting weapons

private val optionPrefix = Regex("^([A-Z]:\\s*)?(\\d+\\s+)?")

/** Weapons from starting equipment option A (or the chosen one), so attacks work with no setup. */
fun Core.starterWeapons(c: JSONObject): List<String> {
    val kits = cls(c).optJSONArray("starting_equipment")?.strings().orEmpty()
    val letter = c.optString("StartingKit").trim().uppercase()
    val line = kits.firstOrNull { it.startsWith("$letter:") } ?: kits.firstOrNull { it.startsWith("A:") } ?: ""
    val names = equipment.getJSONArray("weapons").objects().map { it.getString("name") }
    return line.split(',', '(', ')').map { it.trim().replace(optionPrefix, "") }
        .mapNotNull { token -> names.firstOrNull { token.equals(it, true) || token.equals("${it}s", true) } }
        .distinct()
}
