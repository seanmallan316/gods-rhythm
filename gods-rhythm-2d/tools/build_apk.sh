#!/bin/bash
# Builds the Android app: tools/build_apk.sh [version name] [version code]
# Needs the Android SDK (platform 35, build-tools 35) in $ANDROID_HOME and JDK 11+.
set -e
V=${1:-0.9.0}; N=${2:-1}; H=$(cd "$(dirname "$0")/.." && pwd); SDK=${ANDROID_HOME:-/opt/android}; BT=$SDK/build-tools/35.0.0; AJ=$SDK/platforms/android-35/android.jar; B=${OUT:-$H/build}
rm -rf "$B/apk"; mkdir -p "$B/apk/assets" "$B/apk/gen" "$B/apk/cls"; cp -r "$H/game" "$B/apk/assets/game"; cp "$H/android/shell.js" "$B/apk/assets/game/js/shell.js"
python3 - "$B/apk/assets/game/index.html" <<'P'
import re,sys
f=sys.argv[1]; s=open(f,encoding='utf-8').read(); s=re.sub(r'<meta name="claude:search"[^>]*>','',s); assert '<script type="module"' in s; s=s.replace('<script type="module"','<script src="js/shell.js"></script><script type="module"',1); open(f,'w',encoding='utf-8').write(s)
P
cd "$B/apk"; "$BT/aapt2" compile --dir "$H/android/res" -o res.zip
"$BT/aapt2" link -o base.apk --manifest "$H/android/AndroidManifest.xml" -I "$AJ" --min-sdk-version 26 --target-sdk-version 35 --version-code "$N" --version-name "$V" -A assets -0 webp -0 mp3 -0 png -0 woff2 --java gen res.zip
javac --release 11 -cp "$AJ" -d cls $(find "$H/android/src" gen -name '*.java'); (cd cls && jar cf ../c.jar .); "$BT/d8" --release --min-api 26 --lib "$AJ" --output . c.jar; zip -qj base.apk classes.dex
"$BT/zipalign" -f -p 4 base.apk al.apk
# test key only. The store version must be signed with a private key kept out of this folder.
K=${KEYSTORE:-$H/android/keys/test.keystore}; P=${KEYPASS:-android}; [ -f "$K" ] || keytool -genkeypair -keystore "$K" -storepass "$P" -keypass "$P" -alias game -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Test build" 2>/dev/null
"$BT/apksigner" sign --ks "$K" --ks-pass "pass:$P" --ks-key-alias game --out "$B/GodsRhythm-$V.apk" al.apk; "$BT/apksigner" verify --verbose "$B/GodsRhythm-$V.apk" | head -4; ls -la "$B/GodsRhythm-$V.apk"
