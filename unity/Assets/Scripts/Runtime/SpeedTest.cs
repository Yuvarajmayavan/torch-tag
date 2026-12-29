// SPEED TEST (settings): the street plays by itself for a moment, then it stands still and one thing after the other is taken away for three
// seconds. What makes the picture much faster when it is gone is what costs the time on this phone. The numbers stand in the test report.
using System;
using System.Collections;
using UnityEngine;

namespace TorchTag
{
    public class SpeedTest : MonoBehaviour
    {
        public static bool On { get; private set; } public static bool NoGun; public static string Told { get => PlayerPrefs.GetString("rw-speedtest", ""); private set => PlayerPrefs.SetString("rw-speedtest", value); }
        Game g; string text = ""; int n; float t; bool count; double work; public static void Run(Game g) { if (On) return; On = true; var s = g.gameObject.AddComponent<SpeedTest>(); s.g = g; s.StartCoroutine(s.Go()); }
        void Update() { if (!count) return; n++; t += Time.unscaledDeltaTime; }
        IEnumerator Look(string name) { yield return new WaitForSecondsRealtime(.7f); n = 0; t = 0; work = PhoneWork.Worked; count = true; yield return new WaitForSecondsRealtime(2.6f); count = false; double w = PhoneWork.Worked; float f = n / Mathf.Max(.01f, t); text += "\n  " + name + ": " + f.ToString("0") + " fps" + (work >= 0 && w >= 0 && n > 0 ? ", work " + ((w - work) / n).ToString("0.0") + " ms" : ""); }
        IEnumerator Go()
        {
            SevenDoors.Demo = true; g.StartDoors(); float t0 = Time.unscaledTime; while (g.Doors && !(g.Doors.Live && g.Doors.M.phase == SdPhase.Play) && Time.unscaledTime - t0 < 90) yield return null; var D = g.Doors; if (!D || !D.Live) { End(); yield break; }
            SdSmooth.Hold(2); Application.targetFrameRate = 120; yield return new WaitForSecondsRealtime(3); g.Hud.Hint("SPEED TEST  \u00b7  ABOUT 40 SECONDS  \u00b7  PLEASE WAIT", 60); yield return Look("playing"); if (!D) { End(); yield break; } SevenDoors.ThirdInCheck = true; yield return Look("from behind (TPP)"); SevenDoors.ThirdInCheck = false; if (!D) { End(); yield break; }
            D.Still = true; var cam = g.cam; var at = D.S.W.Spot("speed"); cam.transform.SetPositionAndRotation(new Vector3(at.x, D.S.W.Floor(at + Vector3.up, 2, .2f, out _) + 1.65f, at.z), Quaternion.Euler(3, 90, 0)); cam.fieldOfView = 54; for (int i = 0; i < 8; i++) { var b = D.BodyOf(i); if (b == null || !b.f) continue; b.f.gameObject.SetActive(true); b.f.transform.position = new Vector3(at.x + 4 + i * .8f, D.S.W.Floor(new Vector3(at.x + 4 + i * .8f, 1, at.z), 2, .2f, out _), at.z + (i % 2 == 0 ? -1 : 1)); }
            void People(bool on) { for (int i = 0; i < 8; i++) { var b = D.BodyOf(i); if (b == null || !b.f) continue; b.f.Skin.enabled = on; if (b.f.Gun != null && b.f.Gun.go) b.f.Gun.go.SetActive(on); } } var cv = g.Hud.Sheet; int mask = cam.cullingMask;
            yield return Look("standing still"); SdSmooth.Hold(4); yield return Look("small picture"); SdSmooth.Hold(0); yield return Look("full picture"); SdSmooth.Hold(2);
            People(false); yield return Look("without people"); People(true); cv.enabled = false; yield return Look("without buttons"); cv.enabled = true; if (g.viewCam) g.viewCam.enabled = false; yield return Look("without your gun"); if (g.viewCam) g.viewCam.enabled = true;
            D.S.Flat(true); yield return Look("plain walls"); D.S.Flat(false); cam.cullingMask = 0; yield return Look("without the street"); People(false); cv.enabled = false; if (g.viewCam) g.viewCam.enabled = false; yield return Look("nothing at all"); cam.cullingMask = mask; cv.enabled = true; People(true); if (g.viewCam) g.viewCam.enabled = true;
            Told = "Speed test v" + Application.version + ", " + D.S.K.name.ToLowerInvariant() + ", " + Pace.Info + text; PlayerPrefs.Save(); Debug.Log("Room Wars: " + Told); D.Still = false; End(); g.ToMenu(); if (!SelfTest.On) { g.Hud.Message("The speed test is done. Please send the report."); Report.Send(g); }
        }
        void End() { On = false; SevenDoors.Demo = false; Pace.Set(); Destroy(this); }
        void OnDestroy() { On = false; }
    }
}
