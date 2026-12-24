// SEVEN DOORS over the internet: the same messages as on a hotspot, carried by Photon Realtime (servers in Chennai). Nobody has to open
// anything in his router; friends need only the number of the room. Photon's kit and the app's number there are not part of this public
// project: the build puts them in (.github/workflows/unity-android.yml), and without them this file is empty and the game has no online page.
#if WARDOOR_PHOTON
using System;
using System.Collections.Generic;
using Photon.Client;
using Photon.Realtime;
using UnityEngine;

namespace TorchTag
{
    public class SdCloud : SdLink, IConnectionCallbacks, IMatchmakingCallbacks, IInRoomCallbacks, IOnEventCallback
    {
        const byte Talk = 1, Lead = 2; public static string Region = "in"; public static ConnectionProtocol Way = ConnectionProtocol.Udp; public static bool OldPorts, Loud;       // for the check: other ways to the servers, and their words
        // some office and college networks let nothing but web pages through. There the same messages travel the way a web page does (port 443): found out by trying, and remembered for a while
        static double webUntil; double pumpAt, gap; bool met, other; readonly ConnectionProtocol wish = Way; public bool Web => c != null && c.RealtimePeer != null && c.RealtimePeer.TransportProtocol == ConnectionProtocol.WebSocketSecure; const int Patience = 10000;
        RealtimeClient c; string room; int host = -1; bool leaving, made; int tries; readonly int[] one = new int[1]; double upAt; public int Trip => c != null && c.RealtimePeer != null ? c.RealtimePeer.RoundTripTime : 0; public string State => c != null ? c.State.ToString() : "none"; public string Where => c != null ? c.CurrentRegion : "";
        // at most 500 messages a second may go through one room, so places are told 15 times a second instead of 30
        public override float Every => .066f;
        static readonly System.Random rnd = new System.Random(); static string Number() => rnd.Next(100000, 1000000).ToString();
        // a new room: its number is told as soon as the server has taken it
        public static SdCloud Make() { var n = new SdCloud { Hosting = true, room = Number() }; n.Connect(); return n; }
        public static SdCloud Join(string number) { var n = new SdCloud { room = number, Code = number }; n.Connect(); return n; }

        void Connect()
        {
            Lost = false; Up = false; host = -1; leaving = met = other = false; var way = wish == ConnectionProtocol.Udp && Now < webUntil ? ConnectionProtocol.WebSocketSecure : wish; c = new RealtimeClient(way); c.RealtimePeer.DisconnectTimeout = way == ConnectionProtocol.Udp ? 6000 : Patience; c.RealtimePeer.SocketImplementationConfig[ConnectionProtocol.WebSocketSecure] = typeof(SdWeb);
            if (OldPorts) c.ProtocolPorts.SetOldDefaults(); if (Loud) { c.LogLevel = LogLevel.Info; c.RealtimePeer.LogLevel = LogLevel.Info; } c.AddCallbackTarget(this); var s = new AppSettings { AppIdRealtime = SdCloudKey.Id, AppVersion = "street" + SdProto.Version, UseNameServer = true, FixedRegion = Region, AuthMode = AuthModeOption.Auth, Protocol = way, EnableProtocolFallback = false }; if (!c.ConnectUsingSettings(s)) { Error = "NO INTERNET"; Lost = true; }
        }
        RoomOptions Options() => new RoomOptions { MaxPlayers = 8, IsVisible = false, IsOpen = true, PlayerTtl = 0, EmptyRoomTtl = 60000, PublishUserId = false };
        public void OnConnectedToMaster()
        {
            if (leaving) return; met = true; c.RealtimePeer.DisconnectTimeout = Patience; if (Web && wish == ConnectionProtocol.Udp) webUntil = Now + 1200; var a = new EnterRoomArgs { RoomName = "sd" + room, RoomOptions = Options() }; if (Hosting) { if (made) c.OpJoinOrCreateRoom(a); else c.OpCreateRoom(a); } else c.OpJoinRoom(new EnterRoomArgs { RoomName = "sd" + room });
        }
        public void OnCreateRoomFailed(short code, string message) { if (++tries < 6) { room = Number(); c.OpCreateRoom(new EnterRoomArgs { RoomName = "sd" + room, RoomOptions = Options() }); } else { Error = message; Lost = true; } }
        public void OnJoinRoomFailed(short code, string message) { Error = code == ErrorCode.GameDoesNotExist ? "THERE IS NO ROOM WITH THIS NUMBER" : code == ErrorCode.GameFull ? "THE ROOM IS FULL. EIGHT CAN PLAY." : "THE ROOM DID NOT OPEN (" + message + ")"; no = true; Lost = true; }
        bool no; public override bool Refused => no;
        public void OnJoinedRoom() { Code = room; tries = 0; if (Hosting) { made = true; Up = true; Tell(null); } else host = -1; upAt = Now; }
        // whoever leads tells it to everybody who comes in: after a lost connection he has another number at the server
        void Tell(Player p) { if (p != null) one[0] = p.ActorNumber; c.OpRaiseEvent(Lead, null, new RaiseEventArgs { TargetActors = p != null ? new[] { p.ActorNumber } : null, Receivers = ReceiverGroup.Others }, SendOptions.SendReliable); }
        public void OnPlayerEnteredRoom(Player p) { if (Hosting) Tell(p); } public void OnPlayerLeftRoom(Player p) { if (Hosting) Gone.Enqueue(p.ActorNumber); else if (p.ActorNumber == host) { host = -1; Up = false; Lost = true; Error = "THE LEADER IS GONE"; } }
        public void OnEvent(EventData e)
        {
            if (e.Code == Lead) { if (!Hosting) { host = e.Sender; Up = true; Lost = false; } return; } if (e.Code != Talk || !Hosting && e.Sender != host) return; if (e.CustomData is byte[] b) In.Enqueue(new Got { from = Hosting ? e.Sender : 0, data = b, len = b.Length });
        }
        public void OnDisconnected(DisconnectCause cause)
        {
            if (leaving) return; bool no1 = cause == DisconnectCause.MaxCcuReached || cause == DisconnectCause.InvalidAuthentication; if (!met && !no1) { if (Web) webUntil = 0; else if (wish == ConnectionProtocol.Udp) { webUntil = Now + 30; other = true; return; } }       // no answer on the fast way: now the way of web pages
            Up = false; Error = cause == DisconnectCause.MaxCcuReached ? "TOO MANY PLAYERS ARE ONLINE NOW (20 IN THE TEST PLAN)" : cause == DisconnectCause.InvalidAuthentication ? "THE SERVER DOES NOT KNOW THIS APP" : cause == DisconnectCause.ExceptionOnConnect || cause == DisconnectCause.DnsExceptionOnConnect ? "NO INTERNET" : cause.ToString(); no |= no1; Lost = true;
        }

