using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace WaterTurn
{
    /// <summary>
    /// Full-screen reusable video cutscene overlay (opening, ending, etc.).
    /// Loads raw MP4 clips from StreamingAssets so desktop and WebGL builds share
    /// one path, supports background pre-buffering, aspect-fit letterbox on a dark
    /// backdrop, anti-accidental skip, and a smooth black-veil handoff into gameplay.
    /// </summary>
    public sealed class CutsceneOverlay : MonoBehaviour
    {
        public const string OpeningVideoRelativePath = "Video/opening.mp4";

        static readonly Color32 BackdropColor = new Color32(2, 6, 14, 255);
        static readonly Color32 BlackVeilColor = new Color32(5, 8, 10, 255);
        static readonly Color32 HintTextColor = new Color32(224, 240, 246, 255);
        static readonly Color32 HintOutlineColor = new Color32(5, 14, 22, 235);
        static readonly Color32 ProgressTrackColor = new Color32(24, 48, 62, 200);
        static readonly Color32 ProgressFillColor = new Color32(120, 239, 234, 255);

        const int SortingOrder = 4500;
        const float DefaultAspect = 1344f / 768f;
#if (UNITY_WEBGL || UNITY_ANDROID) && !UNITY_EDITOR
        const float PrepareTimeoutSeconds = 10.0f;
        const float StartPlayWaitSeconds = 1.2f;
#else
        const float PrepareTimeoutSeconds = 4.0f;
        const float StartPlayWaitSeconds = 0.6f;
#endif
        const float SkipGuardSeconds = 0.8f;
        const float HoldSkipSeconds = 0.6f;
        const float SecondTapDebounceSeconds = 0.18f;
        const float HintVisibleSeconds = 3.5f;

        static CutsceneOverlay activeInstance;
        public static bool Active => activeInstance != null && activeInstance.isActiveAndEnabled;

        string relativePath;
        VideoPlayer player;
        AudioSource audioSource;
        RenderTexture videoTexture;

        Image backdrop;
        RawImage videoImage;
        AspectRatioFitter aspectFitter;
        Image veil;
        CanvasGroup skipHintGroup;
        Image skipProgressFill;
        RectTransform skipProgressTrack;

        bool prepareStarted;
        bool prepared;
        bool failed;
        bool videoFinished;
        float audioFade = 1f;

        public static CutsceneOverlay Create(string streamingRelativePath)
        {
            if (activeInstance != null)
            {
                Destroy(activeInstance.gameObject);
                activeInstance = null;
            }
            var go = new GameObject("CutsceneOverlay");
            var overlay = go.AddComponent<CutsceneOverlay>();
            overlay.Initialize(streamingRelativePath);
            activeInstance = overlay;
            return overlay;
        }

        void Initialize(string streamingRelativePath)
        {
            relativePath = streamingRelativePath ?? string.Empty;
            BuildUi();
            BuildPlayer();
        }

        void BuildUi()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;

            var root = (RectTransform)transform;

            backdrop = CreateFullImage(root, "Backdrop", BackdropColor);
            backdrop.enabled = false;

            var videoGo = new GameObject("VideoFrame", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RawImage), typeof(AspectRatioFitter));
            var videoRect = (RectTransform)videoGo.transform;
            videoRect.SetParent(root, false);
            videoRect.anchorMin = Vector2.zero;
            videoRect.anchorMax = Vector2.one;
            videoRect.offsetMin = Vector2.zero;
            videoRect.offsetMax = Vector2.zero;
            videoImage = videoGo.GetComponent<RawImage>();
            videoImage.color = Color.white;
            videoImage.raycastTarget = false;
            videoImage.enabled = false;

            aspectFitter = videoGo.GetComponent<AspectRatioFitter>();
            aspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            aspectFitter.aspectRatio = DefaultAspect;

            BuildSkipHint(root);

            veil = CreateFullImage(root, "BlackVeil", BlackVeilColor);
            veil.enabled = false;
        }

        void BuildSkipHint(RectTransform root)
        {
            var container = new GameObject("SkipHint", typeof(RectTransform), typeof(CanvasGroup));
            var rect = (RectTransform)container.transform;
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-34f, 26f);
            rect.sizeDelta = new Vector2(340f, 40f);

            skipHintGroup = container.GetComponent<CanvasGroup>();
            skipHintGroup.alpha = 0f;
            skipHintGroup.interactable = false;
            skipHintGroup.blocksRaycasts = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var labelRect = (RectTransform)labelGo.transform;
            labelRect.SetParent(rect, false);
            labelRect.anchorMin = new Vector2(0f, 0.25f);
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            var label = labelGo.GetComponent<Text>();
            label.font = HubUi.Font;
            LocalizedLabel.Set(label, WebRuntimeBridge.UseTouchControls ? "再次轻触或长按屏幕跳过" : "再按或长按 空格 / Esc 跳过");
            label.fontSize = 16;
            label.color = HintTextColor;
            label.alignment = TextAnchor.MiddleRight;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;

            var outline = labelGo.AddComponent<Outline>();
            outline.effectColor = HintOutlineColor;
            outline.effectDistance = new Vector2(1f, -1f);

            var trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            skipProgressTrack = (RectTransform)trackGo.transform;
            skipProgressTrack.SetParent(rect, false);
            skipProgressTrack.anchorMin = skipProgressTrack.anchorMax = skipProgressTrack.pivot = new Vector2(1f, 0f);
            skipProgressTrack.anchoredPosition = new Vector2(0f, 2f);
            skipProgressTrack.sizeDelta = new Vector2(188f, 3f);
            var trackImage = trackGo.GetComponent<Image>();
            trackImage.color = ProgressTrackColor;
            trackImage.raycastTarget = false;

            var fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var fillRect = (RectTransform)fillGo.transform;
            fillRect.SetParent(skipProgressTrack, false);
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            skipProgressFill = fillGo.GetComponent<Image>();
            skipProgressFill.color = ProgressFillColor;
            skipProgressFill.raycastTarget = false;
        }

        void BuildPlayer()
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.loop = false;
            audioSource.priority = 128;

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.source = VideoSource.Url;
            player.renderMode = VideoRenderMode.RenderTexture;

