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
        public const float HomeFov = 34;
        void LateUpdate()
        {
            if (!main || !view) return;
            if (Home) { view.projectionMatrix = Matrix4x4.Perspective(HomeFov, Screen.width / (float)Mathf.Max(1, Screen.height), view.nearClipPlane, view.farClipPlane); return; }
            var p = main.projectionMatrix;
            // keep the lens (field of view and centre) but use the gun camera's own near/far
            float n = view.nearClipPlane, f = view.farClipPlane;
            p.m22 = -(f + n) / (f - n); p.m23 = -2 * f * n / (f - n);
            view.projectionMatrix = p;
        }
    }
}
