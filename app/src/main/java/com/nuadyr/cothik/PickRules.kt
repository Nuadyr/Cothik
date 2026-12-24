package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject

data class Pick(val key: String, val label: String, val count: Int, val options: List<Pair<String, String>>, val chosen: List<String>)

fun picked(c: JSONObject, key: String) = c.optJSONObject("Picks")?.optJSONArray(key)?.strings() ?: emptyList()

fun Core.picks(id: String): List<Pick> {
    val c = load(id); val name = c.getString("ClassName"); val lv = c.getInt("Level"); val sub = c.optString("Subclass")
    val list = mutableListOf<Pick>()
    fun add(key: String, label: String, options: List<Pair<String, String>>, count: Int = 1) {
        if (count > 0 && options.isNotEmpty()) list += Pick(key, label, count, options, picked(c, key))
    }
    fun names(l: List<String>) = l.map { it to "" }
    fun table(key: String) = JSONArray().let { _ -> pickData.getJSONArray(key).objects().map { it.getString("name") to it.getString("summary") } }
    species[c.getString("Species")]?.optJSONObject("choice")?.let { add("species", it.getString("label"), names(it.getJSONArray("options").strings())) }
    val k = cls(c)
    add("languages", "Languages, besides Common", names(listOf("Common Sign Language", "Draconic", "Dwarvish", "Elvish",
        "Giant", "Gnomish", "Goblin", "Halfling", "Orc")), 2)
    val allSkills = skills.map { it.first }
    val background = backgrounds[c.getString("Background")]?.optString("feat") ?: ""
    when (c.getString("Species")) {
        "Elf" -> add("elfSkill", "Keen Senses skill", names(listOf("Insight", "Perception", "Survival")))
        "Human" -> {
            add("humanSkill", "Skillful: extra skill", names(allSkills))
            add("humanFeat", "Versatile: Origin feat", names(feats.values.filter { it.getString("category") == "Origin" }
                .map { it.getString("name") }.filter { it != background || it == "Skilled" }.sorted()))
        }
    }
    val origin = listOf(background) + picked(c, "humanFeat")
    if (origin.any { it.startsWith("Skilled") }) add("skilled", "Skilled: three skills", names(allSkills), 3)
    if (origin.any { it.startsWith("Magic Initiate") }) {
        val given = background.substringAfter('(', "").removeSuffix(")")
        if (given.isEmpty()) add("miClass", "Magic Initiate spell list", names(listOf("Cleric", "Druid", "Wizard")))
        val from = given.ifEmpty { picked(c, "miClass").firstOrNull() ?: "" }
        fun list(level: Int) = names(spells.filter { it.getInt("level") == level && from in it.getJSONArray("classes").strings() }.map { it.getString("name") })
        add("miCantrips", "Magic Initiate cantrips", list(0), 2)
        add("miSpell", "Magic Initiate level 1 spell", list(1))
    }
    add("skills", "Class skills", names((k.optJSONArray("skill_options")?.strings() ?: emptyList()).ifEmpty { allSkills } -
        (backgrounds[c.getString("Background")]?.optJSONArray("skill_proficiencies")?.strings() ?: emptyList()).toSet()), k.optInt("skill_choices"))
    val trained = picked(c, "skills") + (backgrounds[c.getString("Background")]?.optJSONArray("skill_proficiencies")?.strings() ?: emptyList())
    add("expertise", "Expertise", names(trained.distinct()), when (name) {
        "Rogue" -> if (lv >= 6) 4 else 2
        "Bard" -> if (lv >= 9) 4 else if (lv >= 2) 2 else 0
        "Ranger" -> if (lv >= 9) 2 else 0
        else -> 0
    })
    if (name == "Fighter" || (name in listOf("Paladin", "Ranger") && lv >= 2))
        add("style", "Fighting Style", feats.values.filter { it.getString("category") == "Fighting Style" }.map { it.getString("name") to "" })
    val row = progression.optJSONArray(name)?.getJSONObject(lv - 1)?.optJSONObject("extra")
    add("mastery", "Weapon Mastery", equipment.getJSONArray("weapons").objects().map { it.getString("name") to it.getString("mastery") },
        row?.optInt("weapon_mastery") ?: 0)
    when (name) {
        "Cleric" -> { add("order", "Divine Order", table("DivineOrders")); if (lv >= 7) add("strikes", "Blessed Strikes", table("BlessedStrikes")) }
        "Druid" -> { add("order", "Primal Order", table("PrimalOrders")); if (lv >= 7) add("fury", "Elemental Fury", table("ElementalFury"))
            if (sub == "Circle of the Land") add("land", "Land type", table("Lands")) }
        "Ranger" -> if (sub == "Hunter") { add("prey", "Hunter's Prey", table("Prey")); if (lv >= 7) add("defence", "Defensive Tactics", table("Defences")) }
        "Warlock" -> add("invocations", "Eldritch Invocations",
            pickData.getJSONArray("Invocations").objects().filter { it.getInt("level") <= lv }.map { it.getString("name") to it.getString("summary") },
            listOf(1, 2, 2, 5, 5, 7, 9, 12, 15, 18).count { lv >= it })
        "Sorcerer" -> add("metamagic", "Metamagic", table("Metamagic"), if (lv >= 17) 6 else if (lv >= 10) 4 else if (lv >= 2) 2 else 0)
    }
    return list
}

fun Core.togglePick(id: String, p: Pick, option: String) {
    val next = if (option in p.chosen) p.chosen - option else if (p.count == 1) listOf(option) else (p.chosen + option).takeLast(p.count)
    val c = load(id)
    save(id, c.put("Picks", (c.optJSONObject("Picks") ?: JSONObject()).put(p.key, JSONArray(next))))
}

fun landSpells(c: JSONObject): List<String> {
    val rows = when (picked(c, "land").firstOrNull()) {
        "Arid" -> listOf("Blur,Burning Hands,Fire Bolt", "Fireball", "Blight", "Wall of Stone")
        "Polar" -> listOf("Fog Cloud,Hold Person,Ray of Frost", "Sleet Storm", "Ice Storm", "Cone of Cold")
        "Temperate" -> listOf("Misty Step,Shocking Grasp,Sleep", "Lightning Bolt", "Freedom of Movement", "Tree Stride")
        "Tropical" -> listOf("Acid Splash,Ray of Sickness,Web", "Stinking Cloud", "Polymorph", "Insect Plague")
        else -> return emptyList()
    }
    return rows.filterIndexed { i, _ -> c.getInt("Level") >= listOf(3, 5, 7, 9)[i] }.flatMap { it.split(",") }
}

/** Feats from levelling, the Human choice and the background. */
fun Core.allFeats(c: JSONObject): List<String> = (c.getJSONArray("Feats").strings() + picked(c, "humanFeat") +
    listOfNotNull(backgrounds[c.getString("Background")]?.optString("feat"))).distinct()

fun Core.unfinished(id: String): List<String> {
    val choices = picks(id).filter { it.chosen.size < it.count }.map { it.label }
    val m = magic(id) ?: return choices
    val cantrips = m.mine.count { it.level == 0 }
    return choices + listOfNotNull("cantrips".takeIf { cantrips < m.cantrips }, "prepared spells".takeIf { m.mine.size - cantrips < m.prepared })
}
