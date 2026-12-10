using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace WaterTurn
{
    /// <summary>
    /// Lightweight WebGL/Desktop runtime bridge for browser fullscreen sync,
    /// URL query parameter parsing (?review=1, ?skipintro=1), and page HUD sync.
    /// </summary>
    internal static class WebRuntimeBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void WaterTurn_ToggleFullscreen();

        [DllImport("__Internal")]
        static extern int WaterTurn_IsFullscreen();

        [DllImport("__Internal")]
        static extern void WaterTurn_SetReviewerBadge(int active);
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

        public static void NotifyReviewerMode(bool active)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { WaterTurn_SetReviewerBadge(active ? 1 : 0); }
            catch { }
#endif
        }

        public static bool HasUrlFlag(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            string url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url)) return false;

            int q = url.IndexOf('?');
            if (q >= 0 && MatchParamList(url.Substring(q + 1), key))
                return true;

            int h = url.IndexOf('#');
            if (h >= 0 && MatchParamList(url.Substring(h + 1), key))
                return true;

            return false;
        }

        static bool MatchParamList(string segment, string key)
        {
            if (string.IsNullOrEmpty(segment)) return false;
            int hash = segment.IndexOf('#');
            if (hash >= 0) segment = segment.Substring(0, hash);

            string[] parts = segment.Split('&');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim();
                if (part.Length == 0) continue;

                int eq = part.IndexOf('=');
                string k = eq >= 0 ? part.Substring(0, eq) : part;
                string v = eq >= 0 ? part.Substring(eq + 1) : "1";

                if (!string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (string.Equals(v, "0", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(v, "false", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(v, "off", StringComparison.OrdinalIgnoreCase))
                    return false;

                return true;
            }
            return false;
        }
    }
}
