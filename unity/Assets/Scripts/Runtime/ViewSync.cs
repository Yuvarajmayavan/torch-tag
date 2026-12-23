// Keeps the gun camera's lens the same as the AR camera's (ARCore sets the real lens every frame).
using UnityEngine;

namespace TorchTag
{
    [DefaultExecutionOrder(1000)]
    public class ViewSync : MonoBehaviour
    {
        [SerializeField] Camera main, view;
        public void Set(Camera m, Camera v) { main = m; view = v; }
        // the home screen has its own plain, centred lens: the phone camera is off there, and its real lens is slightly
        // off-centre, which used to leave a strip along the top that the home picture didn't cover
        public static bool Home;
        public const float HomeFov = 34, GunFov = 45; public static float Lens = HomeFov;        // a film chooses its own lens for every shot
        void LateUpdate()
        {
            TT.Step("late scripts"); if (!main || !view) return;
            if (Home) { view.projectionMatrix = Matrix4x4.Perspective(Lens, Screen.width / (float)Mathf.Max(1, Screen.height), view.nearClipPlane, view.farClipPlane); return; }
            // in the game the gun has its own, wider lens, like every top shooter: a phone camera's lens is so narrow that the
            // gun would fill the screen. Its middle is exactly the middle of the screen, where the crosshair is
            view.projectionMatrix = Matrix4x4.Perspective(GunFov, Screen.width / (float)Mathf.Max(1, Screen.height), view.nearClipPlane, view.farClipPlane);
        }
    }
}
