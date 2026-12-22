package com.nuadyr.cothik
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
private fun c(v: Long) = Color(0xFF000000 or v)
private val light = lightColorScheme(
    primary = c(0x223D55), onPrimary = c(0xFFFFFF), primaryContainer = c(0xCFCFE7), onPrimaryContainer = c(0x193142),
    secondary = c(0x43444B), onSecondary = c(0xFFFFFF), secondaryContainer = c(0xE9EAEC), onSecondaryContainer = c(0x2C2C30),
    background = c(0xF5F6F7), onBackground = c(0x111213), surface = c(0xFFFFFF), onSurface = c(0x111213),
    surfaceVariant = c(0xE9EAEC), onSurfaceVariant = c(0x43444B), surfaceContainerLowest = c(0xFFFFFF),
    surfaceContainerLow = c(0xF5F6F7), surfaceContainer = c(0xEDEEF0), surfaceContainerHigh = c(0xE2E3E6),
    surfaceContainerHighest = c(0xD8D9DD), outline = c(0x656672), outlineVariant = c(0xD1D3D7),
    error = c(0xC0262D), onError = c(0xFFFFFF), errorContainer = c(0xFBE4E7), onErrorContainer = c(0x7A0F1F))
private val dark = darkColorScheme(
    primary = c(0xBBBBDD), onPrimary = c(0x111213), primaryContainer = c(0x193142), onPrimaryContainer = c(0xCFCFE7),
    secondary = c(0xBEBBB2), onSecondary = c(0x111213), secondaryContainer = c(0x2C2C30), onSecondaryContainer = c(0xCDCAC1),
    background = c(0x111213), onBackground = c(0xCDCAC1), surface = c(0x1A1A1D), onSurface = c(0xCDCAC1),
    surfaceVariant = c(0x2C2C30), onSurfaceVariant = c(0xBEBBB2), surfaceContainerLowest = c(0x111213),
    surfaceContainerLow = c(0x1A1A1D), surfaceContainer = c(0x212124), surfaceContainerHigh = c(0x2C2C30),
    surfaceContainerHighest = c(0x36363B), outline = c(0x888A96), outlineVariant = c(0x43444B),
    error = c(0xFF3333), onError = c(0x111213), errorContainer = c(0x330000), onErrorContainer = c(0xFF6666))
@Composable fun heading() = if (isSystemInDarkTheme()) c(0xE6E3DA) else c(0x111213)
@Composable fun CothikTheme(content: @Composable () -> Unit) {
    val t = Typography()
    fun serif(s: androidx.compose.ui.text.TextStyle) = s.copy(fontFamily = FontFamily.Serif, fontWeight = FontWeight.SemiBold)
    MaterialTheme(if (isSystemInDarkTheme()) dark else light, Shapes(extraLarge = RoundedCornerShape(20.dp)),
        t.copy(titleLarge = serif(t.titleLarge), titleMedium = serif(t.titleMedium), titleSmall = serif(t.titleSmall)), content)
}
