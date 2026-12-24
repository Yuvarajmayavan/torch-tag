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
# SEVEN DOORS with real hands: the app says what is to be done ("HAND ..."). The screen lies on its side: 1520 wide, 720 high.
# The turn sensor and gravity are set in the pretended phone (it is held with its long side level: gravity along x)
CARD2=970
hands() {
  # Android's own question: its button is looked for on the screen; not found: back, which means no
  allow() {
    for k in 1 2 3 4 5; do
      timeout 60 adb shell uiautomator dump /sdcard/u.xml < /dev/null; B=$(timeout 20 adb shell cat /sdcard/u.xml < /dev/null | tr '>' '\n' | grep "permission_allow_foreground_only_button\|permission_allow_button" | grep -o 'bounds="[^"]*"' | head -1 | grep -o '[0-9][0-9]*' | tr '\n' ' '); set -- $B
      [ -n "$4" ] && { i tap $((($1+$3)/2)) $((($2+$4)/2)); return; }; sleep 2
    done; i keyevent 4
  }
  i() { timeout 60 adb shell input "$@" < /dev/null; }; s() { timeout 20 adb emu sensor set "$@" < /dev/null; }
  timeout 1800 adb logcat -s Unity:V | grep -a --line-buffered "check: HAND" | while read -r l; do case "$l" in
    *"HAND listen"*) i tap 933 479; sleep 3; allow ;;
    *"HAND fight"*) s acceleration 9.81:0:0; i swipe 220 500 220 370 5000; i swipe 850 330 1150 330 900; i tap 1427 327; i swipe 1300 500 1300 498 2500; i tap 1427 327; i swipe 1150 300 800 340 900; i tap 1447 460; i swipe 220 500 260 380 5000; i tap 1420 587; i swipe 1300 500 1300 498 1500; i swipe 220 500 200 370 4000 ;;
    *"HAND turn"*) s acceleration 9.81:0:0; s gyroscope -1:0:0 ;;
    *"HAND tilt"*) s gyroscope 0:-1:0 ;;
    *"HAND still"*) s gyroscope 0:0:0 ;;
    *"HAND face down"*) s acceleration 0:0:-9.81 ;;
    *"HAND face up"*) s acceleration 9.81:0:0 ;;
    *"HAND ask"*) i tap 592 251 ;;
    *"HAND skip"*) i tap 167 53 ;;
    *"HAND pause"*) i tap 1469 48 ;;
    *"HAND controls"*) i tap 220 589 ;;
    *"HAND drag"*) i swipe 1300 500 1100 300 2500 ;;
    *"HAND done"*) i tap 1167 41 ;;
    *"HAND resume"*) i tap 220 267 ;;
    *"HAND new fire"*) i swipe 1100 300 1100 302 4000 ;;
    # home: START, then FRIENDS NEARBY, then MAKE A ROOM. A slow phone needs its time for every page
    *"HAND friends start"*) i tap 1300 647 ;;
    *"HAND friends"*) case "$l" in *"3 cards"*) CARD2=760 ;; esac; i tap 1300 636; sleep 9; i tap $CARD2 380; sleep 9; i tap 300 201 ;;
    # what the app sends to other phones must be the very file it was installed from
    *"HAND download"*) timeout 20 adb forward tcp:47781 tcp:47781 < /dev/null; curl -s -m 180 -o /tmp/sent.apk http://127.0.0.1:47781/WARDOOR.apk; curl -s -m 20 http://127.0.0.1:47781/ | grep -o "DOWNLOAD &nbsp;[0-9]* MB" > phone/sent.txt; cmp /tmp/sent.apk "$APK" >> phone/sent.txt 2>&1 && echo "the sent file is the same" >> phone/sent.txt ;;
    *"HAND share"*) sleep 8; timeout 40 adb exec-out screencap -p > phone/share.png < /dev/null; timeout 20 adb shell ls -l /sdcard/Download/WARDOOR/ < /dev/null > phone/copy.txt 2>&1; i keyevent 4; sleep 3; i keyevent 4 ;;
  esac; done
}
# (the microphone is not allowed yet, as on a new phone: the game has to ask for it)
timeout 60 adb shell pm revoke "$PKG" android.permission.RECORD_AUDIO
$A shell am start -n "$PKG/com.unity3d.player.UnityPlayerActivity" -e rw check
hands > /dev/null 2>&1 &
T0=$(date +%s); n=0; end=""
while [ $(( $(date +%s) - T0 )) -lt "$SECS" ]; do
  sleep 15; n=$((n+1)); [ $((n % 2)) = 1 ] && timeout 40 adb exec-out screencap -p > phone/$(printf %02d $n).png
  P=$($A shell pidof "$PKG"); $A logcat -d -s Unity:V > phone/unity.txt; L=$(grep -a "Room Wars check: " phone/unity.txt | tail -1 | sed 's/.*Room Wars check: //')
  echo "$(( $(date +%s) - T0 )) s: process ${P:-GONE}, last word: ${L:0:100}"
  [ -z "$P" ] && break; [ "$L" = finished ] && { end=yes; break; }
done
$A logcat -d > phone/log.txt; $A logcat -d -s Unity:V > phone/unity.txt; $A logcat -d -b crash > phone/crash.txt
echo "--- what the app says"; grep -a "Room Wars check: " phone/unity.txt | sed 's/.*Room Wars check: //'
echo "--- the game sent to another phone"; cat phone/sent.txt phone/copy.txt 2>/dev/null; echo "--- errors"; grep -aE " E Unity|Exception" phone/unity.txt | grep -av "Room Wars check" | sed 's/^.* [EWI] Unity *: //' | grep -av "^ *$\|^\[ line" | cut -c1-300 | sort | uniq -c | sort -rn | head -40; head -40 phone/crash.txt
[ -n "$end" ] && ! grep -aq "Room Wars check: .*NOT " phone/unity.txt
