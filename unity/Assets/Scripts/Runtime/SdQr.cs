// A square that any phone camera can read (QR code, byte mode, error correction M, sizes 1 to 9). Plain C#, tried out by tools/doors/Share.cs.
using System;
using System.Text;

namespace TorchTag
{
    public static class SdQr
    {
        static readonly int[] Total = { 26, 44, 70, 100, 134, 172, 196, 242, 292 }, Ecc = { 10, 16, 26, 18, 24, 16, 18, 22, 22 }, Blocks = { 1, 1, 1, 2, 2, 4, 4, 4, 5 };
        static readonly int[][] Align = { new int[0], new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 }, new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 } };
        static int Mul(int a, int b) { int z = 0; for (int i = 7; i >= 0; i--) { z = (z << 1) ^ ((z >> 7) * 0x11D); z ^= ((b >> i) & 1) * a; } return z & 255; }
        static byte[] Rest(byte[] d, int from, int n, int deg) { var g = new int[deg]; g[deg - 1] = 1; int r = 1; for (int i = 0; i < deg; i++) { for (int j = 0; j < deg; j++) { g[j] = Mul(g[j], r); if (j + 1 < deg) g[j] ^= g[j + 1]; } r = Mul(r, 2); } var e = new int[deg]; for (int i = 0; i < n; i++) { int f = d[from + i] ^ e[0]; Array.Copy(e, 1, e, 0, deg - 1); e[deg - 1] = 0; for (int j = 0; j < deg; j++) e[j] ^= Mul(g[j], f); } var b = new byte[deg]; for (int i = 0; i < deg; i++) b[i] = (byte)e[i]; return b; }

        // true: dark. The free edge around it (four fields) is not included
        public static bool[,] Make(string text)
        {
            var t = Encoding.UTF8.GetBytes(text); int v = 0; while (v < 9 && (Total[v] - Ecc[v] * Blocks[v]) * 8 < 12 + t.Length * 8) v++; if (v == 9) throw new ArgumentException("too long"); int data = Total[v] - Ecc[v] * Blocks[v]; var cw = new byte[data]; int bit = 0; void Put(int val, int n) { for (int i = n - 1; i >= 0; i--, bit++) if ((val >> i & 1) != 0) cw[bit >> 3] |= (byte)(128 >> (bit & 7)); }
            Put(4, 4); Put(t.Length, 8); foreach (var b in t) Put(b, 8); Put(0, Math.Min(4, data * 8 - bit)); bit = (bit + 7) / 8 * 8; for (int p = 0xEC; bit < data * 8; p ^= 0xEC ^ 0x11) Put(p, 8);
            // blocks, their check bytes, woven into each other
            int nb = Blocks[v], sh = data / nb, lng = data % nb; var all = new byte[Total[v]]; int o = 0; var st = new int[nb]; var ln = new int[nb]; var ec = new byte[nb][]; for (int i = 0, at = 0; i < nb; i++) { st[i] = at; ln[i] = sh + (i >= nb - lng ? 1 : 0); ec[i] = Rest(cw, at, ln[i], Ecc[v]); at += ln[i]; } for (int i = 0; i <= sh; i++) for (int k = 0; k < nb; k++) if (i < ln[k]) all[o++] = cw[st[k] + i]; for (int i = 0; i < Ecc[v]; i++) for (int k = 0; k < nb; k++) all[o++] = ec[k][i];
            int S = 21 + v * 4; var m = new bool[S, S]; var fix = new bool[S, S]; void F(int x, int y, bool on) { if (x < 0 || y < 0 || x >= S || y >= S) return; m[x, y] = on; fix[x, y] = true; }
            for (int i = 0; i < S; i++) { F(6, i, i % 2 == 0); F(i, 6, i % 2 == 0); } foreach (var c in new[] { new[] { 3, 3 }, new[] { S - 4, 3 }, new[] { 3, S - 4 } }) for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) { int d = Math.Max(Math.Abs(x), Math.Abs(y)); F(c[0] + x, c[1] + y, d != 2 && d != 4); }
            var al = Align[v]; for (int i = 0; i < al.Length; i++) for (int j = 0; j < al.Length; j++) { if (i == 0 && j == 0 || i == 0 && j == al.Length - 1 || i == al.Length - 1 && j == 0) continue; for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) F(al[i] + x, al[j] + y, Math.Max(Math.Abs(x), Math.Abs(y)) != 1); }
            void Form(int mask) { int d = 0 << 3 | mask, r = d; for (int i = 0; i < 10; i++) r = (r << 1) ^ ((r >> 9) * 0x537); int q = (d << 10 | r) ^ 0x5412; bool B(int i) => (q >> i & 1) != 0; for (int i = 0; i <= 5; i++) F(8, i, B(i)); F(8, 7, B(6)); F(8, 8, B(7)); F(7, 8, B(8)); for (int i = 9; i < 15; i++) F(14 - i, 8, B(i)); for (int i = 0; i < 8; i++) F(S - 1 - i, 8, B(i)); for (int i = 8; i < 15; i++) F(8, S - 15 + i, B(i)); F(8, S - 8, true); }
            Form(0); if (v >= 6) { int r = v + 1; for (int i = 0; i < 12; i++) r = (r << 1) ^ ((r >> 11) * 0x1F25); int q = (v + 1) << 12 | r; for (int i = 0; i < 18; i++) { bool b = (q >> i & 1) != 0; int a = S - 11 + i % 3, c = i / 3; F(a, c, b); F(c, a, b); } }
            int k0 = 0; for (int right = S - 1; right >= 1; right -= 2) { if (right == 6) right = 5; for (int vert = 0; vert < S; vert++) for (int j = 0; j < 2; j++) { int x = right - j; bool up = ((right + 1) & 2) == 0; int y = up ? S - 1 - vert : vert; if (!fix[x, y] && k0 < all.Length * 8) { m[x, y] = (all[k0 >> 3] >> (7 - (k0 & 7)) & 1) != 0; k0++; } } }
            // the mask that gives the calmest picture
            bool Mask(int k, int x, int y) => k == 0 ? (x + y) % 2 == 0 : k == 1 ? y % 2 == 0 : k == 2 ? x % 3 == 0 : k == 3 ? (x + y) % 3 == 0 : k == 4 ? (x / 3 + y / 2) % 2 == 0 : k == 5 ? x * y % 2 + x * y % 3 == 0 : k == 6 ? (x * y % 2 + x * y % 3) % 2 == 0 : ((x + y) % 2 + x * y % 3) % 2 == 0; void Turn(int k) { for (int y = 0; y < S; y++) for (int x = 0; x < S; x++) if (!fix[x, y] && Mask(k, x, y)) m[x, y] = !m[x, y]; }
            int best = 0, bp = int.MaxValue; for (int k = 0; k < 8; k++) { Turn(k); Form(k); int p = 0, dark = 0; for (int dir = 0; dir < 2; dir++) for (int a = 0; a < S; a++) { int run = 0; bool c = false; for (int b = 0; b < S; b++) { bool q = dir == 0 ? m[b, a] : m[a, b]; if (b == 0 || q != c) { c = q; run = 1; } else { run++; if (run == 5) p += 3; else if (run > 5) p++; } if (dir == 0 && q) dark++; } } for (int y = 0; y < S - 1; y++) for (int x = 0; x < S - 1; x++) if (m[x, y] == m[x + 1, y] && m[x, y] == m[x, y + 1] && m[x, y] == m[x + 1, y + 1]) p += 3; p += Math.Abs(dark * 20 - S * S * 10) / (S * S) * 10; if (p < bp) { bp = p; best = k; } Turn(k); }
            Turn(best); Form(best); return m;
        }
    }
}
