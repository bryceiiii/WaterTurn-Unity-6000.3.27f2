using System.Runtime.InteropServices;
using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// Minimal WebGL/Desktop runtime bridge for browser fullscreen synchronization.
    /// </summary>
    internal static class WebRuntimeBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void WaterTurn_ToggleFullscreen();

        [DllImport("__Internal")]
        static extern int WaterTurn_IsFullscreen();
#endif

        public static bool IsWebGLBuild
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        public static bool IsFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return WaterTurn_IsFullscreen() != 0; }
            catch { return Screen.fullScreen; }
#else
            return Screen.fullScreen;
#endif
        }

        public static void ToggleWebFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { WaterTurn_ToggleFullscreen(); }
            catch { Screen.fullScreen = !Screen.fullScreen; }
#endif
        }
    }
}
