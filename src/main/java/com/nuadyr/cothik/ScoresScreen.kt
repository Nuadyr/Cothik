package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

private val modeNames = listOf("array" to "Standard set", "pointbuy" to "Point buy", "manual" to "My own numbers")

@Composable private fun Step(label: String, value: Int, set: (Int) -> Unit) =
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        Text("$label: $value", Modifier.weight(1f))
        OutlinedButton({ set(value - 1) }) { Text("Lower") }
        OutlinedButton({ set(value + 1) }) { Text("Raise") }
    }

@Composable fun ScoresSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    var open by remember { mutableStateOf(false) }
    TextButton({ open = !open }) { Text(if (open) "Hide ability scores" else "Change ability scores") }
    if (!open) return
    val c = remember(id, version) { core.load(id) }
    val mode = scoreMode(c)
    fun done() = changed()
    Text("Switching to Standard set or Point buy resets level-up increases.")
    Picker("Method", modeNames.first { it.first == mode }.second, modeNames.map { it.second }) { name ->
        core.useScoreMode(id, modeNames.first { it.second == name }.first); done()
    }
    if (mode == "pointbuy") Text("${pointsLeft(c)} of $POINT_BUDGET points left")
    if (mode != "manual") {
        val options = core.bonusOptions(c)
        val current = options.firstOrNull { it.second == bonusScores(c) }?.first ?: "choose"
        Picker("Bonus", current, options.map { it.first }) { core.setBonus(id, it); done() }
    }
    val base = baseScores(c)
    abilities.forEachIndexed { i, ability ->
        when {
            mode == "array" && base != null ->
                Picker("$ability (${core.score(c, i)})", base[i].toString(), standardArray.map { it.toString() }) {
                    core.setScore(id, i, it.toInt()); done()
                }
            mode == "pointbuy" && base != null -> Step("$ability (${core.score(c, i)})", base[i]) { core.setScore(id, i, it); done() }
            else -> Step(ability, rawScore(c, i)) { core.setScore(id, i, it); done() }
        }
    }
    Text("Scores set by an item (0 means none)")
    abilities.forEachIndexed { i, ability ->
        Step(ability, itemScore(c, i)) { core.setItemScore(id, i, it); done() }
    }
}
