#!/bin/bash
# builds the tiny app with the tools of the Android SDK alone: build.sh out.apk (from the repo's folder)
set -e; O=$(realpath -m "$1"); H=$(cd "$(dirname "$0")" && pwd); R=$(cd "$H/../../.." && pwd); S=${ANDROID_HOME:-$ANDROID_SDK_ROOT}; BT=$(ls -d "$S"/build-tools/*/ | sort -V | tail -1); PL=$(ls -d "$S"/platforms/android-3[5-6]*/ "$S"/platforms/android-34/ 2>/dev/null | head -1)android.jar
W=$(mktemp -d); mkdir -p "$W/c" "$W/a"; cp "$R"/unity/Assets/StreamingAssets/opening*.mp4 "$W/a/"; echo "tools $BT, android $PL"
javac -nowarn -source 8 -target 8 -cp "$PL" -d "$W/c" "$H"/src/*.java "$R/unity/Assets/Plugins/Android/Opening.java" "$R/unity/Assets/Plugins/Android/SoundGuard.java" 2>&1 | grep -v "^warning\|^Note\|warnings$" || true
"$BT/d8" --min-api 24 --lib "$PL" --output "$W" $(find "$W/c" -name '*.class'); "$BT/aapt2" link -o "$W/t.apk" -I "$PL" --manifest "$H/AndroidManifest.xml" --min-sdk-version 24 --target-sdk-version 35 -A "$W/a"
(cd "$W" && zip -qj t.apk classes.dex && "$BT/zipalign" -f 4 t.apk u.apk && keytool -genkeypair -keystore k.jks -storepass filmcheck -keypass filmcheck -alias k -keyalg RSA -validity 30 -dname CN=filmcheck > /dev/null 2>&1 && "$BT/apksigner" sign --ks k.jks --ks-pass pass:filmcheck --out "$O" u.apk); ls -la "$O"