#if (UNITY_WEBGL || UNITY_ANDROID) && !UNITY_EDITOR
            player.audioOutputMode = VideoAudioOutputMode.Direct;
#else
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioSource);
#endif

            player.prepareCompleted += OnPrepareCompleted;
            player.loopPointReached += OnLoopPointReached;
            player.errorReceived += OnErrorReceived;
        }

        static Image CreateFullImage(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static string ResolveStreamingUrl(string path, out bool missingOnDisk)
        {
            missingOnDisk = false;
            string normalized = path.Replace('\\', '/').TrimStart('/');
#if (UNITY_WEBGL || UNITY_ANDROID) && !UNITY_EDITOR
            string baseUrl = Application.streamingAssetsPath.TrimEnd('/');
            return baseUrl + "/" + normalized;
#else
            string fullPath = Path.Combine(Application.streamingAssetsPath, normalized);
            if (!File.Exists(fullPath))
            {
                missingOnDisk = true;
                return string.Empty;
            }
            return new Uri(fullPath).AbsoluteUri;
#endif
        }

        /// <summary>
        /// Starts decoding the first frame in the background while the screen is still
        /// covered (e.g. during the start title's water-melt animation).
        /// </summary>
        public void BeginPrepare()
        {
            if (prepareStarted || player == null) return;
            prepareStarted = true;

            if (WebRuntimeBridge.IsWeChatMiniGame)
            {
                // Local StreamingAssets MP4 is excluded from the WeChat MiniGame subpackage;
                // skip cleanly so startup transitions straight into the Chapter Hall without delay.
                failed = true;
                return;
            }

            string url = ResolveStreamingUrl(relativePath, out bool missing);
            if (missing || string.IsNullOrEmpty(url))
            {
                Debug.LogWarning($"[CutsceneOverlay] Video not found in StreamingAssets: {relativePath}");
                failed = true;
                return;
            }

            player.url = url;
            player.Prepare();
        }

        void OnPrepareCompleted(VideoPlayer source)
        {
            int width = source.width > 0 ? (int)source.width : 1344;
            int height = source.height > 0 ? (int)source.height : 768;
            ReleaseRenderTexture();

            videoTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "CutsceneRenderTexture",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            videoTexture.Create();

            source.targetTexture = videoTexture;
            if (videoImage != null) videoImage.texture = videoTexture;
            if (aspectFitter != null && height > 0) aspectFitter.aspectRatio = width / (float)height;
            prepared = true;
        }

        void OnLoopPointReached(VideoPlayer source) => videoFinished = true;

        void OnErrorReceived(VideoPlayer source, string message)
        {
            Debug.LogWarning($"[CutsceneOverlay] Video error ({relativePath}): {message}");
            failed = true;
        }

        void ApplyAudioVolume()
        {
            var mix = AudioMixConfig.Current;
            float baseGain = mix != null ? mix.cutscene : AudioMixConfig.DefaultCutsceneVolume;
            float volume = Mathf.Clamp01(audioFade * baseGain * AudioMixConfig.MusicVolume);
#if (UNITY_WEBGL || UNITY_ANDROID) && !UNITY_EDITOR
            if (player != null && player.isPrepared)
                player.SetDirectAudioVolume(0, volume);
#else
            if (audioSource != null)
                audioSource.volume = volume;
#endif
        }

        void SetVeilAlpha(float alpha)
        {
            if (veil == null) return;
            Color c = BlackVeilColor;
            c.a = Mathf.Clamp01(alpha);
            veil.color = c;
            veil.enabled = c.a > 0.001f;
        }

        void SetSkipProgress(float progress)
        {
            if (skipProgressFill == null) return;
            var rect = skipProgressFill.rectTransform;
            rect.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }

        public IEnumerator PlayAndReveal(
            float fadeInSeconds = 0.4f,
            float audioFadeInSeconds = 2.0f,
            float endFadeOutSeconds = 1.0f,
            float skipFadeOutSeconds = 0.35f,
            float blackHoldSeconds = 0.5f,
            float revealFadeSeconds = 0.85f,
            bool allowSkip = true,
            Action onBlackHoldEntered = null,
            Action onRevealStarted = null)
        {
            BeginPrepare();

            // Hold opaque dark veil until the video has buffered its first frame.
            backdrop.enabled = true;
            SetVeilAlpha(1f);

            float waitElapsed = 0f;
            while (!prepared && !failed && waitElapsed < PrepareTimeoutSeconds)
            {
                waitElapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!prepared) failed = true;

            if (!failed)
            {
                videoFinished = false;
                videoImage.enabled = true;
                audioFade = 0f;
                ApplyAudioVolume();
                player.Play();

                // Wait up to a few frames for playback to actually tick so fade-in never exposes an empty frame.
                float startWait = 0f;
                while (!player.isPlaying && !failed && !videoFinished && startWait < StartPlayWaitSeconds)
                {
                    startWait += Time.unscaledDeltaTime;
                    yield return null;
                }

                double duration = player.length;
                float elapsed = 0f;
                bool skipped = false;
                bool hintShown = false;
                float hintShownAt = -10f;
                float hintHideTimer = 0f;
                float hintAlpha = 0f;
                float holdTime = 0f;

                while (!failed && !videoFinished && !skipped)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    elapsed += dt;

                    float fadeInFactor = fadeInSeconds > 0f
                        ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeInSeconds))
                        : 1f;

                    // Audio rides its own, slower ease-in so the cutscene score never
                    // pops in at full level. Squaring the smoothstep keeps the first
                    // beat near-silent before it swells up.
                    float audioIn = audioFadeInSeconds > 0f
                        ? Mathf.Clamp01(elapsed / audioFadeInSeconds)
                        : 1f;
                    float audioGain = Mathf.SmoothStep(0f, 1f, audioIn);
                    audioGain *= audioGain;

                    float endFadeOut = 0f;
                    if (duration > 0.5 && endFadeOutSeconds > 0f)
                    {
                        double remaining = duration - player.time;
                        if (remaining <= endFadeOutSeconds)
                        {
                            float p = Mathf.Clamp01(1f - (float)(remaining / endFadeOutSeconds));
                            endFadeOut = Mathf.SmoothStep(0f, 1f, p);
                        }
                    }

                    SetVeilAlpha(Mathf.Max(1f - fadeInFactor, endFadeOut));
                    audioFade = audioGain * (1f - endFadeOut);
                    ApplyAudioVolume();

                    if (allowSkip && elapsed >= SkipGuardSeconds && endFadeOut < 0.85f)
                    {
                        var kb = Keyboard.current;
                        var mouse = Mouse.current;
                        bool skipPressed = MobileControls.Tapped || kb != null && (kb.escapeKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
                        bool skipHeld = MobileControls.Held || kb != null && (kb.escapeKey.isPressed || kb.spaceKey.isPressed);
                        bool anyInput = skipPressed || (kb != null && kb.anyKey.wasPressedThisFrame) ||
                                        (mouse != null && mouse.leftButton.wasPressedThisFrame);

                        if (!hintShown)
                        {
                            if (skipPressed || anyInput)
                            {
                                hintShown = true;
                                hintShownAt = elapsed;
                                hintHideTimer = HintVisibleSeconds;
                            }
                        }
                        else
                        {
                            if (skipPressed && elapsed - hintShownAt >= SecondTapDebounceSeconds)
                                skipped = true;
                            else if (anyInput)
                                hintHideTimer = HintVisibleSeconds;
                        }

                        if (skipHeld && !skipped)
                        {
                            hintShown = true;
                            hintHideTimer = HintVisibleSeconds;
                            holdTime += dt;
                            if (holdTime >= HoldSkipSeconds)
                                skipped = true;
                        }
                        else
                        {
                            holdTime = Mathf.MoveTowards(holdTime, 0f, dt * 3f);
                        }

                        if (hintShown)
                        {
                            hintHideTimer -= dt;
                            if (hintHideTimer <= 0f && holdTime <= 0.001f)
                                hintShown = false;
                        }
                    }
                    else
                    {
                        holdTime = Mathf.MoveTowards(holdTime, 0f, dt * 4f);
                        hintShown = false;
                    }

                    float targetHintAlpha = hintShown ? (1f - endFadeOut) : 0f;
                    hintAlpha = Mathf.MoveTowards(hintAlpha, targetHintAlpha, dt * (hintShown ? 5f : 2.5f));
                    if (skipHintGroup != null) skipHintGroup.alpha = hintAlpha;
                    SetSkipProgress(holdTime / HoldSkipSeconds);

                    if (elapsed > 0.35f && !player.isPlaying)
                        break;
                    if (duration > 0.5 && elapsed > duration + 1.5)
                        break;

                    yield return null;
                }

                // Finish fading cleanly to pure black (covers skips or early decoder stop).
                float startVeil = veil.enabled ? veil.color.a : 0f;
                float startAudio = audioFade;
                float startHint = skipHintGroup != null ? skipHintGroup.alpha : 0f;
                float finishSeconds = skipped ? skipFadeOutSeconds : Mathf.Max(0.08f, (1f - startVeil) * 0.35f);
                if (startVeil < 0.999f || startAudio > 0.001f || startHint > 0.001f)
                {
                    for (float t = 0f; t < finishSeconds; t += Time.unscaledDeltaTime)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / finishSeconds));
                        SetVeilAlpha(Mathf.Lerp(startVeil, 1f, k));
                        audioFade = Mathf.Lerp(startAudio, 0f, k);
                        ApplyAudioVolume();
                        if (skipHintGroup != null) skipHintGroup.alpha = Mathf.Lerp(startHint, 0f, k);
                        yield return null;
                    }
                }
            }

            // Pure black hold: tear down video layer and let caller set up the landing scene underneath.
            SetVeilAlpha(1f);
            audioFade = 0f;
            ApplyAudioVolume();
            if (skipHintGroup != null) skipHintGroup.alpha = 0f;
            if (player != null && player.isPlaying) player.Stop();
            videoImage.enabled = false;
            backdrop.enabled = false;

            onBlackHoldEntered?.Invoke();

            float hold = failed ? Mathf.Min(blackHoldSeconds, 0.2f) : blackHoldSeconds;
            if (hold > 0f)
                yield return new WaitForSecondsRealtime(hold);

            onRevealStarted?.Invoke();

            if (revealFadeSeconds > 0f)
            {
                for (float t = 0f; t < revealFadeSeconds; t += Time.unscaledDeltaTime)
                {
                    float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / revealFadeSeconds));
                    SetVeilAlpha(a);
                    yield return null;
                }
            }

            SetVeilAlpha(0f);
            Destroy(gameObject);
        }

        void ReleaseRenderTexture()
        {
            if (player != null) player.targetTexture = null;
            if (videoImage != null) videoImage.texture = null;
            if (videoTexture != null)
            {
                videoTexture.Release();
                Destroy(videoTexture);
                videoTexture = null;
            }
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepareCompleted;
                player.loopPointReached -= OnLoopPointReached;
                player.errorReceived -= OnErrorReceived;
                if (player.isPlaying) player.Stop();
            }
            ReleaseRenderTexture();
            if (activeInstance == this) activeInstance = null;
        }
    }
}