        /* ---------- every picture ---------- */
        static double Now => Net.NetClock.Now; double againAt;
        public override void Pump()
        {
            // a phone that needs seconds for one picture gets more time for its first words with the server
            double t = Now; if (pumpAt > 0) gap = Math.Max(gap * .98, Math.Min(5, t - pumpAt)); pumpAt = t; if (c == null) return; if (!met && gap > .75) c.RealtimePeer.DisconnectTimeout = Math.Max(c.RealtimePeer.DisconnectTimeout, (int)(gap * 8000)); c.Service(); if (other && !leaving) { Fresh(); return; } if (Hosting && Lost && !Refused && !leaving && Now > againAt) { againAt = Now + 4; Fresh(); }       // the leading phone comes back into its own room by itself
        }
        void Fresh() { var old = c; c = null; if (old != null) { old.RemoveCallbackTarget(this); if (old.IsConnected) old.Disconnect(); } Connect(); }
        public override void Again() { if (Hosting || leaving) return; while (In.TryDequeue(out _)) { } no = false; Fresh(); }
        public override void Send(int to, byte[] b, int len, bool sure)
        {
            if (c == null || !Up || !c.InRoom) return; var d = new byte[len]; Buffer.BlockCopy(b, 0, d, 0, len); var a = new RaiseEventArgs { Receivers = ReceiverGroup.Others }; if (!Hosting) { if (host < 0) return; a.TargetActors = Only(host); } else if (to >= 0) a.TargetActors = Only(to); c.OpRaiseEvent(Talk, d, a, sure ? SendOptions.SendReliable : SendOptions.SendUnreliable);
        }
        int[] Only(int n) { one[0] = n; return one; }
        public override void Dispose() { if (leaving) return; leaving = true; Up = false; if (c != null) { c.SendOutgoingCommands(); c.RemoveCallbackTarget(this); if (c.IsConnected) c.Disconnect(); c = null; } }

        /* ---------- not needed ---------- */
#pragma warning disable 0618, 0672
        public void OnConnected() { }
#pragma warning restore 0618, 0672
        public void OnRegionListReceived(RegionHandler r) { } public void OnCustomAuthenticationResponse(Dictionary<string, object> d) { } public void OnCustomAuthenticationFailed(string s) { } public void OnFriendListUpdate(List<FriendInfo> l) { } public void OnCreatedRoom() { } public void OnJoinRandomFailed(short a, string b) { } public void OnLeftRoom() { } public void OnRoomPropertiesUpdate(PhotonHashtable p) { } public void OnPlayerPropertiesUpdate(Player p, PhotonHashtable h) { } public void OnMasterClientSwitched(Player p) { }
    }
}
#endif
