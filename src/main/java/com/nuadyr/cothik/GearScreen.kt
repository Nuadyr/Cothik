package com.nuadyr.cothik
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp

@Composable private fun Removable(name: String, remove: () -> Unit) =
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(name, Modifier.weight(1f))
        TextButton(remove) { Text("Remove", color = MaterialTheme.colorScheme.error) }
    }

@Composable fun GearSection(core: Core, id: String, version: Int, changed: () -> Unit) {
    val k = remember(id, version) { core.kit(id) }
    fun set(key: String, value: Any) { core.setGear(id, key, value); changed() }
    var item by remember { mutableStateOf("") }
    Title("Gear")
    Text("Armor Class ${k.ac} · Speed ${k.speed} ft")
    k.warnings.forEach { Text(it, color = MaterialTheme.colorScheme.error) }
    Picker("Armour", k.armor, listOf("None") + k.armors) { set("Armor", it) }
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Switch(k.shield, { set("Shield", it) }); Text("Shield")
    }
    k.weapons.forEachIndexed { i, w ->
        Removable(w) { set("Weapons", k.weapons.filterIndexed { n, _ -> n != i }) }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton({ core.cycleMagic(id, w); changed() }) { Text("Magic +${magicBonus(core.load(id), w)}") }
            FilterChip(twoHanded(core.load(id), w), { core.toggleTwoHanded(id, w); changed() }, { Text("Two hands") })
        }
    }
    OutlinedButton({ core.applyStartingGear(id); changed() }, enabled = !core.load(id).optBoolean("StartingGearAdded")) {
        Text("Add starting equipment")
    }
    Picker("Add weapon", "choose", k.allWeapons) { set("Weapons", k.weapons + it) }
    k.items.forEachIndexed { i, it -> Removable(it) { set("Items", k.items.filterIndexed { n, _ -> n != i }) } }
    OutlinedTextField(item, { item = it }, Modifier.fillMaxWidth(), label = { Text("Other item") }, singleLine = true)
    OutlinedButton({ set("Items", k.items + item.trim()); item = "" }, enabled = item.isNotBlank()) { Text("Add item") }
    k.coins.forEach { (coin, held) ->
        var text by remember(held) { mutableStateOf(held.toString()) }
        NumberField(coin, text) { text = it; set(coin, it.toIntOrNull() ?: 0) }
    }
}
