package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier

@Composable fun PickSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    val picks = remember(id, version) { core.picks(id) }
    var open by remember { mutableStateOf("") }
    Title("Choices")
    picks.forEach { p ->
        OutlinedButton({ open = if (open == p.key) "" else p.key }, Modifier.fillMaxWidth()) {
            Text("${p.label} (${p.chosen.size} of ${p.count}): " + p.chosen.joinToString().ifEmpty { "choose" })
        }
        if (open == p.key) p.options.forEach { (name, summary) ->
            FilterChip(name in p.chosen, { core.togglePick(id, p, name); changed() }, { Text(name) })
            if (summary.isNotEmpty()) Text(summary, style = MaterialTheme.typography.bodySmall)
        }
    }
}
