using System;
using System.Runtime.InteropServices;
using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using WeChatWASM;
#endif

namespace WaterTurn
{
    /// <summary>
    /// Minimal WebGL/Desktop/WeChat MiniGame runtime bridge for platform detection,
    /// browser fullscreen synchronization, and WeChat SDK startup reporting.
    /// </summary>
    internal static class WebRuntimeBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int WaterTurn_IsWeChatMiniGame();

        [DllImport("__Internal")]
        static extern void WaterTurn_ToggleFullscreen();

        [DllImport("__Internal")]
        static extern int WaterTurn_IsFullscreen();

        static int weChatMiniGameState = -1;
        static bool weChatSdkInitialized;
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

        public static bool IsWeChatMiniGame
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (weChatMiniGameState < 0)
                {
                    try { weChatMiniGameState = WaterTurn_IsWeChatMiniGame() != 0 ? 1 : 0; }
                    catch { weChatMiniGameState = 0; }
                }
                return weChatMiniGameState == 1;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// True on mobile devices and inside WeChat MiniGame (including WeChat DevTools simulator).
        /// Desktop browser WebGL (e.g. itch.io) keeps keyboard controls.
        /// </summary>
        public static bool UseTouchControls => Application.isMobilePlatform || IsWeChatMiniGame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void InitWeChatSdkOnLaunch()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (weChatSdkInitialized || !IsWeChatMiniGame) return;
            weChatSdkInitialized = true;
            try
            {
                WX.InitSDK(code =>
                {
                    try { WX.ReportGameStart(); }
                    catch (Exception e) { Debug.LogWarning($"[WebRuntimeBridge] WX.ReportGameStart failed: {e.Message}"); }
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[WebRuntimeBridge] WX.InitSDK failed: {e.Message}");
            }
#endif
        }

        public static bool IsFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (IsWeChatMiniGame) return true;
            try { return WaterTurn_IsFullscreen() != 0; }
            catch { return Screen.fullScreen; }
#else
            return Screen.fullScreen;
#endif
        }

        public static void ToggleWebFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (IsWeChatMiniGame) return;
            try { WaterTurn_ToggleFullscreen(); }
            catch { Screen.fullScreen = !Screen.fullScreen; }
#endif
        }
    }
}
