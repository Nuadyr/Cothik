plugins { id("com.android.application"); id("org.jetbrains.kotlin.android"); id("org.jetbrains.kotlin.plugin.compose") }
android {
    namespace = "com.nuadyr.cothik"; compileSdk = 35
    defaultConfig { applicationId = "com.nuadyr.cothik.preview"; minSdk = 26; targetSdk = 35; versionCode = 2; versionName = "0.2.0" }
    val ks = System.getenv("KS_FILE")
    if (ks != null) signingConfigs.create("ci") { storeFile = file(ks); storePassword = System.getenv("KS_PASS"); keyAlias = System.getenv("KS_ALIAS"); keyPassword = System.getenv("KS_PASS") }
    buildTypes.getByName("release") { signingConfig = signingConfigs.findByName("ci") ?: signingConfigs.getByName("debug") }
    buildFeatures.compose = true
    sourceSets["main"].assets.setSrcDirs(listOf("../data"))
    compileOptions { sourceCompatibility = JavaVersion.VERSION_17; targetCompatibility = JavaVersion.VERSION_17 }
    kotlinOptions.jvmTarget = "17"
}
dependencies {
    testImplementation("junit:junit:4.13.2")
    testImplementation("org.json:json:20240303")
    implementation(platform("androidx.compose:compose-bom:2024.12.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.9.3")
}
