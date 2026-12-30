#!/bin/sh
# builds the test app: build_apk.sh <version> <code> <out.apk>   (needs Godot 4.8 with templates and the Android SDK)
set -e; H=$(cd "$(dirname "$0")/.." && pwd); K=${KEYSTORE:-$H/../gods-rhythm-2d/android/keys/test.keystore}; P=${KEYPASS:-android}; AL=${KEYALIAS:-game}
sed -i "s/^version\/code=.*/version\/code=$2/; s/^version\/name=.*/version\/name=\"$1\"/" "$H/game/export_presets.cfg"; sed -i "s/^config\/version=.*/config\/version=\"$1\"/" "$H/game/project.godot"
export GODOT_ANDROID_KEYSTORE_RELEASE_PATH=$K GODOT_ANDROID_KEYSTORE_RELEASE_USER=$AL GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=$P
godot --headless --path "$H/game" --import >/dev/null 2>&1; godot --headless --path "$H/game" --export-release Android "$3" 2>&1 | grep -i -A3 "error\|unable\|fail" | grep -v "daemon\|adb" | head; ls -la "$3"
