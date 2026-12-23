// Where bullets stop and looks end: every surface of the street exactly as it is drawn, in a tree of boxes (tools/street/shell.py).
// Numbers are kept small (16 bits); the ray is turned into their space once, so nothing has to be turned back while searching.
using System;
using UnityEngine;

namespace TorchTag
{
    public class SdShell
    {
        ushort[] tri, box; int[] first; byte[] count, mat; Vector3 lo, step; readonly int[] wait = new int[96]; readonly float[] at = new float[96]; public int Triangles => mat.Length;
        public static SdShell Read(byte[] b)
        {
            if (b.Length < 36 || b[0] != 'S' || b[1] != 'D' || b[2] != 'B' || b[3] != '1') throw new Exception("bullet file"); int o = 4; float F() { float v = BitConverter.ToSingle(b, o); o += 4; return v; } var s = new SdShell { lo = new Vector3(F(), F(), F()), step = new Vector3(F(), F(), F()) }; int n = BitConverter.ToInt32(b, o), m = BitConverter.ToInt32(b, o + 4); o += 8;
            s.tri = new ushort[n * 9]; Buffer.BlockCopy(b, o, s.tri, 0, n * 18); o += n * 18; s.box = new ushort[m * 6]; Buffer.BlockCopy(b, o, s.box, 0, m * 12); o += m * 12; s.first = new int[m]; Buffer.BlockCopy(b, o, s.first, 0, m * 4); o += m * 4; s.count = new byte[m]; Buffer.BlockCopy(b, o, s.count, 0, m); o += m; s.mat = new byte[n]; Buffer.BlockCopy(b, o, s.mat, 0, n); return s;
        }
        // when the ray enters box i (or 1e9)
        float Enter(int i, float ox, float oy, float oz, float ix, float iy, float iz, float far)
        {
            i *= 6; var q = box; float a = (q[i] - ox) * ix, b = (q[i + 3] - ox) * ix, t0 = a < b ? a : b, t1 = a < b ? b : a; a = (q[i + 1] - oy) * iy; b = (q[i + 4] - oy) * iy; float u = a < b ? a : b, v = a < b ? b : a; if (u > t0) t0 = u; if (v < t1) t1 = v; a = (q[i + 2] - oz) * iz; b = (q[i + 5] - oz) * iz; u = a < b ? a : b; v = a < b ? b : a; if (u > t0) t0 = u; if (v < t1) t1 = v; return t1 < 0 || t0 > t1 || t0 >= far ? 1e9f : t0;
        }
        public bool Ray(Vector3 o, Vector3 d, float far, out float t, out Vector3 n, out int m)
        {
            float ox = (o.x - lo.x) / step.x, oy = (o.y - lo.y) / step.y, oz = (o.z - lo.z) / step.z, dx = d.x / step.x, dy = d.y / step.y, dz = d.z / step.z; if (dx > -1e-3f && dx < 1e-3f) dx = 1e-3f; if (dy > -1e-3f && dy < 1e-3f) dy = 1e-3f; if (dz > -1e-3f && dz < 1e-3f) dz = 1e-3f; float ix = 1 / dx, iy = 1 / dy, iz = 1 / dz; t = far; int hit = -1, sp = 0, i = 0; var w = wait; var q = tri; if (Enter(0, ox, oy, oz, ix, iy, iz, t) >= 1e9f) { n = -d; m = 0; return false; }
            while (true)
            {
                int c = count[i]; if (c > 0)
                {
                    for (int k = first[i], e = k + c; k < e; k++)
                    {
                        int j = k * 9; float ax = q[j], ay = q[j + 1], az = q[j + 2], e1x = q[j + 3] - ax, e1y = q[j + 4] - ay, e1z = q[j + 5] - az, e2x = q[j + 6] - ax, e2y = q[j + 7] - ay, e2z = q[j + 8] - az, px = dy * e2z - dz * e2y, py = dz * e2x - dx * e2z, pz = dx * e2y - dy * e2x, det = e1x * px + e1y * py + e1z * pz; if (det > -1e-3f && det < 1e-3f) continue; float inv = 1 / det, sx = ox - ax, sy = oy - ay, sz = oz - az, u = (sx * px + sy * py + sz * pz) * inv; if (u < -1e-5f || u > 1.00001f) continue;
                        float rx = sy * e1z - sz * e1y, ry = sz * e1x - sx * e1z, rz = sx * e1y - sy * e1x, v = (dx * rx + dy * ry + dz * rz) * inv; if (v < -1e-5f || u + v > 1.00001f) continue; float h = (e2x * rx + e2y * ry + e2z * rz) * inv; if (h > .001f && h < t) { t = h; hit = k; }
                    }
                }
                else
                {
                    int l = i + 1, r = first[i]; float a = Enter(l, ox, oy, oz, ix, iy, iz, t), b = Enter(r, ox, oy, oz, ix, iy, iz, t); if (a > b) { int x = l; l = r; r = x; float y = a; a = b; b = y; } if (a < 1e9f) { if (b < 1e9f) { w[sp] = r; at[sp++] = b; } i = l; continue; }
                }
                do { if (sp == 0) { i = -1; break; } i = w[--sp]; } while (at[sp] >= t); if (i < 0) break;
            }
            if (hit < 0) { n = -d; m = 0; t = far; return false; } { int j = hit * 9; var a = new Vector3((q[j + 3] - q[j]) * step.x, (q[j + 4] - q[j + 1]) * step.y, (q[j + 5] - q[j + 2]) * step.z); var b = new Vector3((q[j + 6] - q[j]) * step.x, (q[j + 7] - q[j + 1]) * step.y, (q[j + 8] - q[j + 2]) * step.z); n = Vector3.Cross(a, b).normalized; if (Vector3.Dot(n, d) > 0) n = -n; } m = mat[hit]; return true;
        }
    }
}
