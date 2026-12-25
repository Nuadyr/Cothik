package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

private val effectNames = listOf("Bless", "Bane", "Haste", "Slow", "Shield of Faith", "Mage Armor", "Longstrider", "Large Form",
    "Faerie Fire", "Hex or Hunter's Mark", "Dodging", "Disengaged")

@Composable fun BattleSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    val f = remember(id, version) { core.fight(id) }
    fun go(a: String, v: String = "") { core.turn(id, a, v); changed() }
    @Composable fun Wide(label: String, enabled: Boolean = true, run: () -> Unit) =
        FilledTonalButton(run, Modifier.fillMaxWidth(), enabled = enabled) { Text(label) }
    if (!f.active) Button({ go("start") }, Modifier.fillMaxWidth()) { Text("Start a battle") }
    else {
        Title("Round ${f.round}")
        if (!f.canAct) Text("Your condition stops you taking actions.", color = MaterialTheme.colorScheme.error)
        Text("Movement ${f.movement} ft · Actions ${f.actions}" + if (f.strikes > 0) " · Attacks left ${f.perAction - f.strikes}" else "")
        Text("Armor Class ${f.ac}")
        if (f.canStand) Wide("Stand up") { go("stand") }
        Wide("Move 5 ft", f.movement >= 5) { go("move") }
        Wide("Dash", f.canAct && f.actions > 0) { go("dash") }
        Wide("Attack", f.canAct && (f.actions > 0 || f.strikes > 0)) { go("attack") }
        Wide("Use another action", f.canAct && f.actions > 0) { go("action") }
        Wide("Extra action (Action Surge)") { go("surge") }
        Wide(if (f.bonus) "Bonus action used" else "Bonus action ready", f.canAct) { go("bonus") }
        Wide(if (f.reaction) "Reaction used" else "Reaction ready", f.canAct) { go("reaction") }
        Button({ go("next") }, Modifier.fillMaxWidth()) { Text("Start my next turn") }
        TextButton({ go("end") }) { Text("End battle") }
    }
    Title("Attacks")
    Text(f.rollNote)
    f.saveNotes.forEach { (ability, note) -> Text("$ability save: $note") }
    f.attacks.forEach { a ->
        OutlinedCard(Modifier.fillMaxWidth()) {
            Column(Modifier.padding(12.dp)) {
                Text(a.name, style = MaterialTheme.typography.titleMedium)
                Text("${if (a.hit >= 0) "+" else ""}${a.hit} to hit · ${a.damage}")
                if (a.note.isNotEmpty()) Text(a.note)
            }
        }
    }
    Title("Effects on you")
    effectNames.chunked(2).forEach { pair ->
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            pair.forEach { n -> FilterChip(n in f.effects, { go("effect", n) }, { Text(n) }, Modifier.weight(1f)) }
        }
    }
    f.effects.forEach { Text("$it: ${effectText[it].orEmpty()}") }
}
