namespace UnityEngine
{
    public struct Vector2 { public float x, y; } public struct Vector3 { public float x, y, z; } public struct Quaternion { public float x, y, z, w; }
    public static class Debug { public static void Log(object o) => System.Console.WriteLine(o); public static void LogWarning(object o) => System.Console.WriteLine("warning: " + o); public static void LogError(object o) => System.Console.WriteLine("error: " + o); }
}
