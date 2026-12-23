// 0.6 daily missions: three a day, picked from the date so they change every morning. Progress is counted
// during play; a finished mission is claimed for coins and XP on the missions screen.
using System;
using UnityEngine;

namespace TorchTag
{
    public static class Missions
    {
        public class M { public string key, text; public int goal, coins, xp; }
        static readonly M[] Pool =
        {
            new M { key = "kills",  text = "DESTROY {0} ROBOTS",          goal = 30,  coins = 120, xp = 300 },
            new M { key = "heads",  text = "GET {0} WEAK-SPOT KILLS",      goal = 10,  coins = 150, xp = 350 },
            new M { key = "wave",   text = "REACH WAVE {0}",               goal = 5,   coins = 200, xp = 400 },
            new M { key = "games",  text = "PLAY {0} GAMES",               goal = 3,   coins = 100, xp = 250 },
            new M { key = "shots",  text = "FIRE {0} SHOTS",               goal = 300, coins = 80,  xp = 200 },
            new M { key = "mpwin",  text = "WIN {0} MULTIPLAYER MATCH",    goal = 1,   coins = 250, xp = 500 },
            new M { key = "mpkill", text = "ELIMINATE {0} FRIENDS",        goal = 5,   coins = 180, xp = 380 },
            new M { key = "keys",   text = "BRING {0} KEYS TO THE DOORS",  goal = 10,  coins = 160, xp = 380 },
            new M { key = "doors",  text = "OPEN {0} OF THE SEVEN DOORS",  goal = 2,   coins = 180, xp = 400 },
            new M { key = "downs",  text = "SHOOT {0} IN SEVEN DOORS",     goal = 15,  coins = 140, xp = 340 },
            new M { key = "score",  text = "SCORE {0} IN ONE GAME",        goal = 5000, coins = 200, xp = 450 },
        };
        static string Day => DateTime.Now.ToString("yyyyMMdd");
        public static M[] Today
        {
            get
            {
                int seed = int.Parse(Day); var r = new System.Random(seed); var pick = new M[3]; int n = 0;
                while (n < 3) { var m = Pool[r.Next(Pool.Length)]; if (Array.IndexOf(pick, m) < 0) pick[n++] = m; }
                return pick;
            }
        }
        static string K(string key) => "rw-ms-" + Day + "-" + key;
        public static int Got(M m) => Mathf.Min(m.goal, PlayerPrefs.GetInt(K(m.key), 0));
        public static bool Done(M m) => Got(m) >= m.goal;
        public static bool Claimed(M m) => PlayerPrefs.GetInt(K(m.key) + "-c", 0) == 1;
        public static int Ready { get { int n = 0; foreach (var m in Today) if (Done(m) && !Claimed(m)) n++; return n; } }
        public static string Text(M m) => string.Format(m.text, m.goal.ToString("N0"));

        // counting: add for totals, Best for "reach" goals (wave, score)
        public static void Add(string key, int n = 1) { PlayerPrefs.SetInt(K(key), PlayerPrefs.GetInt(K(key), 0) + n); }
        public static void Best(string key, int v) { if (v > PlayerPrefs.GetInt(K(key), 0)) PlayerPrefs.SetInt(K(key), v); }
        public static bool Claim(M m)
        {
            if (!Done(m) || Claimed(m)) return false;
            PlayerPrefs.SetInt(K(m.key) + "-c", 1);
            Progress.Add(m.xp, m.coins);
            return true;
        }
    }
}
