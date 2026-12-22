#!/bin/bash
# run.sh <folder of a .NET 8 SDK> <work folder with *.rgb pictures>
export RES=$(cd "$(dirname "$0")/../../unity/Assets/Resources" && pwd)/; set -e; H=$(cd "$(dirname "$0")" && pwd); D=$1; W=$2; R=$H/../../unity/Assets/Scripts/Runtime/; cp $H/*.cs $H/srv.py $W/; gcc -shared -fPIC -O2 -w -o $W/libtensorflowlite_jni.so $H/lite.c
R=$R W=$W python3 - <<'P'
import os
R=os.environ['R']; s=open(R+'FaceScan.cs').read(); face=s[s.index('    // one picture, upright, first row on top'):s.index('    public class FaceScan : MonoBehaviour')]
e=open(R+'Eyes.cs').read(); a=e.index('    static class Lite'); lite=e[a:e.index('\n    }\n',a)+7]; a=e.index('        internal class Net1 : IDisposable'); net=e[a:e.index('\n        }\n',a)+11]
open(os.environ['W']+'/Face.cs','w').write('using System; using System.Collections.Generic; using System.IO; using System.Runtime.InteropServices; using UnityEngine;\nnamespace TorchTag {\n'+lite+'\n    public class Eyes {\n'+net+'\n    }\n'+face+'\n    public class FacePic { public const int N = 468; public string name; public byte[] jpg; public Vector3[] pts = new Vector3[N]; public void Measure() {} }\n}\n')
P
cd $W; NET=$(ls -d $D/packs/Microsoft.NETCore.App.Ref/*/ref/net8.0); $D/dotnet $(ls -d $D/sdk/*/Roslyn/bincore/csc.dll) -nologo -t:exe -out:T.dll -langversion:latest -nowarn:0649 $(ls $NET/*.dll | sed 's/^/-r:/') Shim.cs Face.cs Test.cs
echo '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' > T.runtimeconfig.json; LD_LIBRARY_PATH=$W $D/dotnet T.dll *.rgb
