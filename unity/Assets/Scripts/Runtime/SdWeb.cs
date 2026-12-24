// SEVEN DOORS online, the way web pages travel. Some office and college networks let nothing else through; there the same messages go over a
// secure web socket (port 443). It is the web socket of .NET itself, so nothing has to be added to Photon's kit for it. Used by SdCloud when
// the fast way gets no answer.
#if WARDOOR_PHOTON
using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Photon.Client;

namespace TorchTag
{
    [UnityEngine.Scripting.Preserve]
    public class SdWeb : PhotonSocket, IDisposable
    {
        readonly ConcurrentQueue<byte[]> mail = new ConcurrentQueue<byte[]>(); readonly SemaphoreSlim ring = new SemaphoreSlim(0); readonly CancellationTokenSource stop = new CancellationTokenSource(); ClientWebSocket line; int ended;
        [UnityEngine.Scripting.Preserve] public SdWeb(PeerBase peer) : base(peer) { PollReceive = false; }

        public override bool Connect()
        {
            State = PhotonSocketState.Connecting; string a = ConnectAddress; if (!a.Contains("IPv6")) a += "&IPv6";       // (so the server names the next one by its name, which its certificate needs)
            try { var u = new Uri(a.Replace("//?", "/?")); Task.Run(() => Run(u)); return true; } catch (Exception e) { EnqueueDebugReturn(LogLevel.Error, "web socket: " + e.Message); return false; }
        }

        async Task Run(Uri u)
        {
            try { line = new ClientWebSocket(); line.Options.AddSubProtocol(string.IsNullOrEmpty(SerializationProtocol) ? "GpBinaryV16" : SerializationProtocol); line.Options.KeepAliveInterval = TimeSpan.FromSeconds(15); await line.ConnectAsync(u, stop.Token).ConfigureAwait(false); }
            catch (Exception e) { if (State == PhotonSocketState.Connecting) { EnqueueDebugReturn(LogLevel.Info, "web socket: " + e.Message); HandleException(StatusCode.ExceptionOnConnect); } End(); return; }
            if (State != PhotonSocketState.Connecting) { End(); return; } State = PhotonSocketState.Connected; var post = Post();
            var b = new byte[8192]; int n = 0;
            try
            {
                while (!stop.IsCancellationRequested)
                {
                    var r = await line.ReceiveAsync(new ArraySegment<byte>(b, n, b.Length - n), stop.Token).ConfigureAwait(false); if (r.MessageType == WebSocketMessageType.Close) break; n += r.Count; if (!r.EndOfMessage) { if (n == b.Length) Array.Resize(ref b, n * 2); continue; }
                    if (State == PhotonSocketState.Connected) HandleReceivedDatagram(b, n, true); n = 0;
                }
                if (State == PhotonSocketState.Connected) HandleException(StatusCode.DisconnectByServerReasonUnknown);
            }
            catch (Exception e) { if (State == PhotonSocketState.Connected) { EnqueueDebugReturn(LogLevel.Info, "web socket: " + e.Message); HandleException(StatusCode.ExceptionOnReceive); } }
            End();
        }

        // one message after the other: a web socket takes only one at a time. An empty one says that this was the last
        async Task Post()
        {
            try
            {
                while (true)
                {
                    await ring.WaitAsync(stop.Token).ConfigureAwait(false); if (!mail.TryDequeue(out var m)) continue; if (m == null) { using (var t = new CancellationTokenSource(1000)) await line.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", t.Token).ConfigureAwait(false); End(); return; }
                    await line.SendAsync(new ArraySegment<byte>(m), WebSocketMessageType.Binary, true, stop.Token).ConfigureAwait(false);
                }
            }
            catch (Exception e) { if (State == PhotonSocketState.Connected) { EnqueueDebugReturn(LogLevel.Info, "web socket: " + e.Message); HandleException(StatusCode.SendError); } End(); }
        }

        public override PhotonSocketError Send(byte[] data, int length) { if (State != PhotonSocketState.Connected) return PhotonSocketError.Skipped; var m = new byte[length]; Buffer.BlockCopy(data, 0, m, 0, length); mail.Enqueue(m); ring.Release(); return PhotonSocketError.Success; }
        public override PhotonSocketError Receive(out byte[] data) { data = null; return PhotonSocketError.NoData; }
        public override bool Disconnect()
        {
            bool open = State == PhotonSocketState.Connected; State = PhotonSocketState.Disconnecting; if (open) { mail.Enqueue(null); ring.Release(); } else End(); State = PhotonSocketState.Disconnected; return true;
        }
        void End() { if (Interlocked.Exchange(ref ended, 1) != 0) return; try { stop.Cancel(); } catch { } try { line?.Dispose(); } catch { } }
        public void Dispose() { State = PhotonSocketState.Disconnecting; End(); State = PhotonSocketState.Disconnected; }
    }
}
#endif
