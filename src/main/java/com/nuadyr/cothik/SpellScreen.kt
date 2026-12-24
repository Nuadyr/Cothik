package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

@Composable fun SpellSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    val m = remember(id, version) { core.magic(id) } ?: return
    var expanded by remember { mutableStateOf("") }
    var adding by remember { mutableStateOf(false) }
    var search by remember { mutableStateOf("") }
    val cantrips = m.mine.count { it.level == 0 }
    val leveled = m.mine.size - cantrips
    Title("Spells")
    Text("Save DC ${m.dc} · Spell attack +${m.attack}".replace("+-", "-"))
    m.total.forEachIndexed { i, total ->
        if (total > 0) Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Level ${i + 1}: ${total - m.used[i]} of $total", Modifier.weight(1f))
            OutlinedButton({ core.slot(id, i + 1, 1); changed() }, enabled = m.used[i] < total) { Text("Use") }
            OutlinedButton({ core.slot(id, i + 1, -1); changed() }, enabled = m.used[i] > 0) { Text("Restore") }
        }
    }
    Text("Cantrips $cantrips of ${m.cantrips} · Prepared $leveled of ${m.prepared}")
    m.mine.forEach { s ->
        OutlinedCard({ expanded = if (expanded == s.name) "" else s.name }, Modifier.fillMaxWidth()) {
            Column(Modifier.padding(12.dp)) {
                Text(s.name, style = MaterialTheme.typography.titleMedium)
                Text((if (s.level == 0) "Cantrip" else "Level ${s.level}") + if (s.ritual) " · Ritual" else "")
                if (expanded == s.name) {
                    Text(s.info + if (s.concentration) " · Concentration" else "")
                    val slots = (s.level..9).filter { it > 0 && m.total[it - 1] > m.used[it - 1] }
                    if (s.level == 0) {
                        if (s.damage.isNotEmpty()) Text("Damage ${s.damageAt(m.level, 0)}")
                        Button({ core.cast(id, s, 0); changed() }) { Text("Cast") }
                    } else if (slots.isEmpty()) Text("No slots left for this spell.")
                    else slots.forEach { l ->
                        Button({ core.cast(id, s, l); changed() }, Modifier.fillMaxWidth()) {
                            Text("Cast at level $l" + if (s.damage.isEmpty()) "" else " · ${s.damageAt(m.level, l)}")
                        }
                    }
                    if (s.ritual && s.level > 0) {
                        Text("As a ritual it uses no slot, but takes 10 minutes longer.")
                        OutlinedButton({ core.cast(id, s, 0); changed() }, Modifier.fillMaxWidth()) { Text("Cast as a ritual") }
                    }
                    TextButton({ core.toggleSpell(id, s.name); changed() }) { Text("Remove", color = MaterialTheme.colorScheme.error) }
                }
            }
        }
    }
    OutlinedButton({ adding = !adding }, Modifier.fillMaxWidth()) { Text(if (adding) "Done adding" else "Add spells") }
    if (!adding) return
    OutlinedTextField(search, { search = it }, Modifier.fillMaxWidth(), label = { Text("Search spells") }, singleLine = true)
    m.available.filter { it !in m.mine && it.name.contains(search, ignoreCase = true) }.forEach { s ->
        val room = if (s.level == 0) cantrips < m.cantrips else leveled < m.prepared
        TextButton({ core.toggleSpell(id, s.name); changed() }, Modifier.fillMaxWidth(), enabled = room) {
            Text("${s.name} · " + if (s.level == 0) "cantrip" else "level ${s.level}")
        }
    }
}
