#!/bin/bash
# Looks for a freeze: opens SEND THE GAME, SEND THE FILE, waits for Android's sharing, goes back, and looks whether the app still draws.
# "online" opens a room on the internet before every turn, in a network that lets only web pages through. When the app stands still, the
# work of all its threads is written down. bash share.sh app.apk com.the.package plain|online seconds
APK=$1; PKG=$2; WAY=$3; SECS=${4:-1200}; LOAD=${5:-1}; mkdir -p phone; A="timeout 60 adb"; i() { timeout 60 adb shell input "$@" < /dev/null; }; pic() { timeout 40 adb exec-out screencap -p > "phone/$1.png" < /dev/null; }
top() { $A shell dumpsys activity activities | grep -m1 -i "ResumedActivity" | tr -d '\r'; }
timeout 400 adb install -r -g "$APK" || exit 1
$A logcat -G 16M; $A shell wm size 720x1520; $A shell wm density 280; $A shell settings put secure immersive_mode_confirmations confirmed; $A shell settings put global hide_error_dialogs 1; $A shell svc power stayon true; $A shell input keyevent 82; sleep 12; $A shell input keyevent 3; sleep 4
$A root; sleep 6; $A wait-for-device; $A logcat -c; [ "$WAY" = online ] && for p in 5055:5058 27000:27002; do $A shell iptables -I INPUT -p udp --sport $p -j DROP; done
# the opening plays; this phone has no AR: Android says so once (back closes it). Then the first start asks for a name and shows the story film (back skips it)
$A shell am start -n "$PKG/com.unity3d.player.UnityPlayerActivity"; sleep 45; pic start; top | grep -q UnityPlayer || i keyevent 4; for k in $(seq 1 40); do sleep 5; $A logcat -d -s Unity:V | grep -aq "opening film:\|opening: " && break; done; echo "home after $((45+k*5)) s: $($A logcat -d -s Unity:V | grep -a "opening" | tail -1 | cut -c40-300)"
sleep 8; top | grep -q UnityPlayer || { i keyevent 4; sleep 5; }; pic first; i tap 285 484; sleep 14; i keyevent 4; sleep 12; pic home; P=$($A shell pidof "$PKG"); echo "process $P"
# how many times the app has shown a new picture in the last seconds
drawn() { $A logcat -d -v epoch -s EGL_emulation:D | awk -v s="$1" -v p="$P" '$2==p && $1+0>=s' | grep -c app_time_stats; }
now() { $A shell date +%s; }
T0=$(date +%s); n=0; bad=0; miss=0; [ "$LOAD" = 2 ] && for k in 1 2 3; do $A shell "nohup sh -c 'while :; do :; done' > /dev/null 2>&1 &"; done       # a busy phone
i tap 1300 636; sleep 10; pic where
while [ $(( $(date +%s) - T0 )) -lt "$SECS" ]; do
  n=$((n+1)); if [ "$WAY" = online ]; then i tap 1180 380; sleep 6; [ $n = 1 ] && pic online; i tap 440 462; sleep 18; [ $n -le 2 ] && pic room$n; i tap 95 53; sleep 4; i tap 95 53; sleep 4; fi
  i tap 760 671; sleep 4; [ $n = 1 ] && pic send; [ $((n % 2)) = 1 ] && $A shell "rm -f /sdcard/Download/WARDOOR/*.apk; content delete --uri content://media/external/downloads --where \"_display_name like 'WARDOOR%'\"" > /dev/null 2>&1
  i tap 1187 514; c=0; for k in $(seq 1 40); do sleep 1; top | grep -q Chooser && { c=$k; break; }; done; [ $n = 1 ] && pic chooser; sleep $((n % 4)); i keyevent 4; sleep 3; s=$(now); sleep 7; d=$(drawn $s); [ $c = 0 ] && { miss=$((miss+1)); pic miss$miss; }; echo "turn $n: sharing opened after $c s, pictures afterwards: $d; $(top | grep -o '[A-Za-z]*Activity ' | head -1)"
  if [ "$d" = 0 ]; then sleep 15; d=$(drawn $s); fi
  if [ "$d" = 0 ]; then echo "NOT ALIVE after turn $n"; pic frozen; bad=1; $A shell debuggerd -b $P > phone/threads.txt 2>&1; $A shell "kill -3 $P"; sleep 4; $A shell "ls -t /data/anr | head -1" ; $A shell 'cat /data/anr/$(ls -t /data/anr | head -1)' > phone/java.txt 2>/dev/null; sleep 20; echo "20 s later: $(drawn $s) pictures"; $A shell debuggerd -b $P > phone/threads2.txt 2>&1; break; fi
  [ $miss -ge 4 ] && { echo "the sharing does not open"; break; }; i tap 95 53; sleep 3; [ $((n % 5)) = 0 ] && pic turn$n
done
$A logcat -d > phone/log.txt; echo "turns: $n, missed $miss, frozen: $bad, stuck sound freed: $(grep -ac "sound was stuck and is free" phone/log.txt), not found: $(grep -ac "its device was not found" phone/log.txt)"
if [ $bad = 1 ]; then grep -n "sysTid" phone/threads.txt | head -80; awk '/"UnityMain"/{f=1} f{print} /^$/{if(f) exit}' phone/threads.txt | cut -c1-200 | head -50; fi
exit $bad
