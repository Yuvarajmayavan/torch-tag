# bash sea.sh   (the harbour's gangways, stairs and water)
cd "$(dirname "$0")"; R=../../unity/Assets/Scripts/Runtime; rm -f /tmp/cs/run/sdsea/sdsea.dll; bash /tmp/cs/build.sh sdsea Sea.cs Shim2.cs ../tracktest/Shim.cs $R/SdWorld.cs $R/SdShell.cs $R/SdMatch.cs $R/SdBomb.cs $R/SdBrain.cs $R/SdTalk.cs $R/SdWire.cs $R/SdNet.cs $R/SdLan.cs $R/Net.cs | grep -v warning | grep error && exit 1
/tmp/cs/sdk/dotnet /tmp/cs/run/sdsea/sdsea.dll ${WORLD:-../../unity/Assets/Resources/Harbour/world.bytes}
