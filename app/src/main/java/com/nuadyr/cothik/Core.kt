package com.nuadyr.cothik
import org.json.JSONArray
import org.json.JSONObject
import java.io.File

val abilities = listOf("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma")
fun JSONArray.strings() = List(length()) { getString(it) }
fun JSONArray.objects() = List(length()) { getJSONObject(it) }
private fun JSONObject.list(k: String) = optJSONArray(k)?.strings() ?: emptyList()
private fun arr(l: Collection<*>) = JSONArray(l)
private fun signed(n: Int) = if (n >= 0) "+$n" else "$n"
private val xpFor = listOf(0, 300, 900, 2700, 6500, 14000, 23000, 34000, 48000, 64000, 85000, 100000, 120000, 140000, 165000, 195000, 225000, 265000, 305000, 355000)
val skills = ("Acrobatics:1,Animal Handling:4,Arcana:3,Athletics:0,Deception:5,History:3,Insight:4,Intimidation:5,Investigation:3," +
    "Medicine:4,Nature:3,Perception:4,Performance:5,Persuasion:5,Religion:3,Sleight of Hand:1,Stealth:1,Survival:4")
    .split(",").map { it.substringBefore(':') to it.substringAfter(':').toInt() }

/** Rules and storage. One JSON file per character. */
class Core(private val dir: File, private val data: (String) -> String) {
    private fun table(n: String) = JSONArray(data("$n.json")).objects().associateBy { it.getString("name") }
    val spells by lazy { JSONArray(data("spells.json")).objects() }
    val pickData by lazy { JSONObject(data("picks.json")) }
    val equipment by lazy { JSONObject(data("equipment.json")) }
    val classes by lazy { table("classes") }
    val species by lazy { table("species") }
    val backgrounds by lazy { table("backgrounds") }
    val feats by lazy { table("feats") }
    val progression by lazy { JSONObject(data("progression.json")) }

    private fun file(id: String, ext: String = "json") = File(dir, "$id.$ext")
    fun load(id: String) = JSONObject(file(id).readText())
    fun save(id: String, c: JSONObject) { dir.mkdirs(); file(id, "tmp").apply { writeText(c.toString()); renameTo(file(id)) } }

    fun score(c: JSONObject, i: Int) = c.getJSONArray("Scores").getInt(i)
    fun mod(c: JSONObject, i: Int) = Math.floorDiv(score(c, i) - 10, 2)
    fun prof(level: Int) = 2 + (level - 1) / 4
    fun cls(c: JSONObject) = classes.getValue(c.getString("ClassName"))
    private fun effects(name: String) = feats[name.substringBefore(" (")]?.optJSONObject("effects")

    fun maxHp(c: JSONObject): Int {
        val die = cls(c).getInt("hit_die"); val con = mod(c, 2); val level = c.getInt("Level")
        val rolls = c.getJSONArray("HpRolls")
        val base = die + con + (2..level).sumOf { rolls.optInt(it - 2, die / 2 + 1) + con }
        val perLevel = (species[c.getString("Species")]?.optJSONObject("effects")?.optInt("hp_per_level") ?: 0) +
            allFeats(c).sumOf { effects(it)?.optInt("hp_per_level") ?: 0 } +
            if (c.getString("ClassName") == "Sorcerer" && level >= 3 && c.optString("Subclass") == "Draconic Sorcery") 1 else 0
        return maxOf(base, 1) + perLevel * level
    }

