# The rail of the terrace stairs holds people, can be jumped over, and leaves the way open. bash rail.sh
cd "$(dirname "$0")"; R=../../unity/Assets/Scripts/Runtime; rm -f /tmp/cs/run/sdrail/sdrail.dll; bash /tmp/cs/build.sh sdrail Rail.cs Shim2.cs ../tracktest/Shim.cs $R/SdWorld.cs $R/SdShell.cs | grep -v warning | grep error && exit 1
/tmp/cs/sdk/dotnet /tmp/cs/run/sdrail/sdrail.dll ${WORLD:-../../unity/Assets/Resources/Street/world.bytes}
