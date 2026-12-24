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
import androidx.compose.ui.res.painterResource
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
            var setup by rememberSaveable { mutableStateOf(false) }
            LaunchedEffect(open) { list = core.call("list").getJSONArray("list").objects() }
            BackHandler(creating || open != "") { creating = false; open = ""; setup = false }
            Column(Modifier.safeDrawingPadding().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                when {
                    creating -> Create(core) { list = core.call("create", it).getJSONArray("list").objects(); creating = false; open = list[0].getString("id")
                        @Suppress("UNCHECKED_CAST") core.savePicks(open, it["picks"] as Map<String, List<String>>); setup = true }
                    open != "" && setup -> SetupScreen(core, open) { setup = false }
                    open != "" -> Sheet(core, open, { open = "" }) { val id = open; open = ""; list = core.call("delete", mapOf("id" to id)).getJSONArray("list").objects() }
                    else -> {
                        Title("Your characters")
                        Text("Version 0.3.0")
                        if (list.isEmpty()) {
                            Icon(painterResource(R.drawable.cothik_ic_dice), null, Modifier.size(48.dp), tint = MaterialTheme.colorScheme.onSurfaceVariant)
                            Text("No characters yet. Create one to get started.")
                        }
                        list.forEach { ch -> OutlinedCard({ open = ch.getString("id") }, Modifier.fillMaxWidth()) {
                            Column(Modifier.padding(16.dp)) {
                                Text(ch.getString("name"), style = MaterialTheme.typography.titleMedium)
                                Text(ch.getString("about"))
                            }
                        } }
                        Button({ creating = true }, Modifier.fillMaxWidth().height(48.dp)) { Icon(painterResource(R.drawable.ic_plus), null, Modifier.padding(end = 8.dp)); Text("Create character") }
                        RestoreButton(core) { list = core.call("list").getJSONArray("list").objects() }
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
    val info = remember(sp) { core.call("species_info", mapOf("species" to sp)) }
    val options = info.getJSONArray("options").strings()
    val sizes = info.getJSONArray("sizes").strings()
    var choice by remember(sp) { mutableStateOf(options.firstOrNull() ?: "") }
    var size by remember(sp) { mutableStateOf(sizes[0]) }
    if (options.isNotEmpty()) Picker(info.getString("label"), choice, options) { choice = it }
    if (sizes.size > 1) Picker("Size", size, sizes) { size = it }
    info.optJSONObject("gives")?.optString(choice)?.takeIf { it.isNotEmpty() }?.let { Text(it) }
    info.getJSONArray("traits").strings().forEach { Text(it) }
    Picker("Background", bg, backgrounds) { bg = it }
    val kits = remember(cls) { core.kits(cls) }
    var kit by remember(cls) { mutableStateOf("A") }
    Picker("Starting gear", kit, kits.map { it.substringBefore(':') }) { kit = it }
    Text(kits.firstOrNull { it.startsWith("$kit:") }?.substringAfter(": ") ?: "")
    var picks by remember(cls, sp, bg) { mutableStateOf(mapOf<String, List<String>>()) }
    val preview = core.preview(cls, sp, bg, picks)
    CreateChoices(preview, picks) { picks = it }
    val missing = preview.asks.filter { (picks[it.key]?.size ?: 0) < it.count }
    Title("Ability scores")
    Picker("Bonus", bonus, bonuses) { bonus = it }
    var method by rememberSaveable { mutableStateOf("Standard set") }
    val cost = mapOf("8" to 0, "9" to 1, "10" to 2, "11" to 3, "12" to 4, "13" to 5, "14" to 7, "15" to 9)
    Picker("Method", method, listOf("Standard set", "Point buy", "My own numbers")) {
        method = it
        scores = if (it == "Point buy") List(6) { "8" } else hint.getJSONArray("scores").strings()
    }
    val spent = if (method == "Point buy") scores.sumOf { cost[it] ?: 0 } else 0
    if (method == "Point buy") Text("${27 - spent} of 27 points left")
    val choices = when (method) {
        "Point buy" -> cost.keys.toList()
        "My own numbers" -> (18 downTo 3).map { it.toString() }
        else -> listOf("15", "14", "13", "12", "10", "8")
    }
    abilities.forEachIndexed { i, a -> Picker(a, scores[i], choices) { v ->
        val l = scores.toMutableList()
        if (method == "Standard set") l[l.indexOf(v)] = l[i]
        l[i] = v; scores = l
    } }
    if (missing.isNotEmpty()) Text("Still to choose: " + missing.joinToString { it.label })
    Button({ done(mapOf("name" to name.trim(), "class" to cls, "species" to sp, "choice" to choice, "size" to size, "background" to bg, "bonus" to bonus, "kit" to kit, "scores" to scores, "picks" to picks)) },
        Modifier.fillMaxWidth().height(48.dp), enabled = name.isNotBlank() && spent <= 27 && missing.isEmpty()) { Text("Save character") }
}

@Composable fun Sheet(core: Core, id: String, back: () -> Unit, delete: () -> Unit) {
    var version by remember { mutableStateOf(0) }
    val sheet = remember(id, version) { core.call("sheet", mapOf("id" to id)) }
    var confirm by remember { mutableStateOf(false) }
    IconButton(back) { Icon(painterResource(R.drawable.ic_back), "Back to your characters") }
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
    if (confirm) ConfirmDelete(sheet.getString("name"), delete) { confirm = false }
}
