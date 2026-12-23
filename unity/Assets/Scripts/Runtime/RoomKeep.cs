// When the phone loses the room (too dark, turned too fast, nothing but a white wall in front of the lens), ARCore stops
// telling where the phone is. Until 0.9.34 the robots then stuck to the screen: you turned the phone and they turned with it,
// so nothing could be aimed at until ARCore found the room again, half a minute later. Now the phone's own turn sensor takes
// over for that time: the robots stay where they are in the room and can be shot at, and a short hint says what helps.
// How the sensor lies in this phone is learned while everything works, never guessed.
using UnityEngine;
using UnityEngine.SpatialTracking;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace TorchTag
{
    [DefaultExecutionOrder(-25000)]                 // after ARCore's pose, before the picture clock and the game
    public class RoomKeep : MonoBehaviour
    {
        static RoomKeep I; Game g; Transform cam; TrackedPoseDriver driver; readonly TurnSense sense = new TurnSense(); bool lost, sensor, byView; float t, fine; NotTrackingReason why; Quaternion kept = Quaternion.identity; double keptT;       // byView: the faster reading of the sensor (SteadyView) carries the view
        public static bool Lost => I && I.lost; public static float For => I && I.lost ? I.t : 0;
        public static bool Blind => I && I.lost && I.t > .4f && I.sense.Known < 0 && !I.byView;        // nothing keeps the robots in place: they hold their fire
        public static string Sense => I ? I.sense.Info : "";
        public static void Make(Game game) { if (I) return; I = game.gameObject.AddComponent<RoomKeep>(); I.g = game; I.cam = game.Cam.transform; I.driver = game.Cam.GetComponent<TrackedPoseDriver>(); }
        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            if (!cam) return; bool on = g.Fighting && g.floor.CamOn; if (sensor != on) { sensor = on; if (on) { Input.gyro.enabled = true; Input.gyro.updateInterval = 1 / 60f; } } if (!on) { if (lost) Found(); fine = 0; return; }
            double now = Net.NetClock.Now, shown = now - (FrameClock.I ? FrameClock.I.Age : .07f); if (SystemInfo.supportsGyroscope) sense.Feel(now, Input.gyro.attitude);
            bool ok = ARSession.state == ARSessionState.SessionTracking || Application.isEditor; float dt = Time.unscaledDeltaTime;
            if (ok) { if (lost) Found(); fine += dt; sense.Works(shown, cam.localRotation); kept = cam.localRotation; keptT = shown; return; }
            if (!lost) { if (fine < .5f) return; lost = true; t = 0; why = NotTrackingReason.None; byView = SteadyView.Knows; if (driver && (byView || sense.Known >= 0)) driver.enabled = false; Report.Note("room lost"); }
            t += dt; var r = ARSession.notTrackingReason; if (r != NotTrackingReason.None && r != NotTrackingReason.Initializing) why = r; if (byView && SteadyView.Between(keptT, shown, out var d)) { kept = kept * d; keptT = shown; cam.localRotation = kept; } else if (sense.Turn(shown, out var q)) cam.localRotation = q;
        }
        void Found() { lost = false; if (driver) driver.enabled = true; Report.LostRoom(t, why.ToString()); fine = 0; }

        // what helps, in few words. Null: nothing to say
        public static string Hint
        {
            get
            {
                if (!I || !I.lost || I.t < .8f) return null; switch (I.why) { case NotTrackingReason.InsufficientLight: return "TOO DARK FOR THE CAMERA  \u00b7  TURN ON A LIGHT"; case NotTrackingReason.ExcessiveMotion: return "TOO FAST  \u00b7  TURN A LITTLE SLOWER"; case NotTrackingReason.InsufficientFeatures: return "BLANK WALL  \u00b7  LOOK AT THINGS IN THE ROOM"; case NotTrackingReason.CameraUnavailable: return "ANOTHER APP HAS THE CAMERA"; default: return "FINDING THE ROOM AGAIN  \u00b7  LOOK AROUND"; }
            }
        }
    }
}
