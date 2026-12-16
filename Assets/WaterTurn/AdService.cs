using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Unified rewarded-ad service for TapTap Android (TapADN / Dirichlet).
    /// - Strictly waits for <see cref="InitializeAfterPrivacyConsent"/> before touching any ad SDK.
    /// - Ships with a built-in 3s simulated rewarded ad overlay when <c>TAPADN_ENABLED</c> is not defined,
    ///   so the full unlock flow can be tested in Editor and on Android devices before TapADN IDs are ready.
    /// - Keeps WebGL / Desktop builds completely ad-free.
    /// </summary>
    public sealed class AdService : MonoBehaviour
    {
        // =====================================================================
        // TapADN (Dirichlet) 配置：开通 TapADN 后台后填入真实参数，并在
        // PlayerSettings -> Scripting Define Symbols (Android) 添加 TAPADN_ENABLED
        // =====================================================================
        public const string TapAdnMediaId = "1119837";
        public const string TapAdnMediaName = "转潮";
        public const string TapAdnMediaKey = "bo2hIpE2ZoAGlbmPFQSJgCnBC0ph7wjy2s3jsXYWpLSy9ljfJiCnjMrV4mc7T96n";
        public const string TapAdnRewardAdUnitId = "1084794";

        /// <summary>
        /// In Unity Editor, set to true to preview the rewarded-ad unlock flow locally.
        /// On Android builds, ad gating is always active; on WebGL/Standalone builds it stays disabled.
        /// </summary>
        public static bool EnableAdGatingInEditor = true;

        const string UnlockedLevelKeyPrefix = "WaterTurn_HintUnlocked_L";
        const float MockAdDurationSeconds = 3f;

        static AdService instance;
        static bool initialized;
        static bool isShowingAd;

        public static bool IsInitialized => initialized;
        public static bool IsShowingAd => isShowingAd;

        public static bool IsAdGatingActive
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#elif UNITY_EDITOR
                return EnableAdGatingInEditor;
#else
                return false;
#endif
            }
        }

        public static AdService Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("WaterTurn_AdService");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<AdService>();
                return instance;
            }
        }

        /// <summary>
        /// Must only be called AFTER the user has accepted the privacy policy.
        /// </summary>
        public static void InitializeAfterPrivacyConsent()
        {
            if (initialized) return;
            initialized = true;
            var svc = Instance;
            svc.InitProviderAndPreload();
        }

        public static bool IsLevelHintsUnlocked(int levelIndex)
        {
            if (levelIndex < 0) return true;
            return PlayerPrefs.GetInt(UnlockedLevelKeyPrefix + levelIndex, 0) == 1;
        }

        public static void UnlockLevelHints(int levelIndex)
        {
            if (levelIndex < 0) return;
            PlayerPrefs.SetInt(UnlockedLevelKeyPrefix + levelIndex, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Policy:
        /// - Tutorials are always free.
        /// - Non-Android (WebGL / PC) builds are always free.
        /// - Already unlocked level or already hinted exact board state is free.
        /// - The first solver hint in each level is free; subsequent hints require one rewarded video
        ///   which permanently unlocks all hints for that level.
        /// </summary>
        public static bool ShouldRequireAdForHint(int levelIndex, bool isTutorial, bool alreadyHintedThisState, int usedHintsInLevel)
        {
            if (!IsAdGatingActive) return false;
            if (isTutorial) return false;
            if (alreadyHintedThisState) return false;
            if (IsLevelHintsUnlocked(levelIndex)) return false;
            if (usedHintsInLevel <= 0) return false;
            return true;
        }

        public static void ShowRewardedHintAd(Action onRewarded, Action<string> onFailedOrCancelled)
        {
            if (isShowingAd)
            {
                onFailedOrCancelled?.Invoke("广告正在播放中，请稍候。");
                return;
            }

            if (!initialized)
            {
                // Safety fallback: if privacy dialog was skipped in editor/standalone, init lazily.
                InitializeAfterPrivacyConsent();
            }

            Instance.ShowRewardedInternal(onRewarded, onFailedOrCancelled);
        }

        void InitProviderAndPreload()
        {
#if TAPADN_ENABLED && UNITY_ANDROID && !UNITY_EDITOR
            InitTapAdnSdk();
            PreloadTapAdnRewardVideo();
#else
            Debug.Log("[AdService] Initialized in Mock Rewarded Ad mode (define TAPADN_ENABLED on Android after importing TapADN SDK).");
#endif
        }

        void ShowRewardedInternal(Action onRewarded, Action<string> onFailedOrCancelled)
        {
#if TAPADN_ENABLED && UNITY_ANDROID && !UNITY_EDITOR
            ShowTapAdnRewardVideo(onRewarded, onFailedOrCancelled);
#else
            StartCoroutine(RunMockRewardedAdRoutine(onRewarded, onFailedOrCancelled));
#endif
        }

#if TAPADN_ENABLED && UNITY_ANDROID && !UNITY_EDITOR
        // ---------------------------------------------------------------------
        // TapADN (Dirichlet) 真实 SDK 接入位：
        // 导入 TapADN Unity SDK 后，按 SDK 实际命名空间（如 TapTap.TapAd / TapADN）
        // 取消下方注释即可完成真机激励视频接入。
        // ---------------------------------------------------------------------
        void InitTapAdnSdk()
        {
            Debug.Log($"[AdService] TapADN Init requested: mediaId={TapAdnMediaId}, adUnit={TapAdnRewardAdUnitId}");
            // var config = new TapAdConfig.Builder()
            //     .MediaId(TapAdnMediaId)
            //     .MediaName(TapAdnMediaName)
            //     .MediaKey(TapAdnMediaKey)
            //     .MediaVersion("1")
            //     .Channel("TapTap")
            //     .EnableDebugLog(Debug.isDebugBuild)
            //     .Build();
            // TapAdSdk.Init(config, null);
        }

        void PreloadTapAdnRewardVideo()
        {
            // TapAdSdk.LoadRewardVideoAd(TapAdnRewardAdUnitId, ...);
        }

        void ShowTapAdnRewardVideo(Action onRewarded, Action<string> onFailedOrCancelled)
        {
            // 若预加载广告未就绪，触发重新加载并提示用户稍后重试；
            // 就绪后调用 Show()，在 OnRewardVerify(rewardVerify == true) 时回调 onRewarded，
            // 并在 OnAdClose 后自动调用 PreloadTapAdnRewardVideo() 预加载下一条。
            onFailedOrCancelled?.Invoke("TapADN SDK 尚未导入，请导入 SDK 并配置真实广告位 ID。");
        }
#endif

        // ---------------------------------------------------------------------
        // 内置 3 秒模拟激励视频（便于在 Editor 与测试 APK 中完整验证 UI 与解锁流程）
        // ---------------------------------------------------------------------
        IEnumerator RunMockRewardedAdRoutine(Action onRewarded, Action<string> onFailedOrCancelled)
        {
            isShowingAd = true;
            bool cancelled = false;
            bool finished = false;

            var canvasGo = new GameObject("MockRewardedAdCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(canvasGo);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9990;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cjkFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "Droid Sans Fallback", "Arial" }, 28);
            if (cjkFont != null) font = cjkFont;

            // Fullscreen dark backdrop
            var bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color32(7, 18, 26, 245);

            // Center card
            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(bgGo.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(760f, 360f);
            cardGo.GetComponent<Image>().color = new Color32(14, 36, 48, 255);

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(Text));
            titleGo.transform.SetParent(cardGo.transform, false);
            var titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -68f);
            titleRt.sizeDelta = new Vector2(680f, 54f);
            var titleTxt = titleGo.GetComponent<Text>();
            titleTxt.font = font;
            titleTxt.fontSize = 34;
            titleTxt.fontStyle = FontStyle.Bold;
            titleTxt.alignment = TextAnchor.MiddleCenter;
            titleTxt.color = new Color32(142, 252, 244, 255);
            titleTxt.text = "激励视频测试模式（TapADN 占位）";

            var descGo = new GameObject("Countdown", typeof(RectTransform), typeof(Text));
            descGo.transform.SetParent(cardGo.transform, false);
            var descRt = descGo.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0.5f, 0.5f);
            descRt.anchorMax = new Vector2(0.5f, 0.5f);
            descRt.anchoredPosition = new Vector2(0f, 6f);
            descRt.sizeDelta = new Vector2(680f, 110f);
            var descTxt = descGo.GetComponent<Text>();
            descTxt.font = font;
            descTxt.fontSize = 26;
            descTxt.alignment = TextAnchor.MiddleCenter;
            descTxt.color = new Color32(238, 248, 252, 255);

            var closeBtnGo = new GameObject("BtnClose", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnGo.transform.SetParent(cardGo.transform, false);
            var closeRt = closeBtnGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(0.5f, 0f);
            closeRt.anchorMax = new Vector2(0.5f, 0f);
            closeRt.anchoredPosition = new Vector2(0f, 58f);
            closeRt.sizeDelta = new Vector2(280f, 56f);
            var closeImg = closeBtnGo.GetComponent<Image>();
            closeImg.color = new Color32(62, 42, 46, 240);
            var closeBtn = closeBtnGo.GetComponent<Button>();

            var closeLblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            closeLblGo.transform.SetParent(closeBtnGo.transform, false);
            var closeLblRt = closeLblGo.GetComponent<RectTransform>();
            closeLblRt.anchorMin = Vector2.zero;
            closeLblRt.anchorMax = Vector2.one;
            closeLblRt.offsetMin = Vector2.zero;
            closeLblRt.offsetMax = Vector2.zero;
            var closeLbl = closeLblGo.GetComponent<Text>();
            closeLbl.font = font;
            closeLbl.fontSize = 24;
            closeLbl.alignment = TextAnchor.MiddleCenter;
            closeLbl.color = Color.white;
            closeLbl.text = "提前关闭（不解锁）";

            closeBtn.onClick.AddListener(() =>
            {
                if (!finished) cancelled = true;
            });

            float remaining = MockAdDurationSeconds;
            while (remaining > 0f && !cancelled)
            {
                descTxt.text = $"模拟激励视频播放中… {Mathf.CeilToInt(remaining)} 秒后解锁本关全部提示";
                remaining -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (!cancelled)
            {
                finished = true;
                descTxt.text = "已完整观看！正在解锁本关全部提示…";
                closeImg.color = new Color32(34, 112, 118, 255);
                closeLbl.text = "领取奖励";
                yield return new WaitForSecondsRealtime(0.35f);
            }

            Destroy(canvasGo);
            isShowingAd = false;

            if (cancelled)
                onFailedOrCancelled?.Invoke("未完整观看激励视频，暂未解锁本关提示。");
            else
                onRewarded?.Invoke();
        }
    }
}
