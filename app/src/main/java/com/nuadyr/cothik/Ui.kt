package com.nuadyr.cothik
import androidx.compose.animation.core.Animatable
import androidx.compose.animation.core.tween
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.rotate
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import kotlin.math.cos
import kotlin.math.sin

/** The style guide's badge: a thin ring around a rounded hexagon. */
@Composable fun IrisBadge(icon: Int, turn: Float) {
    val colors = MaterialTheme.colorScheme
    Box(Modifier.size(64.dp), contentAlignment = Alignment.Center) {
        Canvas(Modifier.fillMaxSize()) {
            drawCircle(colors.outlineVariant, size.minDimension / 2 - 1.dp.toPx(), style = Stroke(1.5.dp.toPx()))
            val hex = Path()
            for (i in 0..5) {
                val a = Math.toRadians(60.0 * i - 90)
                val x = center.x + size.minDimension * 0.36f * cos(a).toFloat()
                val y = center.y + size.minDimension * 0.36f * sin(a).toFloat()
                if (i == 0) hex.moveTo(x, y) else hex.lineTo(x, y)
            }
            hex.close()
            rotate(turn) {
                drawPath(hex, colors.errorContainer)
                drawPath(hex, colors.errorContainer, style = Stroke(5.dp.toPx(), join = StrokeJoin.Round))
            }
        }
        Icon(painterResource(icon), null, Modifier.size(24.dp), tint = colors.onErrorContainer)
    }
}

@Composable fun ConfirmDelete(name: String, delete: () -> Unit, dismiss: () -> Unit) {
    val colors = MaterialTheme.colorScheme
    val open = remember { Animatable(0f) }
    LaunchedEffect(Unit) { open.animateTo(1f, tween(220)) }
    Dialog(dismiss) {
        Surface(Modifier.graphicsLayer { alpha = open.value; scaleX = 0.9f + 0.1f * open.value; scaleY = scaleX },
            shape = RoundedCornerShape(20.dp), color = colors.surfaceContainerHigh,
            border = BorderStroke(1.dp, colors.outlineVariant), shadowElevation = 6.dp) {
            Column(Modifier.padding(24.dp), verticalArrangement = Arrangement.spacedBy(12.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                IrisBadge(R.drawable.ic_trash, 30f * (1 - open.value))
                Text("Delete $name?", style = MaterialTheme.typography.titleLarge, color = heading(), textAlign = TextAlign.Center)
                Text("This can't be undone. The character and its history are removed.", style = MaterialTheme.typography.bodyMedium,
                    color = colors.onSurfaceVariant, textAlign = TextAlign.Center)
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    OutlinedButton(dismiss, Modifier.weight(1f).height(44.dp)) { Text("Cancel") }
                    Button(delete, Modifier.weight(1f).height(44.dp),
                        colors = ButtonDefaults.buttonColors(containerColor = colors.error, contentColor = colors.onError)) { Text("Delete") }
                }
            }
        }
    }
}
