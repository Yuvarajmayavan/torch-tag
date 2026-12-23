// The realistic people of the game: reads the small files made by tools/fighters (body with 81 bones and 32 face shapes,
// and the recorded human motions). Bodies and motions: Microsoft Rocketbox (MIT licence), new outfits by us.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace TorchTag
{
    public class FighterData
    {
        public string id; public string[] bone, part; public int[] parent; public Vector3[] pos; public Quaternion[] rot; public Mesh mesh; public Vector3[] verts; public byte[] mainBone;
        public readonly Dictionary<string, int> bones = new Dictionary<string, int>(), shapes = new Dictionary<string, int>();
        static readonly Dictionary<string, FighterData> cache = new Dictionary<string, FighterData>();

        public static readonly string[] Ids = { "seven", "vix", "meera", "ghost", "major", "kabir", "arjun" };
        public static readonly string[] Names = { "SEVEN", "VEERA", "ANITHA", "LEO", "MAJOR PANDI", "YUVA", "ARJUN" };
        public static readonly string[] Jobs = { "THE ONE WHO STAYS", "SIGNALS", "DOOR SCIENTIST", "OUT OF DOOR SIX", "CONTROL", "SQUAD LEADER", "FIRST IN" };
        public static int IndexOf(string id) { int i = Array.IndexOf(Ids, id); return i < 0 ? 0 : i; }
        public static bool Female(string id) => id == "meera";
        public static bool Covered(string id) => id == "ghost";              // a mask over the face: no face photo on this one

        static string Str(BinaryReader r) { int n = r.ReadByte(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); }
        public static void Forget(string keep = null) { var gone = new List<string>(); foreach (var k in cache.Keys) if (k != keep) gone.Add(k); foreach (var k in gone) { var d = cache[k]; cache.Remove(k); if (d.mesh) { if (Application.isPlaying) UnityEngine.Object.Destroy(d.mesh); else UnityEngine.Object.DestroyImmediate(d.mesh); } } }

        // only the ones without a face for close-ups (SEVEN DOORS); the home screen keeps its own
        public static void ForgetPlain() { var gone = new List<string>(); foreach (var k in cache.Keys) if (k.EndsWith("*")) gone.Add(k); foreach (var k in gone) { if (cache[k].mesh) UnityEngine.Object.Destroy(cache[k].mesh); cache.Remove(k); } }

        public static FighterData Get(string id, bool plain = false)
        {
            string key = plain ? id + "*" : id; if (cache.TryGetValue(key, out var d) && d.mesh) return d;
            var ta = Resources.Load<TextAsset>("Fighters/ft_" + id); if (!ta) { Debug.LogError("Room Wars: no fighter " + id); return null; }
            d = new FighterData { id = id }; d.Read(ta.bytes, plain); Resources.UnloadAsset(ta); cache[key] = d; return d;
        }

        void Read(byte[] raw, bool plain)
        {
            using (var r = new BinaryReader(new MemoryStream(raw)))
            {
                if (Str(r) != "RWF1") throw new Exception("fighter file"); int nb = r.ReadByte(); bone = new string[nb]; parent = new int[nb]; pos = new Vector3[nb]; rot = new Quaternion[nb]; var world = new Matrix4x4[nb]; var bind = new Matrix4x4[nb];
                for (int i = 0; i < nb; i++)
                {
                    bone[i] = Str(r); parent[i] = r.ReadByte(); pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); rot[i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).normalized; bones[bone[i]] = i;
                    var m = Matrix4x4.TRS(pos[i], rot[i], Vector3.one); world[i] = parent[i] < 255 ? world[parent[i]] * m : m; bind[i] = world[i].inverse;
                }
                int n = r.ReadInt32(); verts = new Vector3[n]; var nor = new Vector3[n]; var uv = new Vector2[n]; var bw = new BoneWeight[n]; mainBone = new byte[n];
                for (int i = 0; i < n; i++) verts[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < n; i++) nor[i] = new Vector3((r.ReadByte() - 128) / 127f, (r.ReadByte() - 128) / 127f, (r.ReadByte() - 128) / 127f).normalized;
                for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                for (int i = 0; i < n; i++)
                {
                    var w = new BoneWeight { boneIndex0 = r.ReadByte(), weight0 = r.ReadByte() / 255f, boneIndex1 = r.ReadByte(), weight1 = r.ReadByte() / 255f, boneIndex2 = r.ReadByte(), weight2 = r.ReadByte() / 255f, boneIndex3 = r.ReadByte(), weight3 = r.ReadByte() / 255f };
                    bw[i] = w; mainBone[i] = (byte)w.boneIndex0;
                }
                mesh = new Mesh { name = "fighter-" + id }; if (n > 65000) mesh.indexFormat = IndexFormat.UInt32; mesh.vertices = verts; mesh.normals = nor; mesh.uv = uv; mesh.boneWeights = bw; mesh.bindposes = bind;
                int ns = r.ReadByte(); part = new string[ns]; mesh.subMeshCount = ns; for (int k = 0; k < ns; k++) { part[k] = Str(r); int c = r.ReadInt32(); var t = new int[c]; for (int i = 0; i < c; i++) t[i] = r.ReadUInt16(); mesh.SetTriangles(t, k, false); }
                int nsh = plain ? 0 : r.ReadByte(); var dv = new Vector3[n];
                for (int k = 0; k < nsh; k++)
                {
                    string nm = Str(r); int c = r.ReadInt32(); Array.Clear(dv, 0, n); for (int i = 0; i < c; i++) { int v = r.ReadUInt16(); dv[v] = new Vector3(r.ReadInt16() / 2e5f, r.ReadInt16() / 2e5f, r.ReadInt16() / 2e5f); }
                    shapes[nm] = k; mesh.AddBlendShapeFrame(nm, 100, dv, null, null);
                }
                mesh.RecalculateTangents(); mesh.bounds = new Bounds(new Vector3(0, .95f, 0), new Vector3(2.4f, 2.4f, 2.4f));
            }
        }
        public int B(string n) => bones.TryGetValue(n, out int i) ? i : -1;
        // the vertices of one part of the body
        public int[] VertsOf(string p) { int k = Array.IndexOf(part, p); if (k < 0) return new int[0]; var set = new HashSet<int>(mesh.GetTriangles(k)); var a = new int[set.Count]; set.CopyTo(a); return a; }
    }

    // recorded human motions, 20 pictures a second
    public class Move
    {
        public string name; public int frames, nb; public float fps; public string[] bone; public Vector3[] hip; short[] rot; public float Length => (frames - 1) / fps;
        static Dictionary<string, Move> all;
        public static Move Get(string n)
        {
            if (all == null)
            {
                all = new Dictionary<string, Move>(); foreach (var file in new[] { "Fighters/ft_moves", "Fighters/sd_moves" }) { var ta = Resources.Load<TextAsset>(file); if (!ta) continue;
                using (var r = new BinaryReader(new MemoryStream(ta.bytes)))
                {
                    int L = r.ReadByte(); r.ReadBytes(L); int c = r.ReadByte();
                    for (int k = 0; k < c; k++)
                    {
                        string S() { int q = r.ReadByte(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(q)); }
                        var m = new Move { name = S() }; m.frames = r.ReadUInt16(); m.fps = r.ReadSingle(); m.nb = r.ReadByte(); m.bone = new string[m.nb]; for (int i = 0; i < m.nb; i++) m.bone[i] = S();
                        m.hip = new Vector3[m.frames]; m.rot = new short[m.frames * m.nb * 4]; int o = 0; for (int f = 0; f < m.frames; f++) { m.hip[f] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); for (int i = 0; i < m.nb * 4; i++) m.rot[o++] = r.ReadInt16(); }
                        all[m.name] = m;
                    }
                }
                Resources.UnloadAsset(ta); }
            }
            return all.TryGetValue(n, out var mv) ? mv : null;
        }
        Quaternion At(int f, int b) { int o = (f * nb + b) * 4; return new Quaternion(rot[o] / 32767f, rot[o + 1] / 32767f, rot[o + 2] / 32767f, rot[o + 3] / 32767f); }
        // the pose at time t (loop: starts over, with the last moments blended into the first)
        public void Sample(float t, bool loop, Quaternion[] q, out Vector3 h)
        {
            float len = Length, blend = loop ? Mathf.Min(.5f, len * .25f) : 0; float span = Mathf.Max(.01f, len - blend); if (loop) t %= span; else t = Mathf.Min(t, len);
            One(t, q, out h, null, 0); if (loop && t < blend) { One(span + t, tmp, out var h2, null, 0); float k = 1 - t / blend; k = k * k * (3 - 2 * k); for (int i = 0; i < nb; i++) q[i] = Quaternion.Slerp(q[i], tmp[i], k); h = Vector3.Lerp(h, h2, k); }
        }
        // a loop made without a seam (the fight moves): u is the part of the round, 0..1, forwards or backwards
        public void Round(float u, Quaternion[] q, out Vector3 h) { u -= Mathf.Floor(u); One(u * Length, q, out h, null, 0); }
        static readonly Quaternion[] tmp = new Quaternion[64];
        void One(float t, Quaternion[] q, out Vector3 h, Quaternion[] unused, float u)
        {
            float x = Mathf.Clamp(t * fps, 0, frames - 1.001f); int f = (int)x; float k = x - f; for (int i = 0; i < nb; i++) q[i] = Quaternion.Lerp(At(f, i), At(f + 1, i), k); h = Vector3.Lerp(hip[f], hip[f + 1], k);
        }
    }
}
