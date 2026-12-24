package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

private val conditionNames = listOf("Blinded", "Charmed", "Deafened", "Frightened", "Grappled", "Incapacitated", "Invisible",
    "Paralyzed", "Petrified", "Poisoned", "Prone", "Restrained", "Stunned", "Unconscious")

@Composable private fun Actions(vararg items: Pair<String, () -> Unit>) =
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        items.forEach { (label, run) -> FilledTonalButton(run, Modifier.weight(1f)) { Text(label) } }
    }

@Composable fun PlaySection(core: Core, id: String, version: Int, changed: () -> Unit) {
    val s = remember(id, version) { core.play(id) }
    fun act(a: String, v: String = "") { core.act(id, a, v); changed() }
    var amount by remember { mutableStateOf("") }
    var conditions by remember { mutableStateOf(false) }
    Title("Hit points ${s.hp} of ${s.max}" + if (s.temp > 0) " (+${s.temp} temporary)" else "")
    LinearProgressIndicator({ s.hp.toFloat() / s.max }, Modifier.fillMaxWidth(), trackColor = MaterialTheme.colorScheme.outline)
    NumberField("Amount or Hit Die roll", amount) { amount = it }
    Actions("Damage" to { act("damage", amount) }, "Heal" to { act("heal", amount) }, "Temp" to { act("temp", amount) })
    if (s.exhaustion >= 6) Text("Dead: Exhaustion level 6.", color = MaterialTheme.colorScheme.error)
    if (s.saveDc > 0) {
        val bonus = core.checks(id).first { it.name == "Concentration" }.bonus
        Text("Keep concentrating on ${s.focus}? Constitution save, DC ${s.saveDc}. ${rollText(bonus, 0)}.")
        Actions("Kept it" to { act("held") }, "Lost it" to { act("lost") })
    }
    if (s.hp == 0) {
        Text(if (s.fails >= 3) "Dead" else if (s.stable) "Stable" else "Dying: ${s.wins} successes, ${s.fails} failures")
        Actions("Success" to { act("success") }, "Failure" to { act("failure") })
        Actions("Natural 20" to { act("nat20") }, "Natural 1" to { act("nat1") }, "Critical" to { act("critical", amount) })
    }
    Text("Hit Dice: ${s.dice} d${s.die} left")
    Actions("Spend Hit Die" to { act("hitdie", amount); amount = "" })
    if (s.hp > 0) Actions("Short rest" to { act("short") }, "Long rest" to { act("long") })
    else Text("You need at least 1 Hit Point to rest.")
    Actions((if (s.inspired) "Inspired ✓" else "Inspiration") to { act("inspiration") })
    Text("Exhaustion ${s.exhaustion}")
    Actions("Less" to { act("exhaustion", "-1") }, "More" to { act("exhaustion", "1") })
    s.uses.forEach { u ->
        Text("${u.name}: ${u.max - u.used} of ${u.max}")
        Actions("Use" to { act("use", u.id) }, "Restore" to { act("restore", u.id) })
    }
    OutlinedTextField(s.focus, { act("concentrate", it) }, Modifier.fillMaxWidth(), label = { Text("Concentrating on") }, singleLine = true)
    s.conditions.forEach { Text("$it: ${conditionText(it)}") }
    TextButton({ conditions = !conditions }) { Text("Conditions: " + s.conditions.joinToString().ifEmpty { "none" }) }
    if (conditions) conditionNames.forEach { n ->
        Row(Modifier.fillMaxWidth().heightIn(min = 48.dp).toggleable(n in s.conditions) { act("condition", n) }, verticalAlignment = Alignment.CenterVertically) {
            Checkbox(n in s.conditions, null); Text(n, Modifier.padding(start = 8.dp))
        }
    }
}
