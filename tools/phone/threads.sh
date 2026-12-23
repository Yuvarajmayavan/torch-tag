#!/bin/bash
# who works in a fight: the threads of the app and what they use, and the functions behind it
PKG=com.yuvaraj.torchtag; mkdir -p phone; A="timeout 90 adb"
$A install -r -g TorchTag.apk > /dev/null; $A shell settings put secure immersive_mode_confirmations confirmed; $A logcat -c
$A shell am start -n "$PKG/com.unity3d.player.UnityPlayerActivity" -e rw check > /dev/null
for i in $(seq 1 60); do sleep 1; $A logcat -d -s Unity:V > phone/unity.txt; grep -aq "camera picture:" phone/unity.txt && break; done
P=$($A shell pidof $PKG); echo "pid $P after $i s"; sleep 6
echo "--- threads by name"; $A shell ps -T -p $P -o TID,CMD | awk '{print $2,$3}' | sort | uniq -c | sort -rn | head -60
echo "--- who uses the processor in a fight"; $A shell top -H -b -n 2 -d 4 -p $P 2>/dev/null | tail -45 | head -40
echo "--- simpleperf"; $A shell which simpleperf; docker exec redroid sh -c "simpleperf record -p $P -e cpu-clock -f 1000 --duration 8 -o /data/local/tmp/perf.data -g" 2>&1 | tail -4
docker exec redroid sh -c "simpleperf report -i /data/local/tmp/perf.data --sort comm,tid 2>/dev/null | head -40"
docker exec redroid sh -c "simpleperf report -i /data/local/tmp/perf.data --sort comm,dso 2>/dev/null | head -50"
docker exec redroid sh -c "simpleperf report -i /data/local/tmp/perf.data --comms UnityMain --sort dso,symbol 2>/dev/null | head -70"
docker cp redroid:/data/local/tmp/perf.data phone/perf.data 2>/dev/null; ls -la phone; $A logcat -d -s Unity:V > phone/unity.txt
