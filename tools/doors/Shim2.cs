// the few names of TT and Unity's Vector3 this check needs beside tools/tracktest/Shim.cs
namespace TorchTag { public class WeaponStats { public string id, name; public int mag; public float rate, reload, damage, spread, kick; public bool auto; public int pellets=1; public bool scope, quiet; public string cls="rifle"; public int burst; public float range=.6f, zoom=1; public string Base=>id; }
 public static class TT { public static readonly WeaponStats[] Weapons = { new WeaponStats{id="pistol",cls="pistol",mag=12,rate=.2f,reload=1.5f,damage=34,spread=.008f}, new WeaponStats{id="smg",cls="smg",mag=32,rate=.068f,reload=1.7f,damage=13,spread=.018f,auto=true}, new WeaponStats{id="spectre",quiet=true,cls="smg",mag=30,rate=.085f,reload=1.8f,damage=15,spread=.014f,auto=true}, new WeaponStats{id="rifle",mag=30,rate=.105f,reload=2,damage=20,spread=.012f,auto=true}, new WeaponStats{id="burst",mag=24,rate=.07f,reload=2,damage=26,spread=.009f,burst=3}, new WeaponStats{id="dmr",mag=10,rate=.32f,reload=2.3f,damage=58,spread=.003f,scope=true}, new WeaponStats{id="lmg",mag=80,rate=.09f,reload=3.6f,damage=19,spread=.02f,auto=true}, new WeaponStats{id="shotgun",cls="shotgun",mag=6,rate=.75f,reload=2.4f,damage=14,spread=.06f,pellets=8} }; public static int WeaponIndex(string id){ for(int i=0;i<Weapons.Length;i++) if(Weapons[i].id==id) return i; return 0; } } }
namespace TorchTag
{
    // what SdTalk needs of the spoken words
    public class Line { public int who; public string text; public Line(int w, string t) { who = w; text = t; } }
    public static class Time { public static float unscaledTime => 0; } public class Voice { public static Voice I; public static implicit operator bool(Voice v) => v != null; public bool Speaking => false; public float Say(int w, string t) => 0; public bool Fetch(int w, string t) => false; }
}
namespace UnityEngine { public static class Debug { public static int Errors; public static void Log(object o) { Errors++; System.Console.WriteLine(o); } } }