    fun sheet(c: JSONObject): List<String> {
        val level = c.getInt("Level"); val name = c.getString("ClassName"); val pb = prof(level)
        val bg = backgrounds[c.getString("Background")]
        val trained = (bg?.list("skill_proficiencies") ?: emptyList()) + c.list("SkillProficiencies") + picked(c, "skills") + picked(c, "humanSkill") + picked(c, "elfSkill") + picked(c, "skilled")
        val tired = 2 * c.optInt("Exhaustion")
        fun skill(k: Pair<String, Int>) = mod(c, k.second) - tired +
            if (k.first in picked(c, "expertise")) pb * 2 else if (k.first in trained) pb else if (name == "Bard" && level >= 2) pb / 2 else 0
        val aura = if (name == "Paladin" && level >= 6) maxOf(1, mod(c, 5)) else 0
        val init = mod(c, 1) - tired + if (allFeats(c).any { effects(it)?.optBoolean("initiative_pb") == true }) pb else 0
        val saves = cls(c).list("saving_throws") + c.list("ExtraSaves")
        return listOf("Level $level ${c.getString("Species")} $name, ${c.getString("Background")}",
            "Hit points ${maxHp(c)} · Proficiency +$pb",
            "Initiative ${signed(init)} · Passive Perception ${10 + skill(skills.first { it.first == "Perception" })}") +
            abilities.mapIndexed { i, a ->
                val p = a in saves || (name == "Monk" && level >= 14) || (name == "Rogue" && level >= 15 && i >= 4)
                "$a ${score(c, i)} (${signed(mod(c, i))}) · Save ${signed(mod(c, i) + (if (p) pb else 0) + aura - tired)}${if (p) " proficient" else ""}"
            } + skills.map { "${it.first} ${signed(skill(it))}${if (it.first in trained) " proficient" else ""}" } +
            listOf("Traits: " + (species[c.getString("Species")]?.list("traits")?.joinToString() ?: ""),
                "Feats: " + allFeats(c).joinToString(),
                "Languages: " + (listOf("Common") + picked(c, "languages")).joinToString(),
                "Magic Initiate: " + (picked(c, "miCantrips") + picked(c, "miSpell")).joinToString().ifEmpty { "none" })
    }

    private fun primary(className: String): List<String> {
        val text = classes[className]?.optString("primary_ability") ?: ""
        return abilities.filter { it in text }.sortedBy { text.indexOf(it) }
    }

    private fun bonuses(className: String, background: String): List<Pair<String, List<Int>>> {
        val three = backgrounds[background]?.list("ability_scores") ?: return emptyList()
        val first = (primary(className) + "Constitution").first()
        val pairs = three.sortedByDescending { it == first }.flatMap { two -> three.filter { it != two }.map { one ->
            "+2 $two, +1 $one" to abilities.map { if (it == two) 2 else if (it == one) 1 else 0 } } }
        return pairs + ("+1 " + three.joinToString() to abilities.map { if (it in three) 1 else 0 })
    }

