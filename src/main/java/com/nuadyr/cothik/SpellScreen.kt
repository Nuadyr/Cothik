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
    var notice by remember { mutableStateOf("") }
    val own = m.mine.filter { it.name !in m.granted }
    val cantrips = own.count { it.level == 0 }
    val leveled = own.size - cantrips
    val free = core.play(id).uses.filter { it.used < it.max }.map { it.id }
    fun cast(s: Spell, level: Int) {
        val ended = core.cast(id, s, level)
        notice = if (ended.isEmpty()) "" else "You stopped concentrating on $ended."
        changed()
    }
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
                Text(if (s.level == 0) "Cantrip" else "Level ${s.level}")
                if (expanded == s.name) {
                    Text(s.info + if (s.concentration) " · Concentration" else "")
                    val slots = (s.level..9).filter { it > 0 && m.total[it - 1] > m.used[it - 1] }
                    if (s.level == 0) {
                        if (s.damage.isNotEmpty()) Text("Damage ${s.damageAt(m.level, 0)}")
                        Button({ cast(s, 0) }) { Text("Cast") }
                    } else if (slots.isEmpty()) Text("No slots left for this spell.")
                    else slots.forEach { l ->
                        Button({ cast(s, l) }, Modifier.fillMaxWidth()) {
                            Text("Cast at level $l" + (if (s.damage.isEmpty()) "" else " · ${s.damageAt(m.level, l)}") +
                                (if (s.healing.isEmpty()) "" else " · heals ${s.healingAt(l, m.modifier)}"))
                        }
                    }
                    val freeId = listOf("Free ${s.name}", s.name).firstOrNull { it in free }
                    if (freeId != null) OutlinedButton({ cast(s, 0); core.act(id, "use", freeId); changed() }) { Text("Cast free") }
                    if (s.name !in m.granted) TextButton({ core.toggleSpell(id, s.name); changed() }) { Text("Remove", color = MaterialTheme.colorScheme.error) }
                }
            }
        }
    }
    if (notice.isNotEmpty()) Text(notice)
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
