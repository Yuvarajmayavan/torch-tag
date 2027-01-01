# Whole matches of SEVEN DOORS without a phone: bash run.sh [matches] [keys a door] [loose] [slowly] [computer against computer]
# needs the small C# set-up of the build machine (/tmp/cs/build.sh, see tools/tracktest)
cd "$(dirname "$0")"; R=../../unity/Assets/Scripts/Runtime; rm -f /tmp/cs/run/sdplay/sdplay.dll; bash /tmp/cs/build.sh sdplay Play.cs Shim2.cs ../tracktest/Shim.cs $R/SdWorld.cs $R/SdShell.cs $R/SdMatch.cs $R/SdBomb.cs $R/SdBrain.cs $R/SdTalk.cs $R/SdWire.cs $R/SdNet.cs $R/SdLan.cs $R/Net.cs | grep -v warning | grep error && exit 1
/tmp/cs/sdk/dotnet /tmp/cs/run/sdplay/sdplay.dll ${WORLD:-../../unity/Assets/Resources/Street/world.bytes} ${1:-12} ${2:-5} ${3:-2.3} ${4:-1.75} ${5:-.7} 0
