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
            // the first match of a new player: the reason for the microphone, then Android's own question (the script beside the phone says yes to both)
            SevenDoors.AskInCheck = SevenDoors.LessonInCheck = true; t0 = Time.realtimeSinceStartup; g.StartDoors(); yield return Until(() => g.Hud.MicOpen || g.Doors && g.Doors.Live, 150); if (g.Hud.MicOpen) { yield return new WaitForSecondsRealtime(1.5f); Say("HAND listen"); yield return Until(() => g.Doors && g.Doors.Live, 120); Say("microphone question: " + (g.Hud.MicOpen ? "NOT answered" : g.Doors && g.Doors.Live ? "answered, the game goes on, " + g.Doors.EarInfo : "answered, but the game does NOT go on")); } else Say("microphone question: did not come"); yield return Until(() => g.Doors && g.Doors.Live, 150); SevenDoors.LessonInCheck = false; if (g.Doors) { bool les = g.Doors.InLesson; yield return new WaitForSecondsRealtime(5); string say = g.Doors.Guide.Text; int st = g.Doors.Guide.Step; Say("HAND skip"); yield return Until(() => !g.Doors || !g.Doors.InLesson, 20); Say("lesson: " + (les ? "begins, step " + st + " \"" + say + "\"" : "did NOT begin") + (g.Doors && g.Doors.InLesson ? ", did not go away by touch" : ", skipped by touch")); if (g.Doors) g.Doors.Match(); }
            t0 = Time.realtimeSinceStartup; while (g.Doors && !(g.Doors.Live && g.Doors.M.phase == SdPhase.Play) && Time.realtimeSinceStartup - t0 < 150) yield return null; if (g.Doors) { D = g.Doors; Say("HAND fight, " + Screen.width + " x " + Screen.height); float turned = 0, yaw = D.Yaw; bool air = false, low = false, aim = false; int falls = D.Me.deaths; Begin(); for (float t = 0; t < 45 && g.Doors; t += Time.unscaledDeltaTime) { yield return null; turned += Mathf.Abs(Mathf.DeltaAngle(yaw, D.Yaw)); yaw = D.Yaw; air |= D.Me.air; low |= D.Me.crouch; aim |= g.Weapon.Aim > .3f; }
                Say("fingers: " + Fps + ", walked " + D.Walked.ToString("0.0") + " m" + (D.Walked < 1.5f ? " NOT ENOUGH" : "") + ", turned " + turned.ToString("0") + " degrees" + (turned < 15 ? " NOT ENOUGH" : "") + ", " + D.M.shots + " shots" + (D.M.shots == 0 ? " NOT SHOOTING" : "") + (air ? ", jumped" : ", did not jump") + (low ? ", crouched" : ", did not crouch") + (aim ? ", aimed" : ", did not aim") + ", fell " + (D.Me.deaths - falls) + " times"); yield return Hands(D); }
            g.ToMenu(); yield return new WaitForSecondsRealtime(3); Say(SdStreet.I ? "the street is NOT gone" : "the street is gone");
        }
        IEnumerator Until(Func<bool> f, float most) { float t = 0; while (!f() && t < most) { yield return null; t += Time.unscaledDeltaTime; } }
        // the phone in the hand: turned, tipped, laid on its face; then pause, the control editor and shooting with a button that has been moved.
        // The script beside the pretended phone reads "HAND ..." and does it (the ARM computer has no sensors: there nothing turns)
        IEnumerator Hands(SevenDoors D)
        {
            var M = D.M; int gm = SdKeys.GyroMode; SdKeys.Reset(SdKeys.Layout); SdKeys.GyroMode = 2; bool gyro = SystemInfo.supportsGyroscope; yield return Until(() => D.Me.Up, 60); D.Me.safe = 999;
            yield return new WaitForSecondsRealtime(2); Say("HAND turn"); yield return new WaitForSecondsRealtime(4); float a = D.Yaw, right = 0, up = 0; for (float t = 0; t < 3; t += Time.unscaledDeltaTime) { yield return null; right += Mathf.DeltaAngle(a, D.Yaw); a = D.Yaw; }
            Say("HAND tilt"); yield return new WaitForSecondsRealtime(3); a = D.Me.pitch; yield return new WaitForSecondsRealtime(2); up = a - D.Me.pitch; Say("HAND still"); Say("turning the phone: to the right gives " + right.ToString("0") + " degrees to the right, upwards " + up.ToString("0") + " up" + (gyro && (right < -3 || up < -3) ? ", the WRONG way, NOT good" : "")); SdKeys.GyroMode = gm;
            yield return Until(() => D.Me.Up && !D.Me.air, 60); D.Me.safe = 999; M.Force(SdRule.Dead); Say("HAND face down"); yield return Until(() => D.Me.lying, 15); bool lay = D.Me.lying; yield return new WaitForSecondsRealtime(2); Say("HAND face up"); yield return Until(() => !D.Me.lying, 15); Say("phone on its face: " + (lay ? "lies like a dead man" : "did not lie down") + (D.Me.lying ? ", did not get up" : lay ? ", gets up again" : ""));
            M.Force(SdRule.Shh); yield return Until(() => D.EarOn, 45); yield return new WaitForSecondsRealtime(4); Say("microphone: " + D.EarInfo);
            M.Force(SdRule.Ask); M.ruleT = 55.6f; yield return Until(() => D.Me.Up && M.ruleT < 55.5f, 40); D.Me.safe = 999; yield return new WaitForSecondsRealtime(1); Say("HAND ask"); yield return Until(() => M.asked[0], 15); Say("asked Vedha by hand: " + (M.asked[0] ? M.answer : "the question did not reach her"));
            Say("HAND pause"); yield return Until(() => D.Paused, 15); bool paused = D.Paused; if (!paused) D.Pause(true); yield return new WaitForSecondsRealtime(1); Say("HAND controls"); yield return Until(() => g.Hud.Editing, 15); bool ed = g.Hud.Editing; if (!ed) g.Hud.EditControls(); yield return new WaitForSecondsRealtime(1);
            var was = Fire(); Say("HAND drag"); yield return new WaitForSecondsRealtime(7); Say("HAND done"); yield return Until(() => !g.Hud.Editing, 15); bool done = !g.Hud.Editing; if (!done) g.Hud.EditDone(); var now = Fire(); yield return new WaitForSecondsRealtime(1); Say("HAND resume"); yield return Until(() => !D.Paused, 15); bool on = !D.Paused; if (!on) D.Pause(false);
            yield return Until(() => D.Me.Up, 60); D.Me.safe = 999; int shots = M.shots; Say("HAND new fire"); yield return Until(() => M.shots > shots, 20); Say("by hand: pause " + (paused ? "opens" : "did not open") + ", controls " + (ed ? "open" : "did not open") + ", FIRE moved from " + was.ToString("0") + " to " + now.ToString("0") + ((now - was).magnitude < 100 ? " (did not move)" : "") + ", done " + (done ? "closes" : "did not close") + ", resume " + (on ? "goes on" : "did not go on") + ", the moved button " + (M.shots > shots ? "shoots" : "did not shoot"));
            SdKeys.Reset(SdKeys.Layout); D.Me.safe = 0;
        }
        static Vector2 Fire() { foreach (var p in SdKeys.Load(SdKeys.Layout)) if (p.id == SdKeyId.Fire) return new Vector2(p.x, p.y); return default; }
        // the phone is swung about; when a robot is near the crosshair it is followed
        void Aim(float t)
        {
            var c = g.cam.transform; var want = Quaternion.Euler(6 + 5 * Mathf.Sin(t * .7f), 40 * Mathf.Sin(t * .45f), 0); float best = 50; foreach (var e in g.Enemies) { if (e == null || !e.root) continue; var d = e.Middle - c.position; float a = Vector3.Angle(want * Vector3.forward, d); if (a < best) { best = a; want = Quaternion.LookRotation(d); } } c.localRotation = Quaternion.Slerp(c.localRotation, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 6));
        }
    }
}
