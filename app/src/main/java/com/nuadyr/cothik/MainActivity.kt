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


class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val core = Core(filesDir.resolve("characters")) { name -> assets.open(name).bufferedReader().use { it.readText() } }
        // Show a startup failure on screen rather than closing.
        val failure = runCatching { core.call("list") }.exceptionOrNull()
        if (failure != null) {
            val message = android.widget.TextView(this).apply {
                text = failure.stackTraceToString(); setTextIsSelectable(true); setPadding(32, 120, 32, 120)
            }
            setContentView(android.widget.ScrollView(this).apply { addView(message) })
            return
        }
        setContent { CothikTheme { Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
            var list by remember { mutableStateOf(core.call("list").getJSONArray("list").objects()) }
            var creating by rememberSaveable { mutableStateOf(false) }
            var open by rememberSaveable { mutableStateOf("") }
            LaunchedEffect(open) { list = core.call("list").getJSONArray("list").objects() }
            BackHandler(creating || open != "") { creating = false; open = "" }
            Column(Modifier.safeDrawingPadding().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                when {
                    creating -> Create(core) { list = core.call("create", it).getJSONArray("list").objects(); creating = false }
                    open != "" -> Sheet(core, open, { open = "" }) { val id = open; open = ""; list = core.call("delete", mapOf("id" to id)).getJSONArray("list").objects() }
                    else -> {
                        Title("Your characters")
                        if (list.isEmpty()) Text("No characters yet. Create one to get started.")
                        list.forEach { ch -> OutlinedCard({ open = ch.getString("id") }, Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(16.dp)) {
                                Text(ch.getString("name"), style = MaterialTheme.typography.titleMedium)
                                Text(ch.getString("about"))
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

@Composable fun Create(core: Core, done: (Map<String, Any>) -> Unit) {
    val all = remember { core.call("options") }
    val classes = all.getJSONArray("classes").strings()
    val species = all.getJSONArray("species").strings()
    val backgrounds = all.getJSONArray("backgrounds").strings()
    var name by rememberSaveable { mutableStateOf("") }
    var cls by rememberSaveable { mutableStateOf(classes[0]) }
    var sp by rememberSaveable { mutableStateOf(species[0]) }
    var bg by rememberSaveable { mutableStateOf(backgrounds[0]) }
    val hint = remember(cls, bg) { core.call("suggest", mapOf("class" to cls, "background" to bg)) }
    var scores by remember(cls) { mutableStateOf(hint.getJSONArray("scores").strings()) }
    val bonuses = hint.getJSONArray("bonuses").strings()
    var bonus by remember(cls, bg) { mutableStateOf(bonuses.firstOrNull() ?: "") }
    Title("New character")
    OutlinedTextField(name, { name = it }, Modifier.fillMaxWidth(), label = { Text("Name") }, singleLine = true)
    Picker("Class", cls, classes) { cls = it }
    Picker("Species", sp, species) { sp = it }
    Picker("Background", bg, backgrounds) { bg = it }
    Title("Ability scores")
    Picker("Bonus", bonus, bonuses) { bonus = it }
    abilities.forEachIndexed { i, a -> Picker(a, scores[i], listOf("15", "14", "13", "12", "10", "8")) { v ->
        val l = scores.toMutableList(); val j = l.indexOf(v); l[j] = l[i]; l[i] = v; scores = l
    } }
    Button({ done(mapOf("name" to name.trim(), "class" to cls, "species" to sp, "background" to bg, "bonus" to bonus, "scores" to scores)) },
        Modifier.fillMaxWidth().height(48.dp), enabled = name.isNotBlank()) { Text("Save character") }
}

@Composable fun Sheet(core: Core, id: String, back: () -> Unit, delete: () -> Unit) {
    var version by remember { mutableStateOf(0) }
    val sheet = remember(id, version) { core.call("sheet", mapOf("id" to id)) }
    var confirm by remember { mutableStateOf(false) }
    TextButton(back) { Text("Back") }
    Title(sheet.getString("name"))
    var tab by rememberSaveable { mutableStateOf(0) }
    ScrollableTabRow(tab, edgePadding = 0.dp) {
        listOf("Sheet", "Play", "Battle", "Spells", "Gear", "Roll", "About").forEachIndexed { i, n -> Tab(tab == i, { tab = i }, text = { Text(n) }) }
    }
    when (tab) {
        1 -> PlaySection(core, id, version) { version++ }
        2 -> BattleSection(core, id, version) { version++ }
        3 -> { if (core.magic(id) == null) Text("This character has no spells."); SpellSection(core, id, version) { version++ } }
        4 -> GearSection(core, id, version) { version++ }
        5 -> RollSection(core, id, version)
        6 -> AboutSection(core, id) { version++ }
        else -> {
            sheet.getJSONArray("lines").strings().forEach { Text(it); HorizontalDivider() }
            PickSection(core, id, version) { version++ }
            LevelSection(core, id, version) { version++ }
            OutlinedButton({ confirm = true }, Modifier.fillMaxWidth()) { Text("Delete character", color = MaterialTheme.colorScheme.error) }
        }
    }
    if (confirm) AlertDialog({ confirm = false },
        title = { Text("Delete ${sheet.getString("name")}?") }, text = { Text("This can't be undone. The character is removed.") },
        confirmButton = { Button(delete, colors = ButtonDefaults.buttonColors(MaterialTheme.colorScheme.error, MaterialTheme.colorScheme.onError)) { Text("Delete") } },
        dismissButton = { OutlinedButton({ confirm = false }) { Text("Cancel") } },
        containerColor = MaterialTheme.colorScheme.surfaceContainerHigh)
}
