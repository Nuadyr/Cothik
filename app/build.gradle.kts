plugins { id("com.android.application"); id("org.jetbrains.kotlin.android"); id("org.jetbrains.kotlin.plugin.compose") }
android {
    namespace = "com.nuadyr.cothik"; compileSdk = 35
    defaultConfig { applicationId = "com.nuadyr.cothik.preview"; minSdk = 26; targetSdk = 35; versionCode = 1; versionName = "0.2.0"; ndk { abiFilters += "arm64-v8a" } }
    val ks = System.getenv("KS_FILE")
    if (ks != null) signingConfigs.create("ci") { storeFile = file(ks); storePassword = System.getenv("KS_PASS"); keyAlias = System.getenv("KS_ALIAS"); keyPassword = System.getenv("KS_PASS") }
    buildTypes.getByName("release") { signingConfig = signingConfigs.findByName("ci") ?: signingConfigs.getByName("debug") }
    buildFeatures.compose = true
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    kotlinOptions.jvmTarget = "17"
}
dependencies {
    implementation("net.java.dev.jna:jna:5.15.0@aar")
    implementation(platform("androidx.compose:compose-bom:2024.12.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.9.3")
}
