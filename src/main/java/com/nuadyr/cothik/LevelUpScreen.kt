package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.input.KeyboardType

private const val SCORES = "Raise ability scores"

@Composable fun NumberField(label: String, value: String, change: (String) -> Unit) =
    OutlinedTextField(value, { v -> change(v.filter(Char::isDigit).take(6)) }, Modifier.fillMaxWidth(),
        label = { Text(label) }, singleLine = true, keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number))

@Composable fun LevelSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    var open by rememberSaveable { mutableStateOf(false) }
    var subclass by rememberSaveable { mutableStateOf("") }
    val info = remember(id, version, subclass) { core.call("level", mapOf("id" to id, "subclass" to subclass)) }
    fun list(k: String) = info.getJSONArray(k).strings()
    val level = info.getInt("level")
    var xp by remember(version) { mutableStateOf(info.getInt("xp").toString()) }
    Title("Experience")
    if (level < 20) Text("${info.getInt("xp")} XP. Level ${level + 1} needs ${info.getInt("next")}.")
    NumberField("Total XP", xp) { xp = it }
    OutlinedButton({ core.call("set_xp", mapOf("id" to id, "xp" to xp)); changed() }, enabled = xp.isNotEmpty()) { Text("Save XP") }
    if (info.getBoolean("undo")) TextButton({ core.call("level_undo", mapOf("id" to id)); changed() }) { Text("Undo last level up") }
    if (level >= 20) return
    if (!open) { Button({ open = true }, Modifier.fillMaxWidth()) { Text("Level up to ${level + 1}") }; return }

    var hp by rememberSaveable { mutableStateOf("") }
    Title("Hit points")
    NumberField("Your d${info.getInt("die")} roll, or blank for ${info.getInt("fixed")}", hp) { hp = it }
    if (list("features").isNotEmpty()) { Title("New features"); list("features").forEach { Text(it) } }

    var choice by rememberSaveable(level) { mutableStateOf(if (info.getBoolean("epic")) "" else SCORES) }
    var a1 by rememberSaveable(level) { mutableStateOf(list("picks").getOrElse(0) { "" }) }
    var a2 by rememberSaveable(level) { mutableStateOf(list("picks").getOrElse(1) { "" }) }
    var save by rememberSaveable { mutableStateOf("") }
    val asi = info.getBoolean("asi")
    if (asi) {
        Title("Scores or feat")
        Picker("Choice", choice, listOf(SCORES) + list("feats")) { choice = it; if (it != SCORES) a1 = "" }
        info.getJSONObject("needs").optString(choice).takeIf { it.isNotEmpty() }?.let { Text("Requires: $it. Check you meet this.") }
        if (choice == SCORES) {
            Text(info.getString("reason"))
            Picker("First +1", a1, abilities) { a1 = it }
            Picker("Second +1", a2, abilities) { a2 = it }
        }
        if (choice == "Resilient") Picker("Saving throw and +1", save, abilities - list("saves").toSet()) { save = it; a1 = it }
        else if (choice in list("raises")) Picker("Feat +1", a1, info.getJSONObject("allowed").optJSONArray(choice)?.strings() ?: abilities) { a1 = it }
    }
    val needs = info.getBoolean("subclass")
    if (needs) {
        Title("Subclass")
        if (list("subclasses").isEmpty()) OutlinedTextField(subclass, { subclass = it }, Modifier.fillMaxWidth(), label = { Text("Subclass name") })
        else Picker("Subclass", subclass, list("subclasses")) { subclass = it }
    }
    if (list("spells").isNotEmpty()) { Title("Spells"); list("spells").forEach { Text(it) } }
    val ready = !asi || (choice.isNotEmpty() && (choice != SCORES || (a1.isNotEmpty() && a2.isNotEmpty())) && (choice != "Resilient" || save.isNotEmpty()) && (choice !in list("raises") || a1.isNotEmpty()))
    Button({
        core.call("level_up", mapOf("id" to id, "hp" to hp, "a1" to a1, "a2" to a2, "save" to save,
            "feat" to if (asi && choice != SCORES) choice else "", "subclass" to if (needs) subclass else ""))
        open = false; hp = ""; subclass = ""; changed()
    }, Modifier.fillMaxWidth(), enabled = ready) { Text("Finish level up") }
    TextButton({ open = false }) { Text("Cancel") }
}
