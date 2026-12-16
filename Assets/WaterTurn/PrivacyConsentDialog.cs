using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// First-launch Privacy Policy & User Agreement consent modal for China Android compliance.
    /// Automatically initializes <see cref="AdService"/> ONLY after explicit user consent.
    /// Zero scene modifications required.
    /// </summary>
    public sealed class PrivacyConsentDialog : MonoBehaviour
    {
        const string ConsentKey = "WaterTurn_PrivacyConsent_v1";

        /// <summary>
        /// Set to true in Editor only when you want to preview the first-launch privacy modal.
        /// On Android builds, the modal is always enforced on first launch.
        /// </summary>
        public static bool ShowInEditorForPreview = false;

        static bool HasConsented => PlayerPrefs.GetInt(ConsentKey, 0) == 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // On Android, native PrivacySplashActivity enforces explicit user consent BEFORE
            // UnityPlayerActivity is ever launched, so reaching here guarantees consent was granted.
            AdService.InitializeAfterPrivacyConsent();
            return;
#elif UNITY_EDITOR
            if (!ShowInEditorForPreview) return;
            if (HasConsented)
            {
                AdService.InitializeAfterPrivacyConsent();
                return;
            }
            var go = new GameObject("WaterTurn_PrivacyConsentDialog");
            DontDestroyOnLoad(go);
            go.AddComponent<PrivacyConsentDialog>();
#else
            return;
#endif
        }

        void Start()
        {
            BuildUi();
        }

        void BuildUi()
        {
            var canvasGo = new GameObject("PrivacyCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9995;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cjkFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Noto Sans CJK SC", "PingFang SC", "Droid Sans Fallback", "Arial" }, 26);
            if (cjkFont != null) font = cjkFont;

            // Dimmed fullscreen blocker
            var backdrop = CreatePanel(canvasGo.transform, "Backdrop", Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color32(5, 14, 21, 224));

            // Center dialog card
            var card = CreatePanel(backdrop.transform, "DialogCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(860f, 560f), new Color32(12, 30, 41, 252));

            // Title
            CreateText(card.transform, "Title", "用户协议与隐私政策提示", font, 34, FontStyle.Bold,
                new Color32(142, 252, 244, 255), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(780f, 52f));

            // Scrollable body container
            var bodyBg = CreatePanel(card.transform, "BodyBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(780f, 340f), new Color32(8, 21, 30, 235));

            var bodyText =
                "欢迎游玩《转潮》（开发者：lkkkll的工作室）！\n\n" +
                "我们非常重视您的个人信息与隐私保护。在您开始游戏前，请仔细阅读以下说明：\n" +
                "1. 本游戏为单机像素解谜游戏，无需注册账号，我们不会主动收集您的姓名、手机号或通讯录等敏感信息。\n" +
                "2. 游戏存档与通关进度仅保存在您的本地设备存储中。\n" +
                "3. 为向您提供“观看激励视频解锁本关提示”等免费增值服务，在您点击【同意并继续】后，游戏将初始化第三方广告服务（TapADN 广告联盟 SDK）。该 SDK 可能会在必要范围内获取设备基础信息（如 OAID、网络状态、系统版本）用于广告投放与反作弊。\n" +
                "4. 在您点击同意前，游戏不会初始化任何第三方广告或统计 SDK。\n" +
                "5. 若您不同意上述内容，请点击【暂不同意并退出】，很遗憾本次无法为您提供服务。";

            var bodyTxt = CreateText(bodyBg.transform, "PolicyBody", bodyText, font, 23, FontStyle.Normal,
                new Color32(228, 242, 248, 255), TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bodyTxt.rectTransform.offsetMin = new Vector2(24f, 18f);
            bodyTxt.rectTransform.offsetMax = new Vector2(-24f, -18f);
            bodyTxt.lineSpacing = 1.28f;

            // Buttons row
            CreateButton(card.transform, "BtnDecline", "暂不同意并退出", font,
                new Color32(68, 42, 46, 240), new Color32(245, 235, 235, 255),
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 58f), new Vector2(300f, 62f),
                () =>
                {
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying = false;
#else
                    Application.Quit();
#endif
                });

            CreateButton(card.transform, "BtnAccept", "同意并继续", font,
                new Color32(34, 114, 122, 255), Color.white,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(190f, 58f), new Vector2(300f, 62f),
                () =>
                {
                    PlayerPrefs.SetInt(ConsentKey, 1);
                    PlayerPrefs.Save();
                    AdService.InitializeAfterPrivacyConsent();
                    Destroy(gameObject);
                });
        }

        static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 sizeDelta, Color32 color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = color;
            return go;
        }

        static Text CreateText(Transform parent, string name, string content, Font font, int fontSize, FontStyle style,
            Color32 color, TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            var txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.text = content;
            return txt;
        }

        static Button CreateButton(Transform parent, string name, string label, Font font, Color32 bgColor, Color32 textColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(parent, name, anchorMin, anchorMax, anchoredPos, sizeDelta, bgColor);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText(go.transform, "Label", label, font, 25, FontStyle.Bold, textColor, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            return btn;
        }
    }
}
