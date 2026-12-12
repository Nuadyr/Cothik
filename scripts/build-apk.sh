#!/usr/bin/env bash
# Build the Cothik release APK locally (Linux/macOS). Mirrors .github/workflows/build-apk.yml.
#
# Usage:  scripts/build-apk.sh [--skip-tests]
# Needs:  rustup/cargo, JDK 17+, Android SDK (ANDROID_HOME or ANDROID_SDK_ROOT) with
#         platform android-34, build-tools 34.0.0 and NDK 26.3.11579264.
# Signing: set COTHIK_KEYSTORE and COTHIK_KEYSTORE_PASSWORD to use your own key.
#          Otherwise a key is created once at ~/.cothik/release.jks and reused,
#          so later builds install over earlier ones.
set -euo pipefail

NDK_VERSION="${NDK_VERSION:-26.3.11579264}"
TARGET="aarch64-linux-android"
cd "$(dirname "$0")/.."

say()  { printf '\n==> %s\n' "$*"; }
die()  { printf 'error: %s\n' "$*" >&2; exit 1; }
need() { command -v "$1" >/dev/null 2>&1 || die "$1 not found. $2"; }

need cargo   "Install Rust from https://rustup.rs"
need rustup  "Install Rust from https://rustup.rs"
need java    "Install a JDK (17 or newer)"
need keytool "Install a JDK (17 or newer)"

SDK="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-}}"
[ -n "$SDK" ] && [ -d "$SDK" ] || die "Set ANDROID_HOME (or ANDROID_SDK_ROOT) to your Android SDK directory"
NDK="$SDK/ndk/$NDK_VERSION"
if [ ! -d "$NDK" ]; then
  SDKM="$SDK/cmdline-tools/latest/bin/sdkmanager"
  [ -x "$SDKM" ] || die "NDK $NDK_VERSION missing and sdkmanager not found. Install with: sdkmanager \"platforms;android-34\" \"build-tools;34.0.0\" \"ndk;$NDK_VERSION\""
  say "Installing Android SDK pieces"
  "$SDKM" "platforms;android-34" "build-tools;34.0.0" "ndk;$NDK_VERSION"
fi
export ANDROID_HOME="$SDK" ANDROID_SDK_ROOT="$SDK" ANDROID_NDK_ROOT="$NDK" ANDROID_NDK_HOME="$NDK"

if [ "${1:-}" != "--skip-tests" ]; then
  say "Running rules-engine tests"
  cargo test -p companion_core
fi

say "Checking Rust target and cargo-apk"
rustup target add "$TARGET"
command -v cargo-apk >/dev/null 2>&1 || cargo install cargo-apk --locked

say "Preparing signing key"
if [ -n "${COTHIK_KEYSTORE:-}" ]; then
  [ -f "$COTHIK_KEYSTORE" ] || die "COTHIK_KEYSTORE does not point to a file"
  [ -n "${COTHIK_KEYSTORE_PASSWORD:-}" ] || die "Set COTHIK_KEYSTORE_PASSWORD"
  KS="$COTHIK_KEYSTORE"; PW="$COTHIK_KEYSTORE_PASSWORD"
else
  KS="$HOME/.cothik/release.jks"; PW="cothik-local"
  if [ ! -f "$KS" ]; then
    mkdir -p "$(dirname "$KS")"
    keytool -genkeypair -keystore "$KS" -alias release -keyalg RSA -keysize 2048 -validity 10000 \
      -storepass "$PW" -keypass "$PW" -dname "CN=Cothik, O=Nuadyr"
    echo "Created local signing key at $KS (back it up if you plan to publish)"
  fi
fi
export CARGO_APK_RELEASE_KEYSTORE="$KS" CARGO_APK_RELEASE_KEYSTORE_PASSWORD="$PW"

say "Building release APK"
cargo apk build --release --lib -p companion_app --target "$TARGET"

APK="$(ls -t target/release/apk/*.apk 2>/dev/null | head -n1 || true)"
[ -n "$APK" ] || die "Build finished but no APK found in target/release/apk/"
say "Done: $APK"
echo "Install with: adb install -r \"$APK\""
