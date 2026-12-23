package com.nuadyr.cothik
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext

@Composable fun BackupButton(core: Core, id: String) {
    val resolver = LocalContext.current.contentResolver
    var message by remember { mutableStateOf("") }
    val create = rememberLauncherForActivityResult(ActivityResultContracts.CreateDocument("application/json")) { uri ->
        if (uri != null) message = runCatching { resolver.openOutputStream(uri, "wt")!!.use { it.write(core.backup(id).toByteArray()) } }
            .fold({ "Backup saved." }, { "Couldn't write that file. Try another place." })
    }
    OutlinedButton({ create.launch(core.detail(id, "Name") + ".json") }, Modifier.fillMaxWidth()) { Text("Back up this character") }
    if (message.isNotEmpty()) Text(message)
}

@Composable fun RestoreButton(core: Core, restored: () -> Unit) {
    val resolver = LocalContext.current.contentResolver
    var message by remember { mutableStateOf("") }
    val open = rememberLauncherForActivityResult(ActivityResultContracts.OpenDocument()) { uri ->
        if (uri != null) message = runCatching { core.restore(resolver.openInputStream(uri)!!.use { it.reader().readText() }) }
            .fold({ restored(); "Restored $it." }, { "That file isn't a Cothik character." })
    }
    OutlinedButton({ open.launch(arrayOf("*/*")) }, Modifier.fillMaxWidth()) { Text("Restore a character from a file") }
    if (message.isNotEmpty()) Text(message)
}
