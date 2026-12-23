#!/bin/bash
# Starts the app on a pretended phone (Android's emulator) and lets it test itself (SelfTest.cs): the home screen, the turn sensor, a
# fight, a mission. Pictures, the log and the app's own words go into the folder phone. Ends with an error when the app dies, writes an
# error, or does not get to the end. bash start.sh app.apk com.the.package seconds
APK=$1; PKG=$2; SECS=${3:-600}; mkdir -p phone; A="timeout 60 adb"
echo "android $($A shell getprop ro.build.version.release), processors $($A shell getprop ro.product.cpu.abilist)"
timeout 400 adb install -r -g "$APK" || exit 1
$A logcat -G 16M
# there is no graphics chip here: a smaller screen, or one picture takes a second
$A shell wm size 720x1520; $A shell wm density 280
# nothing may lie over the game: an app without the focus is not started by Unity
$A shell settings put secure immersive_mode_confirmations confirmed; $A shell settings put global hide_error_dialogs 1
$A shell svc power stayon true; $A shell input keyevent 82; sleep 20; $A shell input keyevent 3; sleep 5; $A logcat -c
$A shell am start -n "$PKG/com.unity3d.player.UnityPlayerActivity" -e rw check
T0=$(date +%s); n=0; end=""
while [ $(( $(date +%s) - T0 )) -lt "$SECS" ]; do
  sleep 15; n=$((n+1)); [ $((n % 2)) = 1 ] && timeout 40 adb exec-out screencap -p > phone/$(printf %02d $n).png
  P=$($A shell pidof "$PKG"); $A logcat -d -s Unity:V > phone/unity.txt; L=$(grep -a "Room Wars check: " phone/unity.txt | tail -1 | sed 's/.*Room Wars check: //')
  echo "$(( $(date +%s) - T0 )) s: process ${P:-GONE}, last word: ${L:0:100}"
  [ -z "$P" ] && break; [ "$L" = finished ] && { end=yes; break; }
done
$A logcat -d > phone/log.txt; $A logcat -d -s Unity:V > phone/unity.txt; $A logcat -d -b crash > phone/crash.txt
echo "--- what the app says"; grep -a "Room Wars check: " phone/unity.txt | sed 's/.*Room Wars check: //'
echo "--- errors"; grep -aE " E Unity|Exception" phone/unity.txt | grep -av "Room Wars check" | sed 's/^.* [EWI] Unity *: //' | grep -av "^ *$\|^\[ line" | cut -c1-300 | sort | uniq -c | sort -rn | head -40; head -40 phone/crash.txt
[ -n "$end" ] && ! grep -aq "Room Wars check: .*NOT " phone/unity.txt
