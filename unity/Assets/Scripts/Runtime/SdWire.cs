// SEVEN DOORS between phones: how the state of the street is packed into few bytes. Plain C#, so it can be tried out without phones
// (tools/doors/Net.cs plays whole matches of eight players over a bad network).
using System;
using System.Text;
using UnityEngine;

namespace TorchTag
{
    // writes and reads small numbers in a buffer that is used again and again
    public class SdPack
    {
        public byte[] b; public int n, end; public bool Bad; public SdPack(int size = 1400) { b = new byte[size]; } public SdPack(byte[] data, int len) { b = data; end = len; }
        public SdPack Clear() { n = 0; return this; } void Room(int k) { if (n + k > b.Length) Array.Resize(ref b, Math.Max(b.Length * 2, n + k)); }
        public void U8(int v) { Room(1); b[n++] = (byte)v; } public void I8(int v) { U8((byte)(sbyte)Math.Max(-128, Math.Min(127, v))); } public void U16(int v) { Room(2); b[n++] = (byte)v; b[n++] = (byte)(v >> 8); } public void U32(uint v) { Room(4); b[n++] = (byte)v; b[n++] = (byte)(v >> 8); b[n++] = (byte)(v >> 16); b[n++] = (byte)(v >> 24); }
        public void U64(ulong v) { U32((uint)v); U32((uint)(v >> 32)); } public void Unit(float v, float lo, float hi, int max) { v = (v - lo) / (hi - lo); int i = float.IsNaN(v) ? 0 : (int)(Mathf.Clamp01(v) * max + .5f); if (max > 255) U16(i); else U8(i); }
        public void Str(string s) { var q = Encoding.UTF8.GetBytes(s ?? ""); int l = Math.Min(255, q.Length); U8(l); Room(l); Buffer.BlockCopy(q, 0, b, n, l); n += l; }
        // a place in the street: half a millimetre; an angle; a direction
        public void At(Vector3 p) { Unit(p.x, -42, 42, 65535); Unit(p.y, -2, 12, 65535); Unit(p.z, -26, 26, 65535); } public void Yaw(float a) => Unit(Mathf.Repeat(a, 360), 0, 360, 65535); public void Dir(Vector3 d) { I8((int)(d.x * 126)); I8((int)(d.y * 126)); I8((int)(d.z * 126)); }

        bool Has(int k) { if (n + k <= end) return true; Bad = true; n = end; return false; }
        public int U8() => Has(1) ? b[n++] : 0; public int I8() => (sbyte)U8(); public int U16() { if (!Has(2)) return 0; int v = b[n] | b[n + 1] << 8; n += 2; return v; } public uint U32() { if (!Has(4)) return 0; uint v = (uint)(b[n] | b[n + 1] << 8 | b[n + 2] << 16 | b[n + 3] << 24); n += 4; return v; } public ulong U64() { ulong a = U32(); return a | (ulong)U32() << 32; }
        public float Unit(float lo, float hi, int max) => lo + (hi - lo) * ((max > 255 ? U16() : U8()) / (float)max); public string Str() { int l = U8(); if (!Has(l)) return ""; var s = Encoding.UTF8.GetString(b, n, l); n += l; return s; }
        public Vector3 At() { float x = Unit(-42, 42, 65535), y = Unit(-2, 12, 65535), z = Unit(-26, 26, 65535); return new Vector3(x, y, z); } public float Yaw() => Unit(0, 360, 65535); public Vector3 Dir() { int x = I8(), y = I8(), z = I8(); var d = new Vector3(x, y, z); float l = d.magnitude; return l < 1 ? Vector3.up : d * (1 / l); }
    }

    // one phone's way to the others: the host talks with everybody, everybody else only with the host. "sure" messages arrive, and in their
    // order; the others are thrown away when they get lost, because the next one is newer anyway
    public abstract class SdLink : IDisposable
    {
        public struct Got { public int from; public byte[] data; public int len; }
        public readonly System.Collections.Concurrent.ConcurrentQueue<Got> In = new System.Collections.Concurrent.ConcurrentQueue<Got>(); public readonly System.Collections.Concurrent.ConcurrentQueue<int> Gone = new System.Collections.Concurrent.ConcurrentQueue<int>();
        public bool Hosting; public volatile bool Up, Lost; public volatile string Error; public string Code = "";
        public virtual float Every => .033f;      // seconds between two messages about where everybody is
        public abstract void Send(int to, byte[] b, int len, bool sure);        // host: to whom (-1 all). Others: always the host
        public virtual void Pump() { } public virtual void Close(int who) { } public virtual void Again() { } public virtual bool Open { get; set; } = true; public virtual bool Refused => false;       // Refused: somebody has said no, trying again would not help
        public abstract void Dispose();
    }