    private fun levelInfo(id: String, chosen: String): JSONObject {
        val c = load(id); if (chosen.isNotEmpty()) c.put("Subclass", chosen)
        val level = c.getInt("Level"); val to = minOf(20, level + 1); val k = cls(c); val name = c.getString("ClassName")
        val die = k.getInt("hit_die"); val sub = c.optString("Subclass")
        val features = ((k.optJSONArray("features")?.objects() ?: emptyList()) +
            (k.optJSONObject("subclass_features")?.optJSONArray(sub)?.objects() ?: emptyList()))
            .filter { it.getInt("level") == to }.map { "${it.getString("name")}. ${it.optString("summary")}" }
        val asiLevels = k.optJSONArray("asi_levels")?.strings()?.map { it.toInt() }?.ifEmpty { null } ?: listOf(4, 8, 12, 16, 19)
        val main = primary(name).plus("Constitution").filter { score(c, abilities.indexOf(it)) < 20 }
        val top = main.firstOrNull() ?: ""
        val room = if (top.isEmpty()) 0 else 20 - score(c, abilities.indexOf(top))
        val even = room >= 2 && score(c, abilities.indexOf(top)) % 2 == 0
        val picks = listOf(top, if (even) top else main.getOrElse(1) { top })
        val epic = to == 19
        val names = feats.values.filter { val cat = it.getString("category")
            (cat == "General" || (epic && cat == "Epic Boon")) && it.getString("name") != "Ability Score Improvement" }.map { it.getString("name") }.sorted()
        val third = (name == "Fighter" && sub == "Eldritch Knight") || (name == "Rogue" && sub == "Arcane Trickster")
        val rows = progression.optJSONArray(if (third && to >= 3) sub else name)
        val spells = mutableListOf<String>()
        if (rows != null && to > 1) {
            val now = rows.getJSONObject(to - 1); val was = rows.getJSONObject(to - 2)
            fun top(r: JSONObject) = r.getJSONArray("slots").strings().indexOfLast { it != "0" }
            if (now.optInt("cantrips") > was.optInt("cantrips") || now.optInt("prepared") > was.optInt("prepared") || top(now) > top(was)) {
                spells += "Cantrips ${now.optInt("cantrips")}, prepared spells ${now.optInt("prepared")}"
                now.getJSONArray("slots").strings().forEachIndexed { i, n -> if (n != "0") spells += "$n slots at level ${i + 1}" }
            }
        }
        return JSONObject().put("level", level).put("die", die).put("fixed", die / 2 + 1).put("xp", c.optInt("Xp"))
            .put("next", if (level < 20) xpFor[level] else 0).put("features", arr(features)).put("asi", to in asiLevels).put("epic", epic)
            .put("picks", arr(picks.filter { it.isNotEmpty() })).put("reason", "Suggested from your class's main abilities.")
            .put("saves", arr(k.list("saving_throws") + c.list("ExtraSaves")))
            .put("allowed", JSONObject().also { o -> names.forEach { n -> feats[n]?.optJSONArray("asi_abilities")?.let { o.put(n, it) } } })
            .put("needs", JSONObject().also { o -> names.forEach { n -> feats[n]?.let { if (!it.isNull("prerequisite")) o.put(n, it.optString("prerequisite")) } } })
            .put("feats", arr(names)).put("raises", arr(names.filter { effects(it)?.optBoolean("asi_any") == true }))
            .put("subclass", to >= k.optInt("subclass_level", 3).let { if (it <= 0) 3 else it } && load(id).optString("Subclass").isBlank())
            .put("subclasses", arr(k.list("subclasses"))).put("spells", arr(spells)).put("undo", file(id, "undo").exists())
    }

    private fun levelUp(id: String, a: Map<String, Any>) {
        val c = load(id); val to = c.getInt("Level") + 1; val hpBefore = maxHp(c)
        if (to > 20) return
        file(id, "undo").writeText(c.toString())
        fun arg(k: String) = a[k]?.toString() ?: ""
        var feat = arg("feat"); val info = feats[feat]
        val cap = if (info?.optString("category") == "Epic Boon") 30 else 20
        val die = cls(c).getInt("hit_die")
        val rolls = c.getJSONArray("HpRolls")
        while (rolls.length() < to - 2) rolls.put(die / 2 + 1)
        rolls.put(to - 2, (arg("hp").toIntOrNull() ?: (die / 2 + 1)).coerceIn(1, die))
        val scores = c.getJSONArray("Scores")
        fun raise(n: String, by: Int, max: Int) { val i = abilities.indexOf(n); if (i >= 0 && scores.getInt(i) < max) scores.put(i, minOf(max, scores.getInt(i) + by)) }
        val asiKeys = if (feat.isEmpty()) listOf("a1", "a2") else if (info?.optJSONObject("effects")?.optBoolean("asi_any") == true) listOf("a1") else emptyList()
        val allowed = info?.list("asi_abilities") ?: emptyList()
        if (levelInfo(id, "").getBoolean("asi")) asiKeys.forEach { if (allowed.isEmpty() || arg(it) in allowed) raise(arg(it), 1, cap) }
        if (feat == "Resilient") { feat = "Resilient (${arg("save")})"; c.getJSONArray("ExtraSaves").put(arg("save")) }
        if (feat.isNotEmpty()) c.getJSONArray("Feats").put(feat)
        if (arg("subclass").isNotBlank()) c.put("Subclass", arg("subclass").trim())
        if (to == 20) when (c.getString("ClassName")) {
            "Barbarian" -> listOf("Strength", "Constitution").forEach { raise(it, 4, 25) }
            "Monk" -> listOf("Dexterity", "Wisdom").forEach { raise(it, 4, 25) }
        }
        c.put("Level", to).put("Xp", maxOf(c.optInt("Xp"), xpFor[to - 1]))
        if (c.optInt("Hp") > 0) c.put("Hp", c.getInt("Hp") + maxHp(c) - hpBefore)
        save(id, c)
    }

