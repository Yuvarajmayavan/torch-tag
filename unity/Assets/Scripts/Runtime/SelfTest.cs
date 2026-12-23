// For the check on a pretended phone before every release (tools/phone/start.sh). Started with "-e rw check" the game plays a little
// by itself, without a real room, and writes into Android's log what it finds: does everything that only exists on a phone work there
// (the turn sensor, the performance hints, the screen's beat, the person finder, the phone's own drawing)? Nobody gets here by
// tapping the icon.
using System;
using System.Collections;
using UnityEngine;

namespace TorchTag
{
    public class SelfTest : MonoBehaviour
    {
        public static bool On { get; private set; } Game g; int frames; float from;

        public static void Arm(Game game)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) using (var act = up.GetStatic<AndroidJavaObject>("currentActivity")) using (var i = act.Call<AndroidJavaObject>("getIntent")) if (i.Call<string>("getStringExtra", "rw") != "check") return; } catch (Exception e) { Debug.Log("Room Wars: intent: " + e.Message); return; }
            On = true; Application.runInBackground = true; Application.logMessageReceived += Hear; game.gameObject.AddComponent<SelfTest>().g = game;
#endif
        }
        static int wrong; static void Hear(string m, string stack, LogType t) { if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) wrong++; }
        static void Say(string s) { foreach (var l in s.Split('\n')) if (l.Length > 0) Debug.Log("Room Wars check: " + l); }
        // by the clock that the camera's pictures carry too
        static double Age()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var sc = new AndroidJavaClass("android.os.SystemClock")) return (sc.CallStatic<long>("elapsedRealtimeNanos") - TurnSensor.Last) * 1e-6;
#else
            return 0;
