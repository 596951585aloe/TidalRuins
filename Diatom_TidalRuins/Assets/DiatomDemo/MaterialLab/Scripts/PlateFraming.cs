using UnityEngine;
using UnityEngine.XR;

namespace Diatom.MaterialLab
{
    [RequireComponent(typeof(Camera))]
    public sealed class PlateFraming : MonoBehaviour
    {
        Camera view;
        void Awake() => view = GetComponent<Camera>();

        void LateUpdate()
        {
            // Preserve identical viewing angles in the desktop comparison.
            bool stereo = XRSettings.isDeviceActive && view.stereoTargetEye != StereoTargetEyeMask.None;
            if (view.orthographic == stereo) view.orthographic = !stereo;
            if (!stereo)
                view.orthographicSize = Mathf.Max(4.75f, 7.8f / Mathf.Max(0.1f, view.aspect));
        }
    }
}
