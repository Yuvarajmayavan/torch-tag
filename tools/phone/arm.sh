#!/bin/bash
# Android itself, in a container on an ARM computer: the same kind of processor as in a phone, so nothing has to be translated
sudo apt-get update -q > /dev/null; sudo apt-get install -yq adb 2>&1 | tail -1
sudo modprobe binder_linux devices=binder,hwbinder,vndbinder || exit 1
# (adb takes the port for an emulator too, and then knows two of them)
export ANDROID_SERIAL=localhost:5555; [ -n "$GITHUB_ENV" ] && echo "ANDROID_SERIAL=$ANDROID_SERIAL" >> "$GITHUB_ENV"
docker run -d --privileged --name redroid -p 5555:5555 redroid/redroid:14.0.0_64only-latest androidboot.redroid_width=1520 androidboot.redroid_height=720 androidboot.redroid_dpi=320 androidboot.redroid_fps=60 androidboot.redroid_gpu_mode=guest || exit 1
for i in $(seq 1 40); do
  sleep 5; adb connect localhost:5555 > /dev/null 2>&1; b=$(timeout 10 adb -s localhost:5555 shell getprop sys.boot_completed 2>/dev/null | tr -d '\r'); echo "$((i*5)) s: ${b:-not yet}"; [ "$b" = 1 ] && break
  docker ps -a --format '{{.Status}}' | head -1 | grep -q Exited && { docker logs redroid 2>&1 | tail; exit 1; }
done
adb devices; timeout 20 adb shell getprop ro.product.cpu.abilist; timeout 20 adb shell dumpsys SurfaceFlinger 2>/dev/null | grep -m2 -i "GLES"; [ "$b" = 1 ]