    public static class SdProto
    {
        public const byte Version = 4;       // 2: the leader chooses FPP only. 3: the leader chooses the map, and places reach further. 4: bombs, and leaning out
        public const byte Hello = 1, Welcome = 2, Seats = 3, Seat = 4, Start = 5, Events = 6, Hit = 7, Act = 8, Bye = 9, Lobby = 10, No = 11, Throw = 12, Me = 20, Snap = 21, Ping = 22, Pong = 23;
        public const byte ActLie = 1, ActRise = 2, ActAsk = 3;
        static readonly int[] doubled = new int[1];

        /* ---------- what happened (sure, in order) ---------- */
        // the speed of a bomb put into the room that a place has (two metres down to twelve up)
        public static Vector3 Small(Vector3 v) => new Vector3(v.x, v.y * .25f + 5, v.z); public static Vector3 Big(Vector3 v) => new Vector3(v.x, (v.y - 5) * 4, v.z);
        public static void Put(SdPack w, SdEvent e) { bool p = e.p != Vector3.zero, q = e.q != Vector3.zero; w.U8((int)e.k); w.U8((p ? 1 : 0) | (q ? 2 : 0) | (e.s != null ? 4 : 0) | (e.f != 0 ? 8 : 0)); w.U16((ushort)(short)e.a); w.I8(e.b); w.I8(e.c); if (e.f != 0) w.U16((ushort)(short)Mathf.Clamp(Mathf.RoundToInt(e.f * 50), -32000, 32000)); if (p) w.At(e.p); if (q) { if (e.k == SdEv.Shot) w.Dir(e.q); else w.At(e.k == SdEv.Toss ? Small(e.q) : e.q); } if (e.s != null) w.Str(e.s); }
        public static SdEvent Event(SdPack r) { var e = new SdEvent { k = (SdEv)r.U8() }; int f = r.U8(); e.a = (short)r.U16(); e.b = r.I8(); e.c = r.I8(); if ((f & 8) != 0) e.f = (short)r.U16() / 50f; if ((f & 1) != 0) e.p = r.At(); if ((f & 2) != 0) { e.q = e.k == SdEv.Shot ? r.Dir() : r.At(); if (e.k == SdEv.Toss) e.q = Big(e.q); } if ((f & 4) != 0) e.s = r.Str(); return e; }

        /* ---------- where somebody is and what he does: 18 bytes ---------- */
        public static void Put(SdPack w, SdMan m, int gun) { w.U8((m.alive ? 1 : 0) | (m.lying ? 2 : 0) | (m.air ? 4 : 0) | (m.crouch ? 8 : 0) | (m.sprint ? 16 : 0) | (m.ads ? 32 : 0) | (m.gold ? 64 : 0) | (m.slide > 0 ? 128 : 0)); w.At(m.p); w.Yaw(m.yaw); w.Unit(m.pitch, -90, 90, 255); w.Unit(m.vel.x, -9, 9, 255); w.Unit(m.vel.z, -9, 9, 255); w.Unit(m.hp, 0, 130, 255); w.U8(Mathf.Min(7, m.keys) | (m.reload > 0 ? 8 : 0) | (m.safe > 0 ? 16 : 0) | (m.shown > 0 ? 32 : 0) | (m.away ? 64 : 0)); w.U8(gun); w.U8(m.life & 255); w.Unit(Mathf.Max(0, m.back), 0, 8, 255); w.U8((m.leanTo < -.5f ? 1 : m.leanTo > .5f ? 2 : 0) | Mathf.Min(3, m.bombs) << 2 | (m.hold ? 16 : 0) | (m.ammo <= 0 && m.reload > 0 ? 32 : 0)); }
        public struct Man { public bool alive, lying, air, crouch, sprint, ads, gold, slide, reload, safe, shown, away; public Vector3 p, vel; public float yaw, pitch, hp, back; public int keys, gun, life, lean, bombs; public bool hold, empty; }
        public static Man Read(SdPack r) { var m = new Man(); int f = r.U8(); m.alive = (f & 1) != 0; m.lying = (f & 2) != 0; m.air = (f & 4) != 0; m.crouch = (f & 8) != 0; m.sprint = (f & 16) != 0; m.ads = (f & 32) != 0; m.gold = (f & 64) != 0; m.slide = (f & 128) != 0; m.p = r.At(); m.yaw = r.Yaw(); m.pitch = r.Unit(-90, 90, 255); m.vel = new Vector3(r.Unit(-9, 9, 255), 0, r.Unit(-9, 9, 255)); if (m.vel.sqrMagnitude < .02f) m.vel = Vector3.zero; m.hp = r.Unit(0, 130, 255); f = r.U8(); m.keys = f & 7; m.reload = (f & 8) != 0; m.safe = (f & 16) != 0; m.shown = (f & 32) != 0; m.away = (f & 64) != 0; m.gun = r.U8(); m.life = r.U8(); m.back = r.Unit(0, 8, 255); f = r.U8(); m.lean = (f & 3) == 1 ? -1 : (f & 3) == 2 ? 1 : 0; m.bombs = f >> 2 & 3; m.hold = (f & 16) != 0; m.empty = (f & 32) != 0; return m; }
    }
}
