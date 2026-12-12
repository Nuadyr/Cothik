#!/usr/bin/env bash
# Build Cothik.apk locally (Linux/macOS). Mirrors .github/workflows/build-apk.yml.
# Needs: .NET 10 SDK, JDK 21+. Run:  scripts/build-apk.sh [--skip-tests]
# Signing: set COTHIK_KEYSTORE + COTHIK_KEYSTORE_PASSWORD (+ optional COTHIK_KEY_ALIAS), otherwise a key is
# created once at ~/.cothik/release.jks and reused so later builds install over earlier ones.
set -euo pipefail
cd "$(dirname "$0")/.."
die() { printf 'error: %s\n' "$*" >&2; exit 1; }
command -v dotnet >/dev/null || die "dotnet not found. Install the .NET 10 SDK."
command -v keytool >/dev/null || die "keytool not found. Install a JDK (21+)."

if [ "${1:-}" != "--skip-tests" ]; then
  python3 tools/validate_data.py
  dotnet test tests/Cothik.Core.Tests/Cothik.Core.Tests.csproj -c Release
fi

dotnet workload install android
SDK="${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Android/Sdk}}"
dotnet build app/Cothik.App.csproj -t:InstallAndroidDependencies -f net10.0-android \
  -p:AndroidSdkDirectory="$SDK" -p:AcceptAndroidSDKLicenses=True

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

rm -rf out dist
dotnet publish app/Cothik.App.csproj -c Release -f net10.0-android -o out \
  -p:AndroidSdkDirectory="$SDK" -p:AndroidKeyStore=true -p:AndroidSigningKeyStore="$KS" \
  -p:AndroidSigningKeyAlias="$ALIAS" -p:AndroidSigningKeyPass=env:KS_PASS -p:AndroidSigningStorePass=env:KS_PASS

mkdir -p dist
cp "$(ls out/*-Signed.apk | head -n1)" dist/Cothik.apk
echo "Done: dist/Cothik.apk   (install with: adb install -r dist/Cothik.apk)"