    fun call(op: String, args: Map<String, Any> = emptyMap()): JSONObject {
        fun arg(k: String) = args[k]?.toString() ?: ""
        val id = arg("id")
        when (op) {
            "options" -> return JSONObject().put("classes", arr(classes.keys)).put("species", arr(species.keys)).put("backgrounds", arr(backgrounds.keys))
            "species_info" -> {
                val s = species.getValue(arg("species"))
                // Aasimar pick their revelation on each use, not at creation.
                val c = s.optJSONObject("choice")?.takeUnless { arg("species") == "Aasimar" }
                return JSONObject().put("label", c?.getString("label") ?: "")
                    .put("options", c?.getJSONArray("options") ?: JSONArray())
                    .put("gives", c?.optJSONObject("gives") ?: JSONObject())
                    .put("sizes", arr(s.getString("size").split(" or ")))
                    .put("traits", s.getJSONArray("trait_summaries"))
            }
            "suggest" -> {
                val order = (primary(arg("class")) + listOf(2, 1, 4, 5, 3, 0).map { abilities[it] }).distinct()
                val array = listOf(15, 14, 13, 12, 10, 8)
                return JSONObject().put("scores", arr(abilities.map { array[order.indexOf(it)].toString() }))
                    .put("bonuses", arr(bonuses(arg("class"), arg("background")).map { it.first }))
            }
            "create" -> {
                val bonus = bonuses(arg("class"), arg("background")).firstOrNull { it.first == arg("bonus") }?.second
                val scores = (args["scores"] as List<*>).mapIndexed { i, v -> v.toString().toInt() + (bonus?.get(i) ?: 0) }
                save("c" + System.currentTimeMillis(), JSONObject().also { it.put("ClassName", arg("class")).put("Background", arg("background")); startingGear(it, arg("kit").ifEmpty { "A" }) }.put("Name", arg("name")).put("ClassName", arg("class"))
                    .put("Species", arg("species")).put("Size", arg("size"))
                    .put("Picks", JSONObject().apply { if (arg("choice").isNotEmpty()) put("species", arr(listOf(arg("choice")))) }).put("Background", arg("background")).put("Level", 1).put("Xp", 0).put("Subclass", "")
                    .put("Scores", arr(scores)).put("HpRolls", JSONArray()).put("Feats", JSONArray())
                    .put("ExtraSaves", JSONArray()).put("SkillProficiencies", JSONArray()))
            }
            "delete" -> { file(id).delete(); file(id, "undo").delete() }
            "sheet" -> load(id).let { return JSONObject().put("name", it.getString("Name")).put("lines", arr(sheet(it))) }
            "set_xp" -> { save(id, load(id).put("Xp", arg("xp").toIntOrNull() ?: 0)); return JSONObject() }
            "level" -> return levelInfo(id, arg("subclass"))
            "level_up" -> { levelUp(id, args); return JSONObject() }
            "level_undo" -> { save(id, JSONObject(file(id, "undo").readText())); file(id, "undo").delete(); return JSONObject() }
        }
        val saved = dir.listFiles { f -> f.extension == "json" }?.sortedByDescending { it.lastModified() } ?: emptyList()
        return JSONObject().put("list", arr(saved.map { f ->
            val c = JSONObject(f.readText())
            JSONObject().put("id", f.nameWithoutExtension).put("name", c.getString("Name")).put("about", "Level ${c.getInt("Level")} ${c.getString("ClassName")}")
        }))
    }
}
