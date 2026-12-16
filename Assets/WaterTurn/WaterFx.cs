using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WaterTurn
{
    public enum ClearCardOutcome
    {
        Continue,
        Replay,
    }
    /// <summary>
    /// The presentation layer between chambers. It lives on a DontDestroyOnLoad
    /// canvas, so it survives the scene load each level owns, and it draws:
    ///
    /// · the hard-edged iris that carries every level change (circle anchored a
    ///   third of the way down the screen),
    /// · the death blast (cold flash + shock ring + diamond-grid dissolve + pixel
    ///   debris), and
    /// · the pixel-framed clear card over a darkened, softly blurred backdrop.
    ///
    /// The canvas is built at runtime, with no prefab or post-processing volume.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed class WaterFx : MonoBehaviour
    {
        const int RefWidth = 1280, RefHeight = 800;
        public const float IrisSeconds = .5f;
        public const float BlackHoldSeconds = .3f;
        public static readonly Color32 IrisColor = new Color32(7, 25, 42, 255);
        static readonly Color32 FadeColor = new Color32(5, 8, 10, 255);
        const float IrisRadiusPadding = 24f;

        static WaterFx instance;

        public static WaterFx Instance
        {
            get
            {
                if (instance == null) Create();
                return instance;
            }
        }

        /// <summary>True when a level/scene change will open the iris or bubbles on load.</summary>
        public static bool PendingIrisOpen => instance != null && (instance.pendingOpen || instance.pendingBubbleOpen);

        static WaterFx Create()
        {
            if (instance != null) return instance;
            var go = new GameObject("WaterFx");
            DontDestroyOnLoad(go);
            go.AddComponent<WaterFx>();
            return instance;
        }

        Canvas canvas;
        RectTransform canvasRect;
        IrisGraphic iris;
        Image blackout, flash, ring;
        DiamondGraphic dissolve;
        RectTransform debrisLayer;
        readonly List<Debris> debris = new List<Debris>();

        Image bubbleBackdrop;
        BubbleGraphic bubbleGraphic;
        readonly BubbleItem[] bubbles = new BubbleItem[240];

        Image dimmer;
        RawImage blurImage;
        Texture2D blurTexture;
        RectTransform cardRoot;
        CanvasGroup cardGroup;
        Text cardTitle, cardAction;
        readonly (RectTransform root, Image glow, Image empty, Image lit)[] cardBeads =
            new (RectTransform root, Image glow, Image empty, Image lit)[3];
        readonly (CanvasGroup group, Text label, Text value, Text suffix)[] cardRows =
            new (CanvasGroup group, Text label, Text value, Text suffix)[3];
        GameObject cardNewRecordBadge;
        ClearCardOutcome? cardOutcome;

        bool transitioning;
        bool pendingOpen;
        bool pendingFadeOpen;
        Vector2 activeIrisCenter = Vector2.zero;
        const float PalaceFadeSeconds = .35f;
        bool pendingBubbleOpen;
        AudioSource bubbleSfxSource;
        AudioClip bubbleTransitionClip;
        float bubbleSfxBaseVolume = .55f;

        /// <summary>
        /// Presentation-only speed knob (1 = real time). Lower it to inspect a
        /// transition frame by frame from the editor; gameplay never reads it.
        /// </summary>
        public static float DebugSpeed = 1f;

        static float Dt => Time.unscaledDeltaTime * Mathf.Max(.01f, DebugSpeed);

        void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            Build();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            instance = null;
        }

        // ------------------------------------------------------------- building

        void Build()
        {
            var canvasObject = new GameObject("WaterFxCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(RefWidth, RefHeight);
            scaler.matchWidthOrHeight = .5f;
            canvasRect = (RectTransform)canvasObject.transform;

            // Win backdrop: blurred snapshot, then a dark wash over it.
            var blurGo = new GameObject("ClearBlur", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RawImage));
            var blurRect = (RectTransform)blurGo.transform;
            blurRect.SetParent(canvasRect, false);
            blurRect.anchorMin = Vector2.zero;
            blurRect.anchorMax = Vector2.one;
            blurRect.offsetMin = Vector2.zero;
            blurRect.offsetMax = Vector2.zero;
            blurImage = blurGo.GetComponent<RawImage>();
            blurImage.raycastTarget = false;
            blurImage.enabled = false;
            blurImage.color = new Color(1f, 1f, 1f, 0f);
            dimmer = FullImage("ClearDim", new Color(.03f, .07f, .08f, 0f), false).GetComponent<Image>();
            dimmer.raycastTarget = false;

            dissolve = FullGraphic<DiamondGraphic>("DiamondDissolve");
            dissolve.raycastTarget = false;
            dissolve.enabled = false;

            iris = FullGraphic<IrisGraphic>("Iris");
            iris.raycastTarget = false;
            iris.enabled = false;
            iris.softEdge = true;
            iris.color = IrisColor;

            blackout = FullImage("Blackout", FadeColor, false).GetComponent<Image>();
            blackout.raycastTarget = false;
            blackout.enabled = false;

            bubbleBackdrop = FullImage("BubbleBackdrop", new Color32(10, 48, 68, 255), false);
            bubbleBackdrop.raycastTarget = false;
            bubbleBackdrop.enabled = false;
            bubbleGraphic = FullGraphic<BubbleGraphic>("BubbleCurtain");
            bubbleGraphic.raycastTarget = false;
            bubbleGraphic.enabled = false;
            bubbleGraphic.sheet = Resources.Load<Texture2D>("Art/BubbleTransition/bubbles_sheet");
            bubbleGraphic.items = bubbles;
            bubbleGraphic.count = bubbles.Length;

            BuildCard();

            bubbleSfxSource = gameObject.AddComponent<AudioSource>();
            bubbleSfxSource.playOnAwake = false;
            bubbleSfxSource.spatialBlend = 0f;
            bubbleTransitionClip = Resources.Load<AudioClip>("Audio/BubbleTransition");

            flash = FullImage("Flash", new Color(0.82f, 0.95f, 1f, 0f), false).GetComponent<Image>();
            flash.raycastTarget = false;
            flash.enabled = false;

            ring = FullImage("ShockRing", Color.white, false).GetComponent<Image>();
            ring.sprite = MakeRing(128, .055f);
            var ringRect = ring.rectTransform;
            ringRect.anchorMin = ringRect.anchorMax = new Vector2(.5f, .5f);
            ringRect.pivot = new Vector2(.5f, .5f);
            ringRect.sizeDelta = new Vector2(260, 260);
            ring.raycastTarget = false;
            ring.enabled = false;

            debrisLayer = NewLayer("Debris");
        }

        Image FullImage(string name, Color color, bool block)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvasRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = block;
            return image;
        }

        T FullGraphic<T>(string name) where T : MaskableGraphic
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvasRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return go.GetComponent<T>();
        }

        RectTransform NewLayer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvasRect, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        void BuildCard()
        {
            cardRoot = NewLayer("ClearCard");
            cardRoot.anchorMin = cardRoot.anchorMax = new Vector2(.5f, .5f);
            cardRoot.pivot = new Vector2(.5f, .5f);
            var frameSize = new Vector2(520f, 424f);
            cardRoot.sizeDelta = frameSize;
            cardRoot.anchoredPosition = Vector2.zero;
            cardGroup = cardRoot.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;

            var panelSprite = Resources.Load<Sprite>("Art/ClearCard/panel");
            var inlaySprite = Resources.Load<Sprite>("Art/ClearCard/inlay");
            var continueSprite = Resources.Load<Sprite>("Art/ClearCard/continue");
            var beadLitSprite = LoadPixelSprite("Art/ClearCard/bead_lit");
            var beadEmptySprite = LoadPixelSprite("Art/ClearCard/bead_empty");

            var shadow = CardImage("Shadow", new Vector2(5f, -10f), frameSize, new Color32(3, 14, 23, 135), panelSprite, 3.5f);
            shadow.raycastTarget = false;
            var frame = CardImage("Frame", Vector2.zero, frameSize, Color.white, panelSprite, 3.5f);
            frame.raycastTarget = true;

            var font = HubUi.Font;
            var titleCol = new Color32(242, 251, 251, 255);
            var accent = new Color32(133, 225, 228, 255);
            var labelCol = new Color32(164, 192, 202, 255);
            var valCol = new Color32(236, 248, 249, 255);
            var mutedCol = new Color32(126, 158, 170, 255);
            var goldCol = new Color32(255, 226, 140, 255);

            // Minimal header: level index only (e.g. "09" or "EX"), aligned to 12px pixel font grid (42*2 = 84)
            cardTitle = NewText(cardRoot, "LevelNumber", "", 42, titleCol,
                new Vector2(0f, 164f), new Vector2(260f, 52f), TextAnchor.MiddleCenter, font);

            // 3 Pixel Tide Pearls seated inside permanent carved-stone recessed sockets
            for (int i = 0; i < cardBeads.Length; i++)
            {
                float bx = (i - 1) * 92f;
                var beadGo = new GameObject("Bead " + i, typeof(RectTransform));
                var beadRect = (RectTransform)beadGo.transform;
                beadRect.SetParent(cardRoot, false);
                beadRect.anchoredPosition = new Vector2(bx, 96f);
                beadRect.sizeDelta = new Vector2(72f, 72f);

                var empty = HubUi.NewImage(beadRect, "Socket", Vector2.zero, new Vector2(72f, 72f),
                    beadEmptySprite ?? HubArt.Ring, Color.white);
                empty.raycastTarget = false;

                var glow = HubUi.NewImage(beadRect, "Glow", Vector2.zero, new Vector2(98f, 98f),
                    HubArt.Glow, Color.clear);
                glow.raycastTarget = false;

                var lit = HubUi.NewImage(beadRect, "Lit", Vector2.zero, new Vector2(58f, 58f),
                    beadLitSprite ?? HubArt.Pearl, Color.white);
                lit.raycastTarget = false;
                lit.enabled = false;

                cardBeads[i] = (beadRect, glow, empty, lit);
            }

            // Compact rounded inlay (448 x 150)
            CardImage("Stat Inlay", new Vector2(0f, -30f), new Vector2(448f, 150f), Color.white, inlaySprite, 4.5f);

            float[] rowYs = { 18f, -30f, -78f };
            Color[] rowValCols = { valCol, accent, goldCol };
            for (int i = 0; i < cardRows.Length; i++)
            {
                float y = rowYs[i];
                if (i > 0)
                    CardImage("Divider " + i, new Vector2(0f, Mathf.Round(y + 24f)), new Vector2(404f, 1f),
                        new Color32(46, 74, 88, 200));

                var row = new GameObject("Stat " + i, typeof(RectTransform), typeof(CanvasGroup));
                var rowRect = (RectTransform)row.transform;
                rowRect.SetParent(cardRoot, false);
                rowRect.anchoredPosition = new Vector2(0f, y);
                rowRect.sizeDelta = new Vector2(448f, 46f);

                var label = NewText(rowRect, "Label", "", 24, labelCol,
                    new Vector2(-148f, 0f), new Vector2(100f, 44f), TextAnchor.MiddleLeft, font);
                var value = NewText(rowRect, "Value", "", 24, rowValCols[i],
                    new Vector2(60f, 0f), new Vector2(240f, 44f), TextAnchor.MiddleRight, font);
                var suffix = NewText(rowRect, "Suffix", "", 18, mutedCol,
                    new Vector2(165f, 0f), new Vector2(70f, 44f), TextAnchor.MiddleRight, font);

                if (i == 2)
                {
                    var badgeBg = new GameObject("NewRecord", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var badgeRect = (RectTransform)badgeBg.transform;
                    badgeRect.SetParent(rowRect, false);
                    badgeRect.anchoredPosition = new Vector2(154f, 0f);
                    badgeRect.sizeDelta = new Vector2(92f, 34f);
                    var badgeImg = badgeBg.GetComponent<Image>();
                    badgeImg.sprite = inlaySprite;
                    badgeImg.type = inlaySprite != null ? Image.Type.Sliced : Image.Type.Simple;
                    badgeImg.pixelsPerUnitMultiplier = 6f;
                    badgeImg.color = new Color32(72, 178, 192, 235);
                    badgeImg.raycastTarget = false;
                    NewText(badgeRect, "Text", "新纪录", 24, titleCol,
                        Vector2.zero, new Vector2(92f, 34f), TextAnchor.MiddleCenter, font);
                    cardNewRecordBadge = badgeBg;
                    cardNewRecordBadge.SetActive(false);
                }

                cardRows[i] = (row.GetComponent<CanvasGroup>(), label, value, suffix);
            }

            // Dual rounded footer buttons aligned with inlay [-224..+224]: Replay (180) + gap (18) + Continue (250)
            var replayImage = CardImage("Replay", new Vector2(-134f, -152f), new Vector2(180f, 52f),
                new Color32(214, 232, 240, 255), inlaySprite, 5f);
            replayImage.raycastTarget = true;
            var replayBtn = replayImage.gameObject.AddComponent<Button>();
            replayBtn.targetGraphic = replayImage;
            replayBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            replayBtn.onClick.AddListener(() => cardOutcome = ClearCardOutcome.Replay);
            InteractionAudio.BindButton(replayBtn);
            NewText(replayImage.rectTransform, "Label", WebRuntimeBridge.UseTouchControls ? "重玩" : "重玩  R", 24, valCol,
                new Vector2(0f, 0f), new Vector2(170f, 46f), TextAnchor.MiddleCenter, font);

            var continueImage = CardImage("Continue", new Vector2(99f, -152f), new Vector2(250f, 52f),
                Color.white, continueSprite, 5f);
            continueImage.raycastTarget = true;
            var continueBtn = continueImage.gameObject.AddComponent<Button>();
            continueBtn.targetGraphic = continueImage;
            continueBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            continueBtn.onClick.AddListener(() => cardOutcome = ClearCardOutcome.Continue);
            InteractionAudio.BindButton(continueBtn);
            cardAction = NewText(continueImage.rectTransform, "Label", "", 24, new Color32(16, 43, 55, 255),
                new Vector2(0f, 0f), new Vector2(236f, 46f), TextAnchor.MiddleCenter, font);

            cardRoot.gameObject.SetActive(false);
        }

        static Sprite LoadPixelSprite(string resourcePath)
        {
            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite != null)
            {
                if (sprite.texture != null) sprite.texture.filterMode = FilterMode.Point;
                return sprite;
            }
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 16f);
        }

        Image CardImage(string name, Vector2 position, Vector2 size, Color color, Sprite sprite = null, float ppuMultiplier = 1f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(cardRoot, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.sprite = sprite;
            image.type = sprite == null ? Image.Type.Simple : Image.Type.Sliced;
            if (sprite != null) image.pixelsPerUnitMultiplier = ppuMultiplier;
            image.raycastTarget = false;
            return image;
        }

        // ClearCard text uses 2x integer-grid supersampling + FontStyle.Normal so fusion-pixel-12px stays razor sharp.
        const int CardTextSupersample = 2;

        static Text NewText(Transform parent, string name, string value, int size, Color color,
            Vector2 position, Vector2 box, TextAnchor anchor, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = box * CardTextSupersample;
            rect.localScale = Vector3.one * (1f / CardTextSupersample);
            rect.anchoredPosition = new Vector2(Mathf.Round(position.x), Mathf.Round(position.y));
            var text = go.GetComponent<Text>();
            text.font = font;
            LocalizedLabel.Set(text, value);
            text.fontSize = size * CardTextSupersample;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = FontStyle.Normal;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        // ----------------------------------------------------------- iris

        Vector2 ClampIrisCenter(Vector2 center)
        {
            Rect rect = canvasRect.rect;
            return new Vector2(
                Mathf.Clamp(center.x, rect.xMin, rect.xMax),
                Mathf.Clamp(center.y, rect.yMin, rect.yMax));
        }

        float IrisMaxRadiusFor(Vector2 center)
        {
            Rect rect = canvasRect.rect;
            return new Vector2(
                rect.width * .5f + Mathf.Abs(center.x),
                rect.height * .5f + Mathf.Abs(center.y)).magnitude + IrisRadiusPadding;
        }

        IEnumerator IrisRoutine(Vector2 center, bool opening, float seconds)
        {
            center = ClampIrisCenter(center);
            float max = IrisMaxRadiusFor(center);
            float duration = Mathf.Max(.01f, seconds);

            blackout.enabled = false;
            iris.center = center;
            iris.softEdge = true;
            iris.color = IrisColor;
            iris.enabled = true;
            iris.radius = opening ? 0f : max;
            iris.SetVerticesDirty();

            for (float t = 0f; t < duration;)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                iris.radius = opening ? Mathf.Lerp(0f, max, k) : Mathf.Lerp(max, 0f, k);
                iris.SetVerticesDirty();
                float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f) * Mathf.Max(.01f, DebugSpeed);
                t += dt;
                yield return null;
            }

            iris.radius = opening ? max : 0f;
            iris.SetVerticesDirty();
            if (opening) iris.enabled = false;
        }

        IEnumerator IrisCloseRoutine(float seconds, Vector2? center = null)
        {
            activeIrisCenter = ClampIrisCenter(center ?? Vector2.zero);
            yield return IrisRoutine(activeIrisCenter, opening: false, seconds);
        }

        IEnumerator IrisOpenRoutine(float seconds, Vector2? center = null)
        {
            Vector2 resolved = ClampIrisCenter(center ?? activeIrisCenter);
            activeIrisCenter = resolved;
            yield return IrisRoutine(resolved, opening: true, seconds);
        }

        // ------------------------------------------------------ scene routes

        internal IEnumerator DeathTide(Vector2 screenPoint, bool opening)
        {
            Vector2 center = ClampIrisCenter(ToCanvas(screenPoint));
            activeIrisCenter = center;
            yield return IrisRoutine(center, opening, IrisSeconds);
        }

        public static IEnumerator Close(float seconds = IrisSeconds) =>
            Instance.IrisCloseRoutine(seconds);

        public static IEnumerator CloseAt(Vector2 screenPoint, float seconds = IrisSeconds) =>
            Instance.IrisCloseRoutine(seconds, Instance.ToCanvas(screenPoint));

        public static IEnumerator Open(float seconds = IrisSeconds) =>
            Instance.IrisOpenRoutine(seconds);

        public static IEnumerator OpenAt(Vector2 screenPoint, float seconds = IrisSeconds) =>
            Instance.IrisOpenRoutine(seconds, Instance.ToCanvas(screenPoint));

        /// <summary>True when a scene change is currently in flight.</summary>
        public static bool Busy => instance != null && instance.transitioning;

        /// <summary>Iris in → black hold → load the level → iris out.</summary>
        public static void GoToLevel(int level, bool fade = false)
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.GoRoutine(() => GameSession.EnterLevel(level), fade));
        }

        public static void GoToTutorial(int tutorialStep = 0, bool fade = false)
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.GoRoutine(() => GameSession.EnterTutorial(tutorialStep), fade));
        }

        /// <summary>Iris in → black hold → load the hub.</summary>
        public static void GoToHub(int fromLevel)
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.GoRoutine(() => GameSession.EnterHub(fromLevel)));
        }

        /// <summary>Restart the current level with a full iris blink.</summary>
        public static void RestartLevelWithIris()
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.GoRoutine(() => LevelManager.Instance.RestartLevel()));
        }

        /// <summary>
        /// The screen is already black (end of the death blast); just load and
        /// let the iris open on the fresh scene.
        /// </summary>
        public static void RestartLevelUnderBlack()
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.UnderBlackRoutine(() => LevelManager.Instance.RestartLevel()));
        }

        /// <summary>
        /// The screen is already covered by the bubble curtain after death;
        /// hold briefly, reload the level, and let the bubbles rise away.
        /// </summary>
        public static void RestartLevelUnderBubbles()
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.UnderBubblesRoutine(() => LevelManager.Instance.RestartLevel()));
        }

        /// <summary>The caller already closed the iris; hold, then load and open.</summary>
        public static void GoToLevelAfterClose(int level)
        {
            var fx = Instance;
            if (fx.transitioning) return;
            fx.StartCoroutine(fx.UnderBlackRoutine(() => GameSession.EnterLevel(level)));
        }

        IEnumerator GoRoutine(Action load, bool fade = false, Vector2? focusScreenPoint = null)
        {
            transitioning = true;
            FindFirstObjectByType<SceneMusic>()?.FadeOut();
            ResetOverlays();
            if (fade)
            {
                yield return FadeToBlack(PalaceFadeSeconds);
                blackout.enabled = true;
                blackout.color = FadeColor;
                iris.enabled = false;
            }
            else
            {
                Vector2? center = focusScreenPoint.HasValue ? ToCanvas(focusScreenPoint.Value) : (Vector2?)null;
                yield return IrisCloseRoutine(IrisSeconds, center);
                blackout.enabled = true;
                blackout.color = IrisColor;
                iris.enabled = false;
            }
            yield return new WaitForSecondsRealtime(BlackHoldSeconds);
            pendingOpen = true;
            pendingFadeOpen = fade;
            load();
        }

        IEnumerator UnderBlackRoutine(Action load)
        {
            transitioning = true;
            ResetOverlays();
            blackout.enabled = true;
            blackout.color = IrisColor;
            iris.enabled = true;
            iris.softEdge = true;
            iris.color = IrisColor;
            iris.center = activeIrisCenter;
            iris.radius = 0f;
            iris.SetVerticesDirty();
            yield return new WaitForSecondsRealtime(BlackHoldSeconds);
            pendingOpen = true;
            load();
        }

        IEnumerator UnderBubblesRoutine(Action load)
        {
            transitioning = true;
            ResetOverlays(keepBubbles: true);
            bubbleBackdrop.enabled = true;
            bubbleBackdrop.color = new Color32(10, 48, 68, 255);
            for (float t = 0f; t < .12f; t += Mathf.Min(Dt, 1f / 30f))
            {
                StepBubblesNoWrap(Mathf.Min(Dt, 1f / 30f), 1f);
                yield return null;
            }
            pendingBubbleOpen = true;
            load();
        }

        void ResetOverlays(bool keepBubbles = false)
        {
            dissolve.enabled = false;
            flash.enabled = false;
            ring.enabled = false;
            blackout.enabled = false;
            if (!keepBubbles)
            {
                bubbleBackdrop.enabled = false;
                if (bubbleGraphic != null) bubbleGraphic.enabled = false;
            }
            HideCard();
            ClearDebris();
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (pendingBubbleOpen)
            {
                pendingBubbleOpen = false;
                StartCoroutine(OpenBubblesOnLoadRoutine());
                return;
            }
            if (!pendingOpen)
            {
                transitioning = false;
                return;
            }
            pendingOpen = false;
            bool fade = pendingFadeOpen;
            pendingFadeOpen = false;
            StartCoroutine(fade ? FadeOpenOnLoadRoutine() : OpenOnLoadRoutine());
        }

        IEnumerator OpenBubblesOnLoadRoutine()
        {
            blackout.enabled = false;
            iris.enabled = false;
            yield return null;
            yield return BubbleOpen(.55f);
            transitioning = false;
        }

        IEnumerator OpenOnLoadRoutine()
        {
            blackout.enabled = false;
            iris.enabled = true;
            iris.softEdge = true;
            iris.color = IrisColor;
            iris.center = activeIrisCenter;
            iris.radius = 0f;
            iris.SetVerticesDirty();
            yield return null;
            yield return IrisOpenRoutine(IrisSeconds, activeIrisCenter);
            transitioning = false;
        }

        IEnumerator FadeOpenOnLoadRoutine()
        {
            iris.enabled = false;
            yield return null;
            Color tint = blackout.color;
            for (float t = 0f; t < PalaceFadeSeconds; t += Dt)
            {
                tint.a = 1f - Mathf.SmoothStep(0f, 1f, t / PalaceFadeSeconds);
                blackout.color = tint;
                yield return null;
            }
            blackout.enabled = false;
            transitioning = false;
        }

        // -------------------------------------------------------- death blast

        /// <summary>Soft fade to solid black after the fish death animation finishes.</summary>
        public IEnumerator FadeToBlack(float seconds = .35f)
        {
            blackout.enabled = true;
            var targetColor = new Color32(5, 8, 10, 255);
            float duration = Mathf.Max(.05f, seconds);
            for (float t = 0f; t < duration; t += Dt)
            {
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duration));
                blackout.color = new Color(targetColor.r / 255f, targetColor.g / 255f, targetColor.b / 255f, alpha);
                yield return null;
            }
            blackout.color = targetColor;
        }

        // -------------------------------------------------------- bubble transition

        public struct BubbleItem
        {
            public float BaseX;
            public float X;
            public float Y;
            public float Speed;
            public float WobbleAmp;
            public float WobbleFreq;
            public float WobblePhase;
            public float Age;
            public float Size;
            public int Frame;
        }

        /// <summary>
        /// Single-wave SpongeBob-style bubble band: spawns a dense cluster of bubbles
        /// below the screen that surges rapidly upward to cover the entire viewport
        /// while the deep-sea teal backdrop fades in behind it (no trailing bubbles).
        /// </summary>
        public IEnumerator BubbleClose(float seconds = .40f)
        {
            float duration = Mathf.Max(.1f, seconds);
            float w = Mathf.Max(RefWidth, canvasRect.rect.width);
            float h = Mathf.Max(RefHeight, canvasRect.rect.height);

            if (bubbleTransitionClip != null && bubbleSfxSource != null)
            {
                var mix = AudioMixConfig.Current;
                bubbleSfxBaseVolume = AudioMixConfig.Scale(mix != null ? mix.bubbleTransition : .55f);
                bubbleSfxSource.Stop();
                bubbleSfxSource.clip = bubbleTransitionClip;
                bubbleSfxSource.volume = bubbleSfxBaseVolume;
                bubbleSfxSource.pitch = UnityEngine.Random.Range(.98f, 1.02f);
                bubbleSfxSource.Play();
            }

            bubbleBackdrop.enabled = true;
            bubbleBackdrop.color = new Color(10f / 255f, 48f / 255f, 68f / 255f, 0f);
            bubbleGraphic.enabled = true;
            bubbleGraphic.alpha = 1f;
            bubbleGraphic.transform.SetAsLastSibling();

            // A cohesive bubble band with organic wavy leading/trailing edges and ragged tail bubbles.
            float bandHeight = h * 1.05f;
            float travel = h + bandHeight * .15f;
            float uniformSpeed = travel / duration;
            float phaseA = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float phaseB = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float phaseC = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float phaseD = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            const int cols = 16;
            int count = bubbles.Length;
            int rows = Mathf.CeilToInt((float)count / cols);
            for (int i = 0; i < count; i++)
            {
                int spriteIdx = UnityEngine.Random.Range(0, 6);
                int colIdx = i % cols;
                int rowIdx = i / cols;
                float col = (colIdx + UnityEngine.Random.Range(.08f, .92f)) / cols;
                float row = (rowIdx + UnityEngine.Random.Range(.05f, .95f)) / rows;
                float baseX = Mathf.Lerp(-w * .54f, w * .54f, col);

                float leadWave = Mathf.Sin(col * 9.5f + phaseA) * 85f + Mathf.Sin(col * 21f + phaseB) * 40f;
                float tailWave = Mathf.Sin(col * 7.2f + phaseC) * 120f + Mathf.Cos(col * 16f + phaseD) * 55f;
                float edgeWave = Mathf.Lerp(tailWave, leadWave, row);
                float extraTail = (row < .22f && UnityEngine.Random.value < .45f)
                    ? -UnityEngine.Random.Range(60f, 220f)
                    : 0f;

                // row=1 is the leading top edge of the band; row=0 is the trailing bottom edge.
                float startY = -h * .5f - 60f - (1f - row) * bandHeight + edgeWave
                             + UnityEngine.Random.Range(-65f, 65f) + extraTail;

                float size = spriteIdx <= 2
                    ? UnityEngine.Random.Range(96f, 205f)
                    : UnityEngine.Random.Range(52f, 128f);

                bubbles[i] = new BubbleItem
                {
                    BaseX = baseX,
                    X = baseX,
                    Y = startY,
                    Speed = uniformSpeed * UnityEngine.Random.Range(.88f, 1.14f),
                    WobbleAmp = UnityEngine.Random.Range(6f, 18f),
                    WobbleFreq = UnityEngine.Random.Range(5f, 9f),
                    WobblePhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                    Age = 0f,
                    Size = size,
                    Frame = spriteIdx,
                };
            }

            for (float t = 0f; t < duration;)
            {
                float dt = Mathf.Min(Dt, 1f / 30f);
                t += dt;
                float k = Mathf.Clamp01(t / duration);
                float bgAlpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - .15f) / .75f));
                bubbleBackdrop.color = new Color(10f / 255f, 48f / 255f, 68f / 255f, bgAlpha);
                StepBubblesNoWrap(dt, 1f);
                yield return null;
            }

            bubbleBackdrop.color = new Color32(10, 48, 68, 255);
            StepBubblesNoWrap(0f, 1f);
        }

        /// <summary>
        /// Finishes sweeping the single bubble band completely off the top of the
        /// screen (with no trailing bubbles), then smoothly fades out the deep-sea
        /// backdrop to reveal the freshly reset level.
        /// </summary>
        public IEnumerator BubbleOpen(float seconds = .65f)
        {
            if (bubbleGraphic == null || !bubbleGraphic.enabled)
            {
                bubbleBackdrop.enabled = false;
                yield break;
            }

            float h = Mathf.Max(RefHeight, canvasRect.rect.height);
            float moveSeconds = Mathf.Max(.1f, seconds * .54f); // ~0.35s
            float fadeSeconds = Mathf.Max(.1f, seconds * .46f); // ~0.30s

            // Ensure every bubble in the band clears past the top edge within moveSeconds.
            float topExitY = h * .5f + 140f;
            for (int i = 0; i < bubbles.Length; i++)
            {
                var b = bubbles[i];
                float remaining = topExitY - b.Y;
                if (remaining > 0f)
                    b.Speed = Mathf.Max(b.Speed, remaining / (moveSeconds * .95f));
                bubbles[i] = b;
            }

            // Phase 1: sweep the bubble band completely off the top edge (no new bubbles follow).
            for (float t = 0f; t < moveSeconds;)
            {
                float dt = Mathf.Min(Dt, 1f / 30f);
                t += dt;
                bubbleBackdrop.color = new Color32(10, 48, 68, 255);
                StepBubblesNoWrap(dt, 1f);
                yield return null;
            }

            bubbleGraphic.enabled = false;

            // Phase 2: after all bubbles have exited the top, fade out the backdrop.
            for (float t = 0f; t < fadeSeconds;)
            {
                float dt = Mathf.Min(Dt, 1f / 30f);
                t += dt;
                float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeSeconds));
                bubbleBackdrop.color = new Color(10f / 255f, 48f / 255f, 68f / 255f, alpha);
                bubbleBackdrop.enabled = alpha > .005f;
                if (bubbleSfxSource != null && bubbleSfxSource.isPlaying)
                    bubbleSfxSource.volume = bubbleSfxBaseVolume * alpha;
                yield return null;
            }

            if (bubbleSfxSource != null) bubbleSfxSource.Stop();
            bubbleBackdrop.enabled = false;
        }

        void StepBubblesNoWrap(float dt, float alpha)
        {
            for (int i = 0; i < bubbles.Length; i++)
            {
                var b = bubbles[i];
                b.Age += dt;
                b.Y += b.Speed * dt;
                b.X = b.BaseX + Mathf.Sin(b.Age * b.WobbleFreq + b.WobblePhase) * b.WobbleAmp;
                bubbles[i] = b;
            }

            bubbleGraphic.alpha = alpha;
            bubbleGraphic.SetVerticesDirty();
        }

        /// <summary>Cold flash, shock ring, diamond-grid shatter and pixel debris.</summary>
        public IEnumerator DeathBlast(Vector2 screenPoint)
        {
            Vector2 focus = ToCanvas(screenPoint);
            dissolve.focus = focus;
            dissolve.progress = 0f;
            dissolve.color = new Color32(5, 8, 10, 255);
            dissolve.enabled = true;
            dissolve.SetVerticesDirty();

            flash.color = new Color(0.84f, 0.96f, 1f, 0f);
            flash.enabled = true;
            ring.enabled = true;
            ring.rectTransform.anchoredPosition = focus;
            ring.rectTransform.localScale = Vector3.one * .25f;
            SpawnDebris(focus, 46);

            float total = .86f;
            for (float t = 0f; t < total; t += Dt)
            {
                float flashK = Mathf.Clamp01(t / .16f);
                flash.color = new Color(0.84f, 0.96f, 1f, (1f - flashK) * .92f);
                flash.enabled = flashK < 1f;

                float ringK = Mathf.Clamp01(t / .44f);
                ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(.25f, 3.6f, EaseOutCubic(ringK));
                ring.color = new Color(1f, 1f, 1f, (1f - ringK) * .92f);
                ring.enabled = ringK < 1f;

                // Let the first death frames read before the grid starts eating
                // the room: the flash owns the first 0.18 s.
                dissolve.progress = EaseOutCubic(Mathf.Clamp01((t - .18f) / .62f));
                dissolve.SetVerticesDirty();

                StepDebris(Dt);
                yield return null;
            }

            dissolve.progress = 1f;
            dissolve.SetVerticesDirty();
            blackout.enabled = true;
            blackout.color = new Color32(5, 8, 10, 255);
            flash.enabled = false;
            ring.enabled = false;
            yield return new WaitForSecondsRealtime(.08f);
            dissolve.enabled = false;
        }

        void SpawnDebris(Vector2 focus, int count)
        {
            var palette = new[]
            {
                new Color32(249, 180, 94, 255), new Color32(232, 129, 58, 255),
                new Color32(255, 224, 174, 255), new Color32(118, 226, 232, 255),
                new Color32(43, 23, 8, 255),
            };
            debrisLayer.SetAsLastSibling();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Bit", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rect = (RectTransform)go.transform;
                rect.SetParent(debrisLayer, false);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                float size = UnityEngine.Random.Range(4f, 11f);
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = focus + UnityEngine.Random.insideUnitCircle * 26f;
                rect.localRotation = Quaternion.Euler(0, 0, UnityEngine.Random.Range(0f, 360f));

                var image = go.GetComponent<Image>();
                image.sprite = MakeSquareSprite();
                image.color = palette[UnityEngine.Random.Range(0, palette.Length)];
                image.raycastTarget = false;

                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float speed = UnityEngine.Random.Range(90f, 380f);
                debris.Add(new Debris
                {
                    Rect = rect, Image = image,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed
                               + new Vector2(0f, UnityEngine.Random.Range(60f, 190f)),
                    Spin = UnityEngine.Random.Range(-520f, 520f),
                    Age = 0f,
                    Life = UnityEngine.Random.Range(.6f, 1.05f),
                    Size = size,
                });
            }
        }

        void StepDebris(float dt)
        {
            for (int i = debris.Count - 1; i >= 0; i--)
            {
                var bit = debris[i];
                bit.Age += dt;
                if (bit.Age >= bit.Life || bit.Rect == null)
                {
                    if (bit.Rect != null) Destroy(bit.Rect.gameObject);
                    debris.RemoveAt(i);
                    continue;
                }
                bit.Velocity += new Vector2(0f, -820f) * dt;
                bit.Rect.anchoredPosition += bit.Velocity * dt;
                bit.Rect.localRotation *= Quaternion.Euler(0, 0, bit.Spin * dt);
                float k = bit.Age / bit.Life;
                bit.Rect.sizeDelta = Vector2.one * bit.Size * (1f - k * .55f);
                var color = bit.Image.color;
                color.a = 1f - k * k;
                bit.Image.color = color;
            }
        }

        void ClearDebris()
        {
            foreach (var bit in debris)
                if (bit.Rect != null) Destroy(bit.Rect.gameObject);
            debris.Clear();
        }

        // ----------------------------------------------------------- clear card

        /// <summary>
        /// Dims and blurs the finished level, reveals the rounded minimal rating card with
        /// sequential tide-pearl animation, and waits for Continue (Enter/Space) or Replay (R).
        /// </summary>
        public IEnumerator ShowClearCard(
            string levelTag,
            LevelRatingResult rating,
            int bestBeads,
            int bestMoves,
            bool isNewRecord,
            string action,
            Action<ClearCardOutcome> onOutcome,
            Action<int> onBeadLit = null)
        {
            yield return CaptureBackdrop();

            EventSystem.current?.SetSelectedGameObject(null);
            cardRoot.gameObject.SetActive(true);
            cardRoot.SetAsLastSibling();
            LocalizedLabel.Set(cardTitle, levelTag);
            LocalizedLabel.Set(cardAction, action + "  ↵");

            // Reset all 3 slots to permanent carved-stone sockets before sequential pearl reveal.
            for (int i = 0; i < cardBeads.Length; i++)
            {
                cardBeads[i].glow.color = Color.clear;
                cardBeads[i].glow.rectTransform.sizeDelta = new Vector2(98f, 98f);
                cardBeads[i].empty.enabled = true;
                cardBeads[i].lit.enabled = false;
                cardBeads[i].lit.rectTransform.localScale = Vector3.one;
            }

            // Populate minimal 3 rows: 步数 / 提示 / 最佳
            SetCardRow(0, "步数", rating.Moves.ToString(), "/ " + rating.ExcellentMoves, valueRightOffset: 134f);
            SetCardRow(1, "提示", rating.Hints.ToString(), "/ " + rating.ExcellentHints, valueRightOffset: 134f);
            SetCardRow(2, "最佳", $"{bestBeads}珠 · {bestMoves}步", "", valueRightOffset: isNewRecord ? 96f : 200f);
            if (cardNewRecordBadge != null) cardNewRecordBadge.SetActive(isNewRecord);

            for (int i = 0; i < cardRows.Length; i++)
                cardRows[i].group.alpha = 0f;

            cardOutcome = null;
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = true;
            cardRoot.localScale = Vector3.one * .88f;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, 0f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, 0f);

            float t = 0f;
            while (t < .26f)
            {
                t += Dt;
                float k = Mathf.Clamp01(t / .26f);
                cardGroup.alpha = k;
                cardRoot.localScale = Vector3.one * Mathf.LerpUnclamped(.88f, 1f, OutBack(k));
                if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, .58f * k);
                if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, .85f * k);
                yield return null;
            }
            cardGroup.alpha = 1f;
            cardRoot.localScale = Vector3.one;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, .58f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, .85f);

            // Fade stat rows in smoothly while lighting earned beads one by one.
            for (int i = 0; i < cardRows.Length; i++)
            {
                var group = cardRows[i].group;
                float lineT = 0f;
                while (lineT < .11f)
                {
                    if (PollCardShortcuts()) break;
                    lineT += Dt;
                    group.alpha = Mathf.Clamp01(lineT / .11f);
                    yield return null;
                }
                group.alpha = 1f;
            }

            var cyanGlow = new Color32(133, 225, 228, 128);
            var goldGlow = new Color32(255, 222, 132, 152);
            int earned = Mathf.Clamp(rating.Beads, 1, cardBeads.Length);
            bool fullScore = earned >= cardBeads.Length;
            Color targetGlow = fullScore ? goldGlow : cyanGlow;
            Vector2 glowSize = fullScore ? new Vector2(108f, 108f) : new Vector2(98f, 98f);

            for (int i = 0; i < earned; i++)
            {
                var bead = cardBeads[i];
                onBeadLit?.Invoke(i);
                bead.lit.enabled = true;
                bead.glow.rectTransform.sizeDelta = glowSize;
                Color stepGlow = (fullScore && i == earned - 1) ? goldGlow : cyanGlow;
                float popT = 0f;
                while (popT < .20f)
                {
                    if (PollCardShortcuts()) break;
                    popT += Dt;
                    float k = Mathf.Clamp01(popT / .20f);
                    bead.lit.rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(.55f, 1f, OutBack(k));
                    bead.glow.color = Color.Lerp(Color.clear, stepGlow, k);
                    if (fullScore && i == earned - 1)
                    {
                        for (int j = 0; j < i; j++)
                            cardBeads[j].glow.color = Color.Lerp(cyanGlow, goldGlow, k);
                    }
                    yield return null;
                }
                bead.lit.rectTransform.localScale = Vector3.one;
                bead.glow.color = stepGlow;
                if (cardOutcome.HasValue) break;
                if (i + 1 < earned)
                    yield return new WaitForSecondsRealtime(.08f);
            }

            // Ensure all rows & earned beads finish visually if player pressed a shortcut early.
            for (int i = 0; i < cardRows.Length; i++) cardRows[i].group.alpha = 1f;
            for (int i = 0; i < earned; i++)
            {
                cardBeads[i].lit.enabled = true;
                cardBeads[i].lit.rectTransform.localScale = Vector3.one;
                cardBeads[i].glow.rectTransform.sizeDelta = glowSize;
                cardBeads[i].glow.color = targetGlow;
            }

            while (!cardOutcome.HasValue)
            {
                PollCardShortcuts();
                yield return null;
            }
            cardGroup.blocksRaycasts = false;
            onOutcome?.Invoke(cardOutcome.Value);
        }

        void SetCardRow(int index, string label, string value, string suffix, float valueRightOffset)
        {
            var row = cardRows[index];
            row.group.gameObject.SetActive(true);
            LocalizedLabel.Set(row.label, label);
            LocalizedLabel.Set(row.value, value);
            row.suffix.text = suffix;
            row.suffix.gameObject.SetActive(!string.IsNullOrEmpty(suffix));
            // Position supersampled value box so its visual right edge lands at valueRightOffset.
            float boxWidth = row.value.rectTransform.sizeDelta.x * row.value.rectTransform.localScale.x;
            row.value.rectTransform.anchoredPosition = new Vector2(Mathf.Round(valueRightOffset - boxWidth * .5f), 0f);
        }

        public void HideClearCard() => HideCard();

        void HideCard()
        {
            if (cardRoot == null) return;
            cardRoot.gameObject.SetActive(false);
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, 0f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, 0f);
        }

        bool PollCardShortcuts()
        {
            if (cardOutcome.HasValue) return true;
            var keyboard = Keyboard.current;
            if (keyboard == null) return false;
            if (keyboard.rKey.wasPressedThisFrame)
            {
                cardOutcome = ClearCardOutcome.Replay;
                return true;
            }
            if (keyboard.enterKey.wasPressedThisFrame ||
                keyboard.numpadEnterKey.wasPressedThisFrame ||
                keyboard.spaceKey.wasPressedThisFrame)
            {
                cardOutcome = ClearCardOutcome.Continue;
                return true;
            }
            return false;
        }

        IEnumerator CaptureBackdrop()
        {
            yield return new WaitForEndOfFrame();
            Texture2D shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
            }
            catch (Exception)
            {
                shot = null;
            }
            if (shot == null) yield break;

            int width = Mathf.Max(1, shot.width / 5);
            int height = Mathf.Max(1, shot.height / 5);
            var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(shot, target);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var small = new Texture2D(width, height, TextureFormat.RGBA32, false);
            small.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            small.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(shot);

            small.filterMode = FilterMode.Bilinear;
            small.wrapMode = TextureWrapMode.Clamp;
            if (blurTexture != null) Destroy(blurTexture);
            blurTexture = small;
            blurImage.texture = blurTexture;
            blurImage.enabled = true;
        }

        // ------------------------------------------------------------ helpers

        public Vector2 ToCanvas(Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out var local);
            return local;
        }

        static float EaseOutCubic(float k)
        {
            k = Mathf.Clamp01(k);
            float inverse = 1f - k;
            return 1f - inverse * inverse * inverse;
        }

        static float OutBack(float k)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            k -= 1f;
            return 1f + c3 * k * k * k + c1 * k * k;
        }

        static Sprite MakeSquareSprite()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) {filterMode = FilterMode.Point};
            texture.SetPixels32(new[] {new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255)});
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 2f);
        }

        static Sprite MakeRing(int size, float thickness)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[size * size];
            float half = (size - 1) * .5f;
            float radius = half * .78f;
            float band = half * thickness;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x - half, dy = y - half;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - Mathf.Abs(distance - radius) / band);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        }

        sealed class Debris
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Spin, Age, Life, Size;
        }
    }

    /// <summary>
    /// The hard-edged circular mask: everything outside a circle is filled, so
    /// animating the radius closes the screen to a point and opens it again.
    /// Built as a mesh, never a scaled texture, so the edge stays crisp.
    /// </summary>
    public sealed class IrisGraphic : MaskableGraphic
    {
        public Vector2 center;
        public float radius;
        internal bool softEdge = true;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            DrawDeathTide(vh, rect);
        }

        void DrawDeathTide(VertexHelper vh, Rect rect)
        {
            const float step = 2f;
            const float feather = 7f;
            float maxCorner = new Vector2(
                rect.width * .5f + Mathf.Abs(center.x),
                rect.height * .5f + Mathf.Abs(center.y)).magnitude;
            if (radius - feather >= maxCorner) return;
            void Strip(float left, float right, float bottom, float top, Color32 tint)
            {
                left = Mathf.Max(left, rect.xMin);
                right = Mathf.Min(right, rect.xMax);
                if (right <= left) return;
                AddQuad(vh, new Vector2(left, bottom), new Vector2(right, bottom),
                    new Vector2(right, top), new Vector2(left, top), tint);
            }

            float HalfWidth(float r, float dy) => r <= dy ? 0f : Mathf.Sqrt(r * r - dy * dy);
            Color32 outerTint = Color.Lerp(color, new Color32(39, 91, 117, 255), .45f);
            Color32 middleTint = new Color32(39, 91, 117, 140);
            Color32 innerTint = new Color32(39, 91, 117, 65);
            for (float y = rect.yMin; y < rect.yMax; y += step)
            {
                float top = Mathf.Min(y + step, rect.yMax);
                float dy = Mathf.Abs((y + top) * .5f - center.y);
                float outer = HalfWidth(radius, dy);
                float middle = HalfWidth(radius - feather / 3f, dy);
                float inner = HalfWidth(radius - feather * 2f / 3f, dy);
                float clear = HalfWidth(radius - feather, dy);
                Strip(rect.xMin, center.x - outer, y, top, color);
                Strip(center.x + outer, rect.xMax, y, top, color);
                Strip(center.x - outer, center.x - middle, y, top, outerTint);
                Strip(center.x + middle, center.x + outer, y, top, outerTint);
                Strip(center.x - middle, center.x - inner, y, top, middleTint);
                Strip(center.x + inner, center.x + middle, y, top, middleTint);
                Strip(center.x - inner, center.x - clear, y, top, innerTint);
                Strip(center.x + clear, center.x + inner, y, top, innerTint);
            }
        }

        static Vector2 RayToRect(Vector2 origin, Vector2 direction, Rect rect)
        {
            float tx = Mathf.Abs(direction.x) < 1e-5f ? float.PositiveInfinity
                : ((direction.x > 0 ? rect.xMax : rect.xMin) - origin.x) / direction.x;
            float ty = Mathf.Abs(direction.y) < 1e-5f ? float.PositiveInfinity
                : ((direction.y > 0 ? rect.yMax : rect.yMin) - origin.y) / direction.y;
            return origin + direction * Mathf.Min(tx, ty);
        }

        static void AddQuad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 color)
        {
            int index = vh.currentVertCount;
            vh.AddVert(a, color, Vector2.zero);
            vh.AddVert(b, color, Vector2.zero);
            vh.AddVert(c, color, Vector2.zero);
            vh.AddVert(d, color, Vector2.zero);
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index, index + 2, index + 3);
        }
    }

    /// <summary>
    /// A grid of 45°-rotated cells that blacken outward from a focus point, used
    /// for the death shatter. Per-cell alpha is computed from the normalised
    /// distance to the focus plus a stable hash, so the front looks hand-broken
    /// rather than like a perfect circle.
    /// </summary>
    public sealed class DiamondGraphic : MaskableGraphic
    {
        public float progress;
        public Vector2 focus;
        const float Half = 27f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (progress <= 0f) return;

            Rect rect = rectTransform.rect;
            float maxDistance = Mathf.Sqrt(rect.width * rect.width + rect.height * rect.height) * .5f;
            int columns = Mathf.CeilToInt(rect.width / (Half * 2f)) + 3;
            int rows = Mathf.CeilToInt(rect.height / (Half * 2f)) + 3;
            Color32 baseColor = color;

            for (int j = -rows; j <= rows; j++)
            for (int i = -columns; i <= columns; i++)
            {
                if (((i + j) & 1) != 0) continue;
                var cell = new Vector2(i * Half, j * Half);
                float distance = Vector2.Distance(cell, focus) / Mathf.Max(1f, maxDistance);
                float jitter = Mathf.Repeat(Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.5453f, 1f);
                float threshold = Mathf.Clamp01(distance * 1.06f + jitter * .10f);
                float alpha = Mathf.Clamp01((progress * 1.14f - threshold) / .10f);
                if (alpha <= 0f) continue;

                if (cell.x + Half < rect.xMin || cell.x - Half > rect.xMax) continue;
                if (cell.y + Half < rect.yMin || cell.y - Half > rect.yMax) continue;
                var a = cell + new Vector2(-Half, 0f);
                var b = cell + new Vector2(0f, Half);
                var c = cell + new Vector2(Half, 0f);
                var d = cell + new Vector2(0f, -Half);

                var tint = new Color32(baseColor.r, baseColor.g, baseColor.b, (byte)(alpha * baseColor.a));
                int index = vh.currentVertCount;
                vh.AddVert(a, tint, Vector2.zero);
                vh.AddVert(b, tint, Vector2.zero);
                vh.AddVert(c, tint, Vector2.zero);
                vh.AddVert(d, tint, Vector2.zero);
                vh.AddTriangle(index, index + 1, index + 2);
                vh.AddTriangle(index, index + 2, index + 3);
            }
        }
    }

    /// <summary>
    /// Renders all full-screen transition bubbles in a single CanvasRenderer mesh
    /// from the 6-frame horizontal spritesheet so 240+ moving bubbles incur zero
    /// UI layout/rebuild overhead.
    /// </summary>
    public sealed class BubbleGraphic : MaskableGraphic
    {
        public Texture sheet;
        public WaterFx.BubbleItem[] items;
        public int count;
        public float alpha;

        public override Texture mainTexture => sheet != null ? sheet : base.mainTexture;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (alpha <= .001f || items == null || count <= 0) return;

            byte a = (byte)(Mathf.Clamp01(alpha) * 255f);
            var tint = new Color32(255, 255, 255, a);
            const float invFrames = 1f / 6f;

            for (int i = 0; i < count; i++)
            {
                var b = items[i];
                float half = b.Size * .5f;
                float x0 = b.X - half;
                float x1 = b.X + half;
                float y0 = b.Y - half;
                float y1 = b.Y + half;
                float u0 = b.Frame * invFrames;
                float u1 = u0 + invFrames;

                int idx = vh.currentVertCount;
                vh.AddVert(new Vector3(x0, y0), tint, new Vector2(u0, 0f));
                vh.AddVert(new Vector3(x0, y1), tint, new Vector2(u0, 1f));
                vh.AddVert(new Vector3(x1, y1), tint, new Vector2(u1, 1f));
                vh.AddVert(new Vector3(x1, y0), tint, new Vector2(u1, 0f));
                vh.AddTriangle(idx, idx + 1, idx + 2);
                vh.AddTriangle(idx, idx + 2, idx + 3);
            }
        }
    }
}
