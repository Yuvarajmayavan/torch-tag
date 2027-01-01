# Eight players over a pretended network, whole matches: bash net.sh [rounds]; over real sockets on this computer: bash net.sh lan
cd "$(dirname "$0")"; R=../../unity/Assets/Scripts/Runtime; rm -f /tmp/cs/run/sdnet/sdnet.dll; bash /tmp/cs/build.sh sdnet Net.cs Shim2.cs ../tracktest/Shim.cs $R/SdWorld.cs $R/SdShell.cs $R/SdMatch.cs $R/SdBomb.cs $R/SdBrain.cs $R/SdTalk.cs $R/SdWire.cs $R/SdNet.cs $R/SdLan.cs $R/Net.cs | grep -v warning | grep error && exit 1
[ "$1" = build ] && exit 0
/tmp/cs/sdk/dotnet /tmp/cs/run/sdnet/sdnet.dll ${WORLD:-../../unity/Assets/Resources/Street/world.bytes} ${1:-1}
