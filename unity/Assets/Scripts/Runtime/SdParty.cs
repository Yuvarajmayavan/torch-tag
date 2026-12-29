// SEVEN DOORS with friends: the room they meet in before and after a match. Exists only while you are in a room; the match itself is
// shared by SdNet. What the network says is done by the game a moment later (Do), never in the middle of a picture.
using System;
using System.Collections.Generic;
using UnityEngine;
using TorchTag.Net;

namespace TorchTag
{
    public static class SdParty
    {
        public static SdNet N { get; private set; } public static bool Host => N != null && N.Host; public static bool Online { get; private set; } public static string Note = ""; static SdRooms rooms; static bool start, room; static float joinT; static bool seated; static readonly List<SdRooms.Room> none = new List<SdRooms.Room>();
        public static bool InMatch => N != null && N.Playing; public static bool Joining => N is SdGuestNet g && !g.Seated && !seated; public static bool Slow => joinT > 6; public static List<SdRooms.Room> Found => rooms != null ? rooms.List() : none;
        // this phone's own number: with it a phone that was lost gets its seat back
        static ulong Key { get { var s = PlayerPrefs.GetString("sd-key", ""); if (!ulong.TryParse(s, out ulong k) || k == 0) { var b = Guid.NewGuid().ToByteArray(); k = BitConverter.ToUInt64(b, 0) ^ BitConverter.ToUInt64(b, 8) | 1; PlayerPrefs.SetString("sd-key", k.ToString()); PlayerPrefs.Save(); } return k; } }
        static void Wifi() { AndroidNet.Acquire(); Mp.RefreshAddrs(); } public static string Address => Wire.LocalIPv4(); static float addrT;
        // looks for rooms in this Wi-Fi while the page is open
        public static void Look(bool on) { if (on) { Wifi(); if (rooms == null) rooms = new SdRooms(); } else if (rooms != null) { rooms.Dispose(); rooms = null; } }
        // the hotspot may be switched on while the page is open
        public static void Fresh(float dt) { addrT -= dt; if (addrT > 0) return; addrT = 2; Mp.RefreshAddrs(); }

        /* ---------- a room on the hotspot or Wi-Fi ---------- */
        public static bool Make()
        {
            Leave(); Wifi(); var l = SdLan.Lead(Mp.MyName); if (l.Lost) { Note = "THE ROOM COULD NOT BE OPENED (" + l.Error + ")"; return false; } var h = new SdHostNet(l, Mp.MyName, Loadout.Fighter) { Level = SdKeys.Level, FppOnly = SdKeys.FppOnly, Map = SdKeys.Map }; l.Call = () => h.People + "|" + (h.Playing ? 1 : 0) + "|" + h.Level; Take(h, false); return true;
        }
        public static void Join(string ip, int port = SdLan.Port) { if (string.IsNullOrEmpty(ip)) { Note = "THIS NUMBER DOES NOT FIT. TYPE THE NUMBER ON YOUR FRIEND'S SCREEN."; return; } Leave(); Wifi(); Take(new SdGuestNet(SdLan.Join(ip, port), Mp.MyName, Loadout.Fighter, Key), false); joinT = 0; }
        public static void JoinNumber(string s) => Join(Wire.IpFromCode(s));
        /* ---------- a room on the internet ---------- */
#if WARDOOR_PHOTON
        public const bool Internet = true; public static bool MakeOnline() { Leave(); Look(false); AndroidNet.Release(); var h = new SdHostNet(SdCloud.Make(), Mp.MyName, Loadout.Fighter) { Level = SdKeys.Level, FppOnly = SdKeys.FppOnly, Map = SdKeys.Map }; Take(h, true); joinT = 0; return true; }
        public static void JoinOnline(string number) { Leave(); Look(false); AndroidNet.Release(); Take(new SdGuestNet(SdCloud.Join(number.Trim()), Mp.MyName, Loadout.Fighter, Key), true); joinT = 0; }
#else
        public const bool Internet = false; public static bool MakeOnline() => false; public static void JoinOnline(string number) { }
#endif
        // the room is there, for the leader too (on the internet it takes a second or two)
        public static bool Opening => N != null && N.Host && !N.L.Up && N.L.Code == "" && Online;
        // the number friends type when the room does not show up in their list
        public static string Number => N == null ? "" : Online ? N.L.Code : Wire.CodeFor(Address);
        static void Take(SdNet n, bool online) { N = n; Online = online; Note = ""; start = room = seated = false; n.Begins = () => start = true; n.ToLobby = () => room = true; }
        public static void Leave() { if (N != null) { var n = N; N = null; try { n.Dispose(); } catch (Exception e) { Debug.Log("Room Wars: leaving the room: " + e.Message); } } start = room = false; }

        /* ---------- the leading phone ---------- */
        public static void Start()
        {
            if (!(N is SdHostNet h)) return; h.Rules.Clear(); int n = Mathf.Min(3, SevenDoors.Played); for (int i = 0; i < n; i++) h.Rules.Add(SevenDoors.RuleOrder[i]); h.First = n > 0 && SevenDoors.Played <= 3 ? SevenDoors.RuleOrder[n - 1] : SdRule.None; h.Start(new System.Random());
        }
        public static void ToRoom() { if (N is SdHostNet h) h.Lobby(); }

        // every picture outside a match; in a match SevenDoors does it
        public static void Tick(float dt)
        {
            if (N == null) return; N.Before(dt); N.After(dt); if (N.L.Refused) { Note = N.L.Error; Leave(); return; } if (!(N is SdGuestNet g)) { if (!Opening) return; joinT += Mathf.Min(.2f, Time.unscaledDeltaTime); if (joinT > 30) { Note = "NO ANSWER FROM THE SERVER. IS THE INTERNET ON?"; Leave(); } return; } if (g.Closed) { Note = g.Note; Leave(); return; } if (g.Seated) { joinT = 0; seated = true; return; } joinT += Mathf.Min(.2f, Time.unscaledDeltaTime); if (joinT > (seated ? 45 : Online ? 40 : 9) && !g.Playing) { Note = seated ? "THE CONNECTION TO THE ROOM IS GONE." : Online ? "NO ANSWER. IS THE INTERNET ON, AND IS YOUR FRIEND IN THE ROOM?" : "NOBODY ANSWERS. ARE BOTH PHONES IN THE SAME WI-FI OR HOTSPOT?"; Leave(); }
        }
        public static void Do(Game g) { if (start) { start = room = false; g.StartDoors(); } else if (room) { room = false; g.ToRoom(); } }
    }
}
