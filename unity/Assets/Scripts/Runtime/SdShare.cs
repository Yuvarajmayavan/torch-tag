// The game goes from phone to phone without internet. This phone becomes a small web page in its own hotspot or Wi-Fi: the friend reads the
// square with his camera, taps DOWNLOAD and installs. Or Android's own sharing (Quick Share, Bluetooth, WhatsApp) takes the app's file.
// The file is the one this app was installed from, unchanged, so it is signed and later updates fit.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace TorchTag
{
    public class SdShare : IDisposable
    {
        public const int Port = 47781; TcpListener l; volatile bool running = true; readonly string file, version; readonly long size; long sent; int busy, done; public string Error; public int Busy => busy; public int Done => done; public float Part => size > 0 ? Math.Min(1, Interlocked.Read(ref sent) / (float)size) : 0; public int PortNow { get; private set; } public long Size => size;
        public SdShare(string apk, string version, int port = Port) { file = apk; this.version = version; try { size = new FileInfo(apk).Length; l = new TcpListener(IPAddress.Any, port); l.Start(); PortNow = ((IPEndPoint)l.LocalEndpoint).Port; new Thread(Listen) { IsBackground = true, Name = "wd-share" }.Start(); } catch (Exception e) { Error = e.Message; } }
        void Listen() { while (running) { TcpClient c; try { c = l.AcceptTcpClient(); } catch { if (!running) return; Thread.Sleep(50); continue; } new Thread(() => { try { using (c) { c.NoDelay = true; c.SendTimeout = 30000; c.ReceiveTimeout = 10000; Serve(c.GetStream()); } } catch { } }) { IsBackground = true, Name = "wd-send" }.Start(); } }
        static string Ask(Stream s) { var b = new byte[4096]; int n = 0; while (n < b.Length) { int r = s.Read(b, n, b.Length - n); if (r <= 0) break; n += r; for (int i = Math.Max(3, n - r); i < n; i++) if (b[i] == 10 && b[i - 1] == 13 && b[i - 2] == 10 && b[i - 3] == 13) return Encoding.ASCII.GetString(b, 0, n); } return Encoding.ASCII.GetString(b, 0, n); }
        void Serve(Stream s)
        {
            string q = Ask(s); var first = q.Split('\n')[0].Split(' '); if (first.Length < 2) return; bool head = first[0] == "HEAD"; string path = first[1]; void Say(string code, string type, byte[] body) { var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + code + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"); s.Write(h, 0, h.Length); if (!head) s.Write(body, 0, body.Length); s.Flush(); }
            if (path.StartsWith("/WARDOOR")) { Give(s, q, head); return; } if (path == "/" || path.StartsWith("/?") || path == "/index.html") { Say("200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page())); return; } Say("404 Not Found", "text/plain", Encoding.ASCII.GetBytes("not here"));
        }
        void Give(Stream s, string q, bool head)
        {
            // a download that broke off goes on where it stopped
            long from = 0, to = size - 1; bool part = false; int i = q.IndexOf("Range: bytes=", StringComparison.OrdinalIgnoreCase); if (i >= 0) { var r = q.Substring(i + 13).Split('\r', '\n')[0].Split('-'); if (r.Length == 2 && long.TryParse(r[0], out long a) && a < size) { from = a; part = true; if (long.TryParse(r[1], out long b) && b >= a) to = Math.Min(b, size - 1); } }
            long left = to - from + 1; var h = Encoding.ASCII.GetBytes("HTTP/1.1 " + (part ? "206 Partial Content" : "200 OK") + "\r\nContent-Type: application/vnd.android.package-archive\r\nContent-Disposition: attachment; filename=\"WARDOOR-" + version + ".apk\"\r\nAccept-Ranges: bytes\r\nContent-Length: " + left + (part ? "\r\nContent-Range: bytes " + from + "-" + to + "/" + size : "") + "\r\nConnection: close\r\n\r\n"); s.Write(h, 0, h.Length); if (head) return;
            if (Interlocked.Increment(ref busy) == 1) Interlocked.Exchange(ref sent, from); try { using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 17)) { f.Position = from; var b = new byte[1 << 17]; long at = from; while (left > 0 && running) { int n = f.Read(b, 0, (int)Math.Min(b.Length, left)); if (n <= 0) break; s.Write(b, 0, n); left -= n; at += n; if (at > Interlocked.Read(ref sent)) Interlocked.Exchange(ref sent, at); } s.Flush(); if (left == 0 && to == size - 1) Interlocked.Increment(ref done); } } finally { Interlocked.Decrement(ref busy); }
        }
        string Page() => "<!doctype html><html lang=en><meta charset=utf-8><meta name=viewport content='width=device-width,initial-scale=1'><title>WARDOOR</title><style>body{margin:0;font:18px/1.5 system-ui,sans-serif;background:#0b0714;color:#fff;text-align:center;padding:9vh 22px 40px}h1{font-size:52px;letter-spacing:2px;margin:0}p{color:#cfc8dd;margin:8px auto 0;max-width:26em}a{display:inline-block;margin:34px 0 26px;padding:20px 44px;border-radius:14px;background:linear-gradient(90deg,#ffb033,#ff4d6b);color:#160a10;font-weight:800;font-size:24px;text-decoration:none}ol{text-align:left;max-width:22em;margin:0 auto;padding-left:1.4em;color:#eee}li{margin:10px 0}</style><h1>WARDOOR</h1><p>Seven doors. One street in Chennai. Up to eight phones, no internet needed.</p><a href=/WARDOOR.apk download>DOWNLOAD &nbsp;" + (size / 1000000) + " MB</a><ol><li>Tap DOWNLOAD. If your browser warns you, choose <b>Keep</b> or <b>Download anyway</b>.</li><li>Open the file. Android asks once if this browser may install apps: allow it.</li><li>Tap <b>Install</b>, open WARDOOR and play.</li></ol><p style='margin-top:28px;font-size:15px'>Version " + version + ". For Android phones.</p></html>";
        public void Dispose() { running = false; try { l?.Stop(); } catch { } }
    }
}
