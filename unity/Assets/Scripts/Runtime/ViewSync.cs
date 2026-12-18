// Keeps the gun camera's lens the same as the AR camera's (ARCore sets the real lens every frame).
using UnityEngine;

namespace TorchTag
{
    [DefaultExecutionOrder(1000)]
    public class ViewSync : MonoBehaviour
    {
        [SerializeField] Camera main, view;
        public void Set(Camera m, Camera v) { main = m; view = v; }
        void LateUpdate()
        {
            if (!main || !view) return;
            var p = main.projectionMatrix;
            // keep the lens (field of view and centre) but use the gun camera's own near/far
            float n = view.nearClipPlane, f = view.farClipPlane;
            p.m22 = -(f + n) / (f - n); p.m23 = -2 * f * n / (f - n);
            view.projectionMatrix = p;
        }
    }
}
