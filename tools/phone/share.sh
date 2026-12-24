#!/bin/bash
# Looks for a freeze: opens SEND THE GAME, SEND THE FILE, waits for Android's sharing, goes back, and looks whether the app still draws.
# "online" opens a room on the internet before every turn, in a network that lets only web pages through. When the app stands still, the
# work of all its threads is written down. bash share.sh app.apk com.the.package plain|online seconds
APK=$1; PKG=$2; WAY=$3; SECS=${4:-1200}; mkdir -p phone; A="timeout 60 adb"; i() { timeout 60 adb shell input "$@" < /dev/null; }; pic() { timeout 40 adb exec-out screencap -p > "phone/$1.png" < /dev/null; }
timeout 400 adb install -r -g "$APK" || exit 1
$A logcat -G 16M; $A shell wm size 720x1520; $A shell wm density 280; $A shell settings put secure immersive_mode_confirmations confirmed; $A shell settings put global hide_error_dialogs 1; $A shell svc power stayon true; $A shell input keyevent 82; sleep 12; $A shell input keyevent 3; sleep 4
$A root; sleep 6; $A wait-for-device; $A logcat -c; [ "$WAY" = online ] && for p in 5055:5058 27000:27002; do $A shell iptables -I INPUT -p udp --sport $p -j DROP; done
$A shell am start -n "$PKG/com.unity3d.player.UnityPlayerActivity"; sleep 80; pic home; P=$($A shell pidof "$PKG"); echo "process $P"
# how many times the app has shown a new picture in the last seconds
drawn() { $A logcat -d -v epoch -s EGL_emulation:D | awk -v s="$1" -v p="$P" '$2==p && $1+0>=s' | grep -c app_time_stats; }
now() { $A shell date +%s; }; top() { $A shell dumpsys activity activities | grep -m1 -i "ResumedActivity" | tr -d '\r'; }
T0=$(date +%s); n=0; bad=0
i tap 1300 636; sleep 8; pic where
while [ $(( $(date +%s) - T0 )) -lt "$SECS" ]; do
  n=$((n+1)); if [ "$WAY" = online ]; then i tap 970 380; sleep 6; [ $n = 1 ] && pic online; i tap 440 462; sleep 16; [ $n -le 2 ] && pic room$n; i tap 95 53; sleep 4; fi
  i tap 760 671; sleep 4; [ $n = 1 ] && pic send; [ $((n % 2)) = 1 ] && $A shell "rm -f /sdcard/Download/WARDOOR/*.apk; content delete --uri content://media/external/downloads --where \"_display_name like 'WARDOOR%'\"" > /dev/null 2>&1
  i tap 1187 514; c=0; for k in $(seq 1 40); do sleep 1; top | grep -q Chooser && { c=$k; break; }; done; [ $n = 1 ] && pic chooser; sleep $((n % 4)); i keyevent 4; sleep 3; s=$(now); sleep 7; d=$(drawn $s); echo "turn $n: sharing opened after $c s, pictures afterwards: $d; $(top | grep -o '[A-Za-z]*Activity ' | head -1)"
  if [ "$d" = 0 ]; then sleep 15; d=$(drawn $s); fi
  if [ "$d" = 0 ]; then echo "NOT ALIVE after turn $n"; pic frozen; bad=1; $A shell debuggerd -b $P > phone/threads.txt 2>&1; $A shell "kill -3 $P"; sleep 4; $A shell "ls -t /data/anr | head -1" ; $A shell 'cat /data/anr/$(ls -t /data/anr | head -1)' > phone/java.txt 2>/dev/null; sleep 20; echo "20 s later: $(drawn $s) pictures"; $A shell debuggerd -b $P > phone/threads2.txt 2>&1; break; fi
  i tap 95 53; sleep 3; [ $((n % 5)) = 0 ] && pic turn$n
done
$A logcat -d > phone/log.txt; echo "turns: $n, frozen: $bad"
if [ $bad = 1 ]; then grep -n "sysTid" phone/threads.txt | head -80; awk '/"UnityMain"/{f=1} f{print} /^$/{if(f) exit}' phone/threads.txt | cut -c1-200 | head -50; fi
exit $bad
