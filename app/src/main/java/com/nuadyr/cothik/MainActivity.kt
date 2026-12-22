package com.nuadyr.cothik
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import org.json.JSONArray
import org.json.JSONObject

val abilities = listOf("Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma")
fun JSONArray.objects() = List(length()) { getJSONObject(it) }
fun JSONArray.strings() = List(length()) { getString(it) }
fun signed(n: Int) = if (n >= 0) "+$n" else "$n"

class MainActivity : ComponentActivity() {
    private fun data(n: String) = JSONArray(assets.open("$n.json").bufferedReader().use { it.readText() }).objects()
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val prefs = getSharedPreferences("characters", MODE_PRIVATE)
        val sets = listOf("classes", "species", "backgrounds").map { data(it) }
        setContent { CothikTheme { Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
            var saved by remember { mutableStateOf(JSONArray(prefs.getString("all", "[]")).objects()) }
            var creating by rememberSaveable { mutableStateOf(false) }
            var open by rememberSaveable { mutableStateOf(-1) }
            fun store(list: List<JSONObject>) { saved = list; prefs.edit().putString("all", JSONArray(list).toString()).apply() }
            BackHandler(creating || open >= 0) { creating = false; open = -1 }
            Column(Modifier.safeDrawingPadding().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                when {
                    creating -> Create(sets) { store(saved + it); creating = false }
                    open in saved.indices -> Sheet(saved[open], sets, { open = -1 }) { val i = open; open = -1; store(saved.filterIndexed { n, _ -> n != i }) }
                    else -> {
                        Title("Your characters")
                        if (saved.isEmpty()) Text("No characters yet. Create one to get started.")
                        saved.forEachIndexed { i, ch -> OutlinedCard({ open = i }, Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(16.dp)) {
                                Text(ch.getString("name"), style = MaterialTheme.typography.titleMedium)
                                Text("${ch.getString("species")} ${ch.getString("class")}")
                            }
                        } }
                        Button({ creating = true }, Modifier.fillMaxWidth().height(48.dp)) { Text("Create character") }
                    }
                }
            }
        } } }
    }
}

@Composable fun Title(s: String) = Text(s, style = MaterialTheme.typography.titleLarge, color = heading())

@Composable fun Picker(label: String, value: String, options: List<String>, pick: (String) -> Unit) {
    var show by remember { mutableStateOf(false) }
    Box {
        OutlinedButton({ show = true }, Modifier.fillMaxWidth().height(48.dp)) { Text("$label: $value ▾") }
        DropdownMenu(show, { show = false }) { options.forEach { o -> DropdownMenuItem({ Text(o) }, { pick(o); show = false }) } }
    }
}

@Composable fun Create(sets: List<List<JSONObject>>, done: (JSONObject) -> Unit) {
    val names = sets.map { s -> s.map { it.getString("name") } }
    var name by rememberSaveable { mutableStateOf("") }
    var cls by rememberSaveable { mutableStateOf(names[0][0]) }
    var species by rememberSaveable { mutableStateOf(names[1][0]) }
    var bg by rememberSaveable { mutableStateOf(names[2][0]) }
    var scores by rememberSaveable { mutableStateOf(listOf(15, 14, 13, 12, 10, 8)) }
    Title("New character")
    OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true)
    Picker("Class", cls, names[0]) { cls = it }
    Picker("Species", species, names[1]) { species = it }
    Picker("Background", bg, names[2]) { bg = it }
    Title("Ability scores")
    Text("Standard array. Picking a score swaps it. Your background adds 1 to three abilities.")
    abilities.forEachIndexed { i, a -> Picker(a, "${scores[i]}", listOf("15", "14", "13", "12", "10", "8")) { v ->
        val l = scores.toMutableList(); val j = l.indexOf(v.toInt()); l[j] = l[i]; l[i] = v.toInt(); scores = ArrayList(l)
    } }
    Button({ done(JSONObject().put("name", name.trim()).put("class", cls).put("species", species).put("background", bg).put("scores", JSONArray(scores))) },
        Modifier.fillMaxWidth().height(48.dp), enabled = name.isNotBlank()) { Text("Save character") }
}

@Composable fun Sheet(ch: JSONObject, sets: List<List<JSONObject>>, back: () -> Unit, delete: () -> Unit) {
    fun find(i: Int, key: String) = sets[i].first { it.getString("name") == ch.getString(key) }
    val cls = find(0, "class"); val sp = find(1, "species"); val bg = find(2, "background")
    val boosted = bg.getJSONArray("ability_scores").strings()
    val total = abilities.mapIndexed { i, a -> ch.getJSONArray("scores").getInt(i) + if (a in boosted) 1 else 0 }
    val mods = total.map { Math.floorDiv(it - 10, 2) }
    var confirm by remember { mutableStateOf(false) }
    TextButton(back) { Text("Back") }
    Title(ch.getString("name"))
    Text("Level 1 ${ch.getString("species")} ${ch.getString("class")}, ${ch.getString("background")}")
    Text("Base hit points ${cls.getInt("hit_die") + mods[2]} · Speed ${sp.getInt("speed")} ft · Proficiency +2")
    val saves = cls.getJSONArray("saving_throws").strings()
    abilities.forEachIndexed { i, a ->
        Text("$a ${total[i]} (${signed(mods[i])}) · Save ${signed(mods[i] + if (a in saves) 2 else 0)}${if (a in saves) " proficient" else ""}")
        HorizontalDivider()
    }
    Title("Traits"); Text(sp.getJSONArray("traits").strings().joinToString("\n"))
    Title("Feat and skills"); Text("${bg.getString("feat")}\n${bg.getJSONArray("skill_proficiencies").strings().joinToString()}")
    OutlinedButton({ confirm = true }, Modifier.fillMaxWidth()) { Text("Delete character", color = MaterialTheme.colorScheme.error) }
    if (confirm) AlertDialog({ confirm = false },
        title = { Text("Delete ${ch.getString("name")}?") }, text = { Text("This can't be undone. The character is removed.") },
        confirmButton = { Button(delete, colors = ButtonDefaults.buttonColors(MaterialTheme.colorScheme.error, MaterialTheme.colorScheme.onError)) { Text("Delete") } },
        dismissButton = { OutlinedButton({ confirm = false }) { Text("Cancel") } },
        containerColor = MaterialTheme.colorScheme.surfaceContainerHigh)
}
