#!/bin/sh
# needs mono (apt install mono-mcs mono-runtime libmono-system-core4.0-cil)
cd "$(dirname "$0")" && R=../../unity/Assets/Scripts/Runtime && mcs -langversion:latest -out:/tmp/tracktest.exe Shim.cs Test.cs $R/Net.cs $R/PlayerTrack.cs $R/Cores.cs && mono /tmp/tracktest.exe
