#!/usr/bin/env bash
# Build Cothik.apk locally (Linux/macOS). Mirrors .github/workflows/build-apk.yml.
# Needs: Gradle 8.11.1, Android SDK (ANDROID_HOME), JDK 21+. Run:  scripts/build-apk.sh [--skip-tests]
# Signing: set COTHIK_KEYSTORE + COTHIK_KEYSTORE_PASSWORD (+ optional COTHIK_KEY_ALIAS), otherwise a key is
# created once at ~/.cothik/release.jks and reused so later builds install over earlier ones.
set -euo pipefail
cd "$(dirname "$0")/.."
die() { printf 'error: %s\n' "$*" >&2; exit 1; }
command -v gradle >/dev/null || die "gradle not found. Install Gradle 8.11.1."
command -v keytool >/dev/null || die "keytool not found. Install a JDK (21+)."

if [ "${1:-}" != "--skip-tests" ]; then
  python3 tools/validate_data.py
  gradle :app:testReleaseUnitTest
fi

if [ -n "${COTHIK_KEYSTORE:-}" ]; then
  KS="$COTHIK_KEYSTORE"; export KS_PASS="${COTHIK_KEYSTORE_PASSWORD:?set COTHIK_KEYSTORE_PASSWORD}"; ALIAS="${COTHIK_KEY_ALIAS:-release}"
else
  KS="$HOME/.cothik/release.jks"; export KS_PASS="cothik-local"; ALIAS="release"
  if [ ! -f "$KS" ]; then
    mkdir -p "$(dirname "$KS")"
    keytool -genkeypair -keystore "$KS" -alias release -keyalg RSA -keysize 2048 -validity 10000 \
      -storepass "$KS_PASS" -keypass "$KS_PASS" -dname "CN=Cothik, O=Nuadyr"
  fi
fi

export KS_FILE="$KS" KS_ALIAS="$ALIAS"
rm -rf dist
gradle :app:assembleRelease

mkdir -p dist
cp app/build/outputs/apk/release/app-release.apk dist/Cothik.apk
echo "Done: dist/Cothik.apk   (install with: adb install -r dist/Cothik.apk)"
