package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

/** Species traits and skill choices, shown in the creation form. */
@Composable fun CreateChoices(preview: Preview, picks: Map<String, List<String>>, change: (Map<String, List<String>>) -> Unit) {
    Title("Species traits")
    preview.traits.forEach { Text(it) }
    preview.asks.forEach { ask ->
        val chosen = picks[ask.key] ?: emptyList()
        Title(ask.label)
        Text("Choose ${ask.count}. ${chosen.size} chosen.")
        ask.options.chunked(2).forEach { pair ->
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                pair.forEach { option ->
                    val on = option in chosen
                    FilterChip(on, {
                        change(picks + (ask.key to when {
                            on -> chosen - option
                            ask.count == 1 -> listOf(option)
                            chosen.size < ask.count -> chosen + option
                            else -> chosen
                        }))
                    }, { Text(option) }, Modifier.weight(1f))
                }
                if (pair.size == 1) Spacer(Modifier.weight(1f))
            }
        }
    }
    if (preview.fixedSkills.isNotEmpty()) Text("Your background already gives: ${preview.fixedSkills.joinToString()}.")
}
