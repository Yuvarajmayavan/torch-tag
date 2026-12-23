#!/bin/sh
# needs mono (apt install mono-mcs mono-runtime libmono-system-core4.0-cil). "Old" is the tracking code of 0.9.36, out of git
cd "$(dirname "$0")" && R=../../unity/Assets/Scripts/Runtime && git show 1ed3b63:unity/Assets/Scripts/Runtime/PlayerTrack.cs | sed 's/^namespace TorchTag/namespace Old/;s/^using System;/using System; using TorchTag;/' > /tmp/OldTrack.cs && mcs -langversion:latest -out:/tmp/duel.exe Shim.cs Duel.cs /tmp/OldTrack.cs $R/PlayerTrack.cs $R/Match.cs && mono /tmp/duel.exe
