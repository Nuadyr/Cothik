package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

@Composable fun RollSection(core: Core, id: String, version: Int) {
    val checks = remember(id, version) { core.checks(id) }
    var chosen by remember { mutableStateOf("Initiative") }
    var mode by remember { mutableStateOf(0) }
    var result by remember { mutableStateOf("") }
    val check = checks.first { it.name == chosen }
    Picker("Roll", chosen, checks.map { it.name }) { chosen = it; result = "" }
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        listOf("Normal", "Advantage", "Disadvantage").forEachIndexed { i, n -> FilterChip(mode == i, { mode = i }, { Text(n) }) }
    }
    Title("d20 ${if (check.bonus >= 0) "+" else ""}${check.bonus}")
    check.notes.forEach { Text(it) }
    Button({
        val a = (1..20).random(); val b = (1..20).random()
        val die = when (mode) { 1 -> maxOf(a, b); 2 -> minOf(a, b); else -> a }
        result = "${die + check.bonus}  (rolled $die" + (if (mode != 0) " from $a and $b" else "") + ")"
    }, Modifier.fillMaxWidth()) { Text("Roll") }
    if (result.isNotEmpty()) Title(result)
}

@Composable fun AboutSection(core: Core, id: String, changed: () -> Unit) {
    @Composable fun Detail(key: String, label: String, lines: Int = 1) {
        var text by remember(id) { mutableStateOf(core.detail(id, key)) }
        OutlinedTextField(text, { text = it; core.setDetail(id, key, it); if (key == "Name") changed() },
            Modifier.fillMaxWidth(), label = { Text(label) }, minLines = lines)
    }
    var alignment by remember(id) { mutableStateOf(core.detail(id, "Alignment")) }
    Detail("Name", "Name")
    Picker("Alignment", alignment.ifEmpty { "choose" }, listOf("Lawful Good", "Neutral Good", "Chaotic Good", "Lawful Neutral",
        "Neutral", "Chaotic Neutral", "Lawful Evil", "Neutral Evil", "Chaotic Evil", "Unaligned")) { alignment = it; core.setDetail(id, "Alignment", it) }
    Detail("Size", "Size")
    Detail("Faith", "Religion or deity (optional)")
    Detail("Appearance", "Appearance: what people see", 3)
    Detail("Personality", "Personality: how you behave", 3)
    Detail("Languages", "Languages")
    Detail("Tools", "Tool proficiencies")
    Detail("Notes", "Backstory and notes", 6)
    BackupButton(core, id)
}
