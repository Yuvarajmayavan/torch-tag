#!/bin/sh
# needs mono (apt install mono-mcs mono-runtime libmono-system-core4.0-cil)
cd "$(dirname "$0")" && R=../../unity/Assets/Scripts/Runtime && mcs -langversion:latest -out:/tmp/crowd.exe Shim.cs Crowd.cs $R/PlayerTrack.cs $R/Match.cs && mono /tmp/crowd.exe $1
