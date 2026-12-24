#!/bin/bash
# plays the opening on this pretended phone: loading takes long, loading is quick (the light copy), tapped away, left in the middle. check.sh app.apk
P=com.yuvaraj.filmcheck; A="timeout 60 adb"; mkdir -p film; pic() { timeout 40 adb exec-out screencap -p > "film/$1.png" < /dev/null; }; now() { date +%s%3N; }
$A install -r "$1" || exit 1; $A logcat -G 8M; $A shell settings put secure immersive_mode_confirmations confirmed; $A shell settings put global hide_error_dialogs 1; $A shell wm size 1080x2392; $A shell wm density 420; $A shell svc power stayon true; $A shell input keyevent 82; sleep 8; $A shell input keyevent 3; sleep 5; echo "Android $($A shell getprop ro.build.version.release)"
tell() { $A logcat -d -s Unity:V | grep -a "film check\|Room Wars" | sed 's/^.* I Unity *: //'; }; has() { $A logcat -d -s Unity:V < /dev/null | grep -aq "$1"; }; till() { local k=0; while ! has "$1" && [ $k -lt "$2" ]; do sleep .3; k=$((k+1)); done; }
run() { $A shell am force-stop $P; sleep 2; $A logcat -c; $A shell am start -n $P/.T "$@" > /dev/null; }
shots() { local n=$1 t0=$(now) k=0; while [ $(( $(now) - t0 )) -lt $(( $2 * 1000 )) ]; do pic "$n-$(printf %05d $(( $(now) - t0 )))"; k=$((k+1)); done; echo "$n: $k pictures"; }
end() { till "film check: home" 60; echo "--- $2"; tell | tee film/$1.txt; $A logcat -d -b crash | grep -a "filmcheck" -A 25 | head -40 | tee film/$1-crash.txt; }
run --ei load 11000; shots long 17; end long "loading takes 11 s"
run --ei load 2500 --ez light true; shots quick 13; end quick "the light copy, loading takes 2.5 s"
run --ei load 1500; till "loaded at" 40; sleep 1; $A shell input tap 1200 500; shots tap 3; end tap "tapped away"
run --ei load 1500 --ez sound true; till "loaded at" 40; sleep 1; $A shell input keyevent 3; sleep 9; pic away; $A shell am start -n $P/.T > /dev/null; shots back 9; end back "left in the middle for 9 s, with a stuck sound"
run --ei load 1500 --ez light true; $A shell screenrecord --size 1196x540 --bit-rate 6000000 --time-limit 13 /sdcard/r.mp4 & sleep 17; $A pull /sdcard/r.mp4 film/movie.mp4 > /dev/null; end movie "filmed"
grep -aq "NOT " film/*.txt && { echo "something is NOT right"; exit 1; }; for f in long quick tap back; do grep -aq "film check: home" film/$f.txt || { echo "$f did not come to the home screen"; exit 1; }; [ -s film/$f-crash.txt ] && { echo "$f crashed"; exit 1; }; done; grep -aq "skipped" film/tap.txt || { echo "the tap did nothing"; exit 1; }; echo "all right"
