package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

/** The choices that follow the basics. Anything skipped stays on the Sheet and Spells tabs. */
@Composable fun SetupScreen(core: Core, id: String, done: () -> Unit) {
    var version by remember { mutableStateOf(0) }
    var details by remember { mutableStateOf(false) }
    val left = remember(id, version) { core.unfinished(id) }
    Title("Finish your character")
    Text(if (left.isEmpty()) "All choices made." else "Still to choose: " + left.joinToString())
    PickSection(core, id, version) { version++ }
    SpellSection(core, id, version) { version++ }
    OutlinedButton({ details = !details }, Modifier.fillMaxWidth()) { Text(if (details) "Hide details" else "Alignment, looks and backstory") }
    if (details) AboutSection(core, id) { version++ }
    Button(done, Modifier.fillMaxWidth().height(48.dp)) { Text(if (left.isEmpty()) "Finish" else "Finish later") }
}
