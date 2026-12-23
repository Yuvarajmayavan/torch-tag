#!/bin/sh
# needs mono (apt install mono-mcs mono-runtime libmono-system-core4.0-cil)
cd "$(dirname "$0")" && R=../../unity/Assets/Scripts/Runtime && mcs -langversion:latest -out:/tmp/turn.exe Shim.cs Turn.cs $R/TurnSense.cs && mono /tmp/turn.exe