#endif
        }
        void Begin() { frames = 0; from = Time.realtimeSinceStartup; }
        string Fps => (frames / Mathf.Max(.01f, Time.realtimeSinceStartup - from)).ToString("0.0") + " pictures a second";
        void Update() { frames++; }

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup; Say("begins, " + SystemInfo.graphicsDeviceName + ", " + SystemInfo.graphicsDeviceVersion); 
            while (!(Warm.Done && g.OnHome) && Time.realtimeSinceStartup - t0 < 300) yield return null;
            Say((g.OnHome ? "home screen" : "NOT at the home screen") + " after " + (Time.realtimeSinceStartup - t0).ToString("0") + " s, prepared in " + Warm.Took.ToString("0.0") + " s" + (Warm.Bad.Length > 0 ? ", NOT prepared: " + Warm.Bad : "")); Begin(); yield return new WaitForSecondsRealtime(6); Say("home screen: " + Fps); Film.First(g); yield return null; Begin(); for (float t = 0; t < 12 && Film.On; t += Time.unscaledDeltaTime) yield return null; Say("film: " + Fps + (Film.On ? "" : ", NOT playing")); if (Film.On) Film.I.Skip(); for (float t = 0; t < 8 && Film.On; t += Time.unscaledDeltaTime) yield return null; if (Film.On) Say("film does NOT end"); yield return new WaitForSecondsRealtime(1);
            SteadyView.Listen(true); int h = TurnSensor.Heard; yield return new WaitForSecondsRealtime(4); Say("turn sensor: " + (TurnSensor.Heard - h) / 4 + " values a second" + (TurnSensor.Error != null ? (SystemInfo.supportsGyroscope ? ", NOT WORKING: " : ", none here: ") + TurnSensor.Error : "") + ", its last value is " + Age().ToString("0.0") + " ms old"); SteadyView.Listen(false);
            Say("camera picture: " + SteadyView.Info); g.floor.Pretend(); g.StartRun(true); Begin(); for (float t = 0; t < 25; t += Time.unscaledDeltaTime) { Aim(t); g.Weapon.buttonFire = t % 3 < 1.8f; yield return null; } g.Weapon.buttonFire = false; Say("fight: " + Fps + (g.Fighting ? "" : ", over before the end")); Say(Report.Text(g));
            g.ToMenu(); yield return new WaitForSecondsRealtime(3); g.floor.Pretend(); g.StartStory(1); Begin(); for (float t = 0; t < 25; t += Time.unscaledDeltaTime) { if (Film.On && t > 8) Film.I.Skip(); if (g.Fighting) { Aim(t); g.Weapon.buttonFire = t % 3 < 1.8f; } yield return null; } g.Weapon.buttonFire = false; Say("mission: " + Fps); g.ToMenu(); yield return new WaitForSecondsRealtime(3);
            yield return Doors(); Say("errors in the log: " + wrong); Say("finished");
        }
        // SEVEN DOORS, played by the computer
        IEnumerator Doors()
        {
            SevenDoors.Demo = true; float t0 = Time.realtimeSinceStartup; g.StartDoors(); while (g.Doors && !g.Doors.Live && Time.realtimeSinceStartup - t0 < 150) yield return null; if (!g.Doors || !g.Doors.Live) { Say("seven doors: NOT started" + (SdStreet.I && SdStreet.I.Broken != null ? ": " + SdStreet.I.Broken : "")); SevenDoors.Demo = false; g.ToMenu(); yield return new WaitForSecondsRealtime(2); yield break; }
            var D = g.Doors; Say("seven doors: ready after " + (Time.realtimeSinceStartup - t0).ToString("0.0") + " s"); Begin(); for (float t = 0; t < 40 && g.Doors; t += Time.unscaledDeltaTime) yield return null; Say("seven doors: " + Fps + ", " + D.M.score[0] + ":" + D.M.score[1] + ", keys on the ground " + D.M.keys.Count + ", my falls " + D.Me.deaths + ", " + SdSmooth.Info + (g.InDoors ? "" : ", NOT there any more")); Say(Report.Text(g)); SevenDoors.Demo = false;
            // and with real fingers: tools/phone/start.sh pushes the stick, looks round, shoots, jumps and crouches when it reads these words
            t0 = Time.realtimeSinceStartup; g.StartDoors(); while (g.Doors && !(g.Doors.Live && g.Doors.M.phase == SdPhase.Play) && Time.realtimeSinceStartup - t0 < 150) yield return null; if (g.Doors) { D = g.Doors; Say("FINGERS NOW, " + Screen.width + " x " + Screen.height); float turned = 0, yaw = D.Yaw; bool air = false, low = false, aim = false; int falls = D.Me.deaths; for (float t = 0; t < 45 && g.Doors; t += Time.unscaledDeltaTime) { yield return null; turned += Mathf.Abs(Mathf.DeltaAngle(yaw, D.Yaw)); yaw = D.Yaw; air |= D.Me.air; low |= D.Me.crouch; aim |= g.Weapon.Aim > .3f; }
                Say("fingers: walked " + D.Walked.ToString("0.0") + " m" + (D.Walked < 1.5f ? " NOT ENOUGH" : "") + ", turned " + turned.ToString("0") + " degrees" + (turned < 15 ? " NOT ENOUGH" : "") + ", " + D.M.shots + " shots" + (D.M.shots == 0 ? " NOT SHOOTING" : "") + (air ? ", jumped" : ", did not jump") + (low ? ", crouched" : ", did not crouch") + (aim ? ", aimed" : ", did not aim") + ", fell " + (D.Me.deaths - falls) + " times"); }
            g.ToMenu(); yield return new WaitForSecondsRealtime(3); Say(SdStreet.I ? "the street is NOT gone" : "the street is gone");
        }
        // the phone is swung about; when a robot is near the crosshair it is followed
        void Aim(float t)
        {
            var c = g.cam.transform; var want = Quaternion.Euler(6 + 5 * Mathf.Sin(t * .7f), 40 * Mathf.Sin(t * .45f), 0); float best = 50; foreach (var e in g.Enemies) { if (e == null || !e.root) continue; var d = e.Middle - c.position; float a = Vector3.Angle(want * Vector3.forward, d); if (a < best) { best = a; want = Quaternion.LookRotation(d); } } c.localRotation = Quaternion.Slerp(c.localRotation, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 6));
        }
    }
}
