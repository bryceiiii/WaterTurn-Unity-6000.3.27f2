using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WaterTurn
{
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
        public const float IrisSeconds = .6f;
        public const float BlackHoldSeconds = .3f;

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
        Text cardTitle, cardSubtitle, cardAction;
        readonly (CanvasGroup group, Text label, Text value)[] cardRows =
            new (CanvasGroup group, Text label, Text value)[3];
        bool confirmed;

        bool transitioning;
        bool pendingOpen;
        bool pendingFadeOpen;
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
            iris.color = new Color32(5, 8, 10, 255);

            blackout = FullImage("Blackout", new Color32(5, 8, 10, 255), false).GetComponent<Image>();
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
            var frameSize = new Vector2(556, 376);
            cardRoot.sizeDelta = frameSize;
            cardRoot.anchoredPosition = Vector2.zero;
            cardGroup = cardRoot.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;

            var frame = Resources.Load<Sprite>("Art/ClearCard/panel");
            CardImage("Shadow", new Vector2(4, -9), frameSize, new Color32(3, 14, 23, 125), frame);
            CardImage("Frame", Vector2.zero, frameSize, Color.white, frame).raycastTarget = true;
            CardImage("Stat Inlay", new Vector2(0, -6), new Vector2(468, 139), Color.white,
                Resources.Load<Sprite>("Art/ClearCard/inlay"));

            var font = HubUi.Font;

            var accent = new Color32(133, 225, 228, 255);
            cardTitle = NewText(cardRoot, "Title", "", 36, new Color32(242, 251, 251, 255),
                new Vector2(0, 136), new Vector2(534, 49), TextAnchor.MiddleCenter, FontStyle.Bold, font);
            cardSubtitle = NewText(cardRoot, "Subtitle", "", 17, accent,
                new Vector2(0, 96), new Vector2(534, 27), TextAnchor.MiddleCenter, FontStyle.Bold, font);

            for (int i = 0; i < cardRows.Length; i++)
            {
                float y = 39 - i * 46;
                if (i > 0)
                    CardImage("Divider " + i, new Vector2(0, y + 24), new Vector2(426, 1),
                        new Color32(50, 75, 88, 255));

                var row = new GameObject("Stat " + i, typeof(RectTransform), typeof(CanvasGroup));
                var rowRect = (RectTransform)row.transform;
                rowRect.SetParent(cardRoot, false);
                rowRect.anchoredPosition = new Vector2(0, y);
                var label = NewText(rowRect, "Label", "", 17, new Color32(171, 195, 203, 255),
                    new Vector2(-135, 0), new Vector2(150, 44), TextAnchor.MiddleLeft, FontStyle.Normal, font);
                var value = NewText(rowRect, "Value", "", 18, i == cardRows.Length - 1
                        ? accent : new Color32(234, 247, 248, 255),
                    new Vector2(75, 0), new Vector2(270, 44), TextAnchor.MiddleRight, FontStyle.Bold, font);
                cardRows[i] = (row.GetComponent<CanvasGroup>(), label, value);
            }

            var buttonImage = CardImage("Continue", new Vector2(0, -119), new Vector2(264, 47), Color.white,
                Resources.Load<Sprite>("Art/ClearCard/continue"));
            buttonImage.raycastTarget = true;
            var button = buttonImage.gameObject.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            button.onClick.AddListener(() => confirmed = true);
            InteractionAudio.BindButton(button);
            cardAction = NewText(buttonImage.rectTransform, "Label", "", 17, new Color32(16, 43, 55, 255),
                new Vector2(0, 1), new Vector2(230, 40), TextAnchor.MiddleCenter, FontStyle.Bold, font);

            NewText(cardRoot, "Hint", "Enter / 空格 / 点击继续", 13,
                new Color32(164, 190, 200, 255), new Vector2(0, -163), new Vector2(300, 23),
                TextAnchor.MiddleCenter, FontStyle.Normal, font);

            cardRoot.gameObject.SetActive(false);
        }

        Image CardImage(string name, Vector2 position, Vector2 size, Color color, Sprite sprite = null)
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
            image.raycastTarget = false;
            return image;
        }

        static Text NewText(Transform parent, string name, string value, int size, Color color,
            Vector2 position, Vector2 box, TextAnchor anchor, FontStyle style, Font font)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = box;
            rect.anchoredPosition = position;
            var text = go.GetComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.fontStyle = style;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        // ----------------------------------------------------------- iris

        Vector2 IrisCenter => new Vector2(0f, canvasRect.rect.height / 6f);

        float IrisMaxRadius =>
            Mathf.Sqrt(canvasRect.rect.width * canvasRect.rect.width +
                       canvasRect.rect.height * canvasRect.rect.height) * .5f + 12f;

        IEnumerator IrisCloseRoutine(float seconds)
        {
            iris.enabled = true;
            iris.center = IrisCenter;
            float max = IrisMaxRadius;
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds));
                iris.radius = Mathf.Lerp(max, 0f, k);
                iris.SetVerticesDirty();
                yield return null;
            }
            iris.radius = 0f;
            iris.SetVerticesDirty();
        }

        IEnumerator IrisOpenRoutine(float seconds, RectTransform focus = null)
        {
            blackout.enabled = false;
            iris.enabled = true;
            iris.center = IrisCenter;
            float max = IrisMaxRadius;
            float startRadius = 0f;
            if (focus != null)
            {
                var focusCanvas = focus.GetComponentInParent<Canvas>();
                var camera = focusCanvas != null && focusCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? focusCanvas.worldCamera : null;
                var screen = RectTransformUtility.WorldToScreenPoint(camera, focus.position);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var center);
                iris.center = center;
                var corner = new Vector2(canvasRect.rect.width * .5f + Mathf.Abs(center.x),
                    canvasRect.rect.height * .5f + Mathf.Abs(center.y));
                max = corner.magnitude + 12f;
                startRadius = Mathf.Min(canvasRect.rect.width, canvasRect.rect.height) * .09f;
                for (float t = 0f; t < .24f; t += Dt)
                {
                    iris.radius = startRadius * Mathf.SmoothStep(0f, 1f, t / .24f);
                    iris.SetVerticesDirty();
                    yield return null;
                }
                iris.radius = startRadius;
                iris.SetVerticesDirty();
                for (float t = 0f; t < .35f; t += Dt) yield return null;
            }
            for (float t = 0f; t < seconds; t += Dt)
            {
                float k = EaseOutCubic(Mathf.Clamp01(t / seconds));
                iris.radius = Mathf.Lerp(startRadius, max, k);
                iris.SetVerticesDirty();
                yield return null;
            }
            iris.enabled = false;
        }

        // ------------------------------------------------------ scene routes

        internal IEnumerator DeathTide(Vector2 screenPoint, bool opening)
        {
            Rect rect = canvasRect.rect;
            Vector2 center = ToCanvas(screenPoint);
            center.x = Mathf.Clamp(center.x, rect.xMin, rect.xMax);
            center.y = Mathf.Clamp(center.y, rect.yMin, rect.yMax);
            float max = new Vector2(rect.width * .5f + Mathf.Abs(center.x),
                rect.height * .5f + Mathf.Abs(center.y)).magnitude + 24f;
            iris.center = center;
            iris.softEdge = true;
            iris.color = new Color32(7, 25, 42, 255);
            iris.enabled = true;
            float duration = opening ? .65f : .48f;
            for (float t = 0f; t < duration; t += Dt)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                iris.radius = max * (opening ? k : 1f - k);
                iris.SetVerticesDirty();
                yield return null;
            }
            iris.radius = opening ? max : 0f;
            iris.SetVerticesDirty();
            if (opening)
            {
                iris.enabled = false;
                iris.softEdge = false;
                iris.color = new Color32(5, 8, 10, 255);
            }
        }

        public static IEnumerator Close(float seconds = IrisSeconds) =>
            Instance.IrisCloseRoutine(seconds);

        public static IEnumerator Open(float seconds = IrisSeconds) =>
            Instance.IrisOpenRoutine(seconds);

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

        IEnumerator GoRoutine(Action load, bool fade = false)
        {
            transitioning = true;
            FindFirstObjectByType<SceneMusic>()?.FadeOut();
            ResetOverlays();
            if (fade)
                yield return FadeToBlack(PalaceFadeSeconds);
            else
                yield return IrisCloseRoutine(IrisSeconds);
            blackout.enabled = true;
            blackout.color = new Color32(5, 8, 10, 255);
            iris.enabled = false;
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
            blackout.color = new Color32(5, 8, 10, 255);
            iris.enabled = true;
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
            iris.center = IrisCenter;
            iris.radius = 0f;
            iris.SetVerticesDirty();
            yield return null;
            var game = FindFirstObjectByType<WaterGame>();
            yield return IrisOpenRoutine(IrisSeconds, game != null && !game.hubMode ? game.FishTransform : null);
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
        /// Dims and softens the finished level, then pops the pixel-framed clear card and
        /// fades the result lines in one at a time. Returns once the player
        /// confirms (button, Enter/Space/Esc or a click).
        /// </summary>
        public IEnumerator ShowClearCard(string title, string subtitle, IList<(string label, string value)> stats, string action, float confirmTimeout)
        {
            yield return CaptureBackdrop();

            cardRoot.gameObject.SetActive(true);
            cardRoot.SetAsLastSibling();
            cardTitle.text = title;
            cardSubtitle.text = subtitle;
            cardAction.text = action + "  ↵";
            for (int i = 0; i < cardRows.Length; i++)
            {
                var row = cardRows[i];
                bool used = i < stats.Count;
                row.group.gameObject.SetActive(used);
                if (!used) continue;
                (row.label.text, row.value.text) = stats[i];
                row.group.alpha = 0f;
            }

            confirmed = false;
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = true;
            cardRoot.localScale = Vector3.one * .86f;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, 0f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, 0f);

            float t = 0f;
            while (t < .3f)
            {
                t += Dt;
                float k = Mathf.Clamp01(t / .3f);
                cardGroup.alpha = k;
                cardRoot.localScale = Vector3.one * Mathf.LerpUnclamped(.86f, 1f, OutBack(k));
                if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, .58f * k);
                if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, .85f * k);
                yield return null;
            }
            cardGroup.alpha = 1f;
            cardRoot.localScale = Vector3.one;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, .58f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, .85f);

            for (int i = 0; i < stats.Count && i < cardRows.Length; i++)
            {
                var group = cardRows[i].group;
                float lineT = 0f;
                while (lineT < .16f)
                {
                    lineT += Dt;
                    group.alpha = Mathf.Clamp01(lineT / .16f);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(.04f);
            }

            float waited = 0f;
            while (!confirmed && waited < confirmTimeout)
            {
                if (ConfirmPressed()) confirmed = true;
                waited += Dt;
                yield return null;
            }
            cardGroup.blocksRaycasts = false;
        }

        void HideCard()
        {
            if (cardRoot == null) return;
            cardRoot.gameObject.SetActive(false);
            cardGroup.alpha = 0f;
            cardGroup.blocksRaycasts = false;
            if (dimmer != null) dimmer.color = new Color(.03f, .07f, .08f, 0f);
            if (blurImage != null) blurImage.color = new Color(1f, 1f, 1f, 0f);
        }

        static bool ConfirmPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
                                     keyboard.numpadEnterKey.wasPressedThisFrame ||
                                     keyboard.spaceKey.wasPressedThisFrame ||
                                     keyboard.escapeKey.wasPressedThisFrame))
                return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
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
        internal bool softEdge;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (softEdge)
            {
                DrawDeathTide(vh, rect);
                return;
            }
            float maxRadius = Mathf.Sqrt(rect.width * rect.width + rect.height * rect.height) * .5f + 8f;
            if (radius >= maxRadius) return;

            const int segments = 160;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector2 d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                Vector2 d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Vector2 inner0 = center + d0 * radius;
                Vector2 inner1 = center + d1 * radius;
                Vector2 outer0 = RayToRect(center, d0, rect);
                Vector2 outer1 = RayToRect(center, d1, rect);
                AddQuad(vh, inner0, inner1, outer1, outer0, color);
            }
        }

        void DrawDeathTide(VertexHelper vh, Rect rect)
        {
            const float step = 2f;
            const float feather = 7f;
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
