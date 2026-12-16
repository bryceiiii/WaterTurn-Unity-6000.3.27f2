using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Cinematic bottom subtitle renderer: full-width soft deep-sea gradient mist
    /// (no hard rectangular frame), crisp 32 px pixel typography with silent
    /// jitter-free typewriter reveal, feathered accent hairline, and optional inline
    /// animated pixel keycap (e.g. the W keycap for Chapter 00 guidance).
    /// Reusable for opening narration, chapter cues, and the ending line.
    /// </summary>
    public sealed class StorySubtitleOverlay : MonoBehaviour
    {
        public readonly struct Line
        {
            public readonly string Prefix;
            public readonly string Suffix;
            public readonly int KeycapIndex;
            public readonly Key KeycapKey;
            public readonly float HoldSeconds;
            public readonly Color32 TextColor;
            public readonly Color32 AccentColor;

            public bool HasKeycap => KeycapIndex >= 0;

            public Line(
                string text,
                float holdSeconds,
                Color32 textColor,
                Color32 accentColor)
            {
                Prefix = text ?? string.Empty;
                Suffix = string.Empty;
                KeycapIndex = -1;
                KeycapKey = Key.None;
                HoldSeconds = holdSeconds;
                TextColor = textColor;
                AccentColor = accentColor;
            }

            public Line(
                string prefix,
                int keycapIndex,
                Key keycapKey,
                string suffix,
                float holdSeconds,
                Color32 textColor,
                Color32 accentColor)
            {
                Prefix = prefix ?? string.Empty;
                Suffix = suffix ?? string.Empty;
                KeycapIndex = keycapIndex;
                KeycapKey = keycapKey;
                HoldSeconds = holdSeconds;
                TextColor = textColor;
                AccentColor = accentColor;
            }
        }

        const int FontSize = 32;
        const float TextCenterY = 84f;
        const float RuleY = 54f;
        const float ScrimHeightFraction = 0.27f;
        const float KeycapSize = 42f;
        const float KeycapSideGap = 10f;
        const float CharsPerSecond = 18f;

        static readonly Color32 ScrimBaseColor = new Color32(2, 9, 18, 255);
        static readonly Color32 OutlineColor = new Color32(3, 10, 18, 240);
        static readonly Color32 ShadowColor = new Color32(1, 5, 11, 210);

        static StorySubtitleOverlay activeInstance;

        CanvasGroup scrimGroup;
        Texture2D scrimTexture;
        Texture2D ruleTexture;
        RectTransform rootRect;

        public static StorySubtitleOverlay Create(Transform canvasParent)
        {
            if (activeInstance != null)
            {
                Destroy(activeInstance.gameObject);
                activeInstance = null;
            }
            var go = new GameObject("StorySubtitleOverlay", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvasParent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var overlay = go.AddComponent<StorySubtitleOverlay>();
            overlay.Build();
            activeInstance = overlay;
            return overlay;
        }

        void Build()
        {
            rootRect = (RectTransform)transform;

            scrimTexture = BuildVerticalMistTexture(128);
            ruleTexture = BuildHorizontalFeatherTexture(128);

            var scrimGo = new GameObject("OceanMistScrim", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(RawImage), typeof(CanvasGroup));
            var scrimRect = (RectTransform)scrimGo.transform;
            scrimRect.SetParent(rootRect, false);
            scrimRect.anchorMin = Vector2.zero;
            scrimRect.anchorMax = new Vector2(1f, ScrimHeightFraction);
            scrimRect.offsetMin = Vector2.zero;
            scrimRect.offsetMax = Vector2.zero;

            var scrimImage = scrimGo.GetComponent<RawImage>();
            scrimImage.texture = scrimTexture;
            scrimImage.color = Color.white;
            scrimImage.raycastTarget = false;

            scrimGroup = scrimGo.GetComponent<CanvasGroup>();
            scrimGroup.alpha = 0f;
            scrimGroup.interactable = false;
            scrimGroup.blocksRaycasts = false;
        }

        static Texture2D BuildVerticalMistTexture(int height)
        {
            var tex = new Texture2D(2, height, TextureFormat.RGBA32, false)
            {
                name = "SubtitleMistGrad",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[2 * height];
            for (int y = 0; y < height; y++)
            {
                // y = 0 is bottom of screen, y = height - 1 is top of scrim band.
                float t = y / (float)(height - 1);
                float falloff = Mathf.Pow(1f - t, 2.15f);
                byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(falloff * 0.88f));
                var c = new Color32(ScrimBaseColor.r, ScrimBaseColor.g, ScrimBaseColor.b, alpha);
                pixels[y * 2] = c;
                pixels[y * 2 + 1] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static Texture2D BuildHorizontalFeatherTexture(int width)
        {
            var tex = new Texture2D(width, 2, TextureFormat.RGBA32, false)
            {
                name = "SubtitleRuleGrad",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * 2];
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float arch = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.6f);
                byte alpha = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(arch));
                var c = new Color32(255, 255, 255, alpha);
                pixels[x] = c;
                pixels[width + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        public IEnumerator PlaySequence(Line[] lines, Func<bool> shouldDismiss = null, float gapBetweenLines = 0.26f)
        {
            if (lines == null || lines.Length == 0)
            {
                Destroy(gameObject);
                yield break;
            }

            // Fade in the bottom deep-sea mist once; keep it steady across all lines.
            const float scrimInSeconds = 0.38f;
            for (float t = 0f; t < scrimInSeconds; t += Time.unscaledDeltaTime)
            {
                if (shouldDismiss != null && shouldDismiss()) break;
                scrimGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / scrimInSeconds));
                yield return null;
            }
            if (shouldDismiss == null || !shouldDismiss())
                scrimGroup.alpha = 1f;

            for (int i = 0; i < lines.Length; i++)
            {
                if (shouldDismiss != null && shouldDismiss()) break;
                // A language switch changes both text width and the typewriter character count.
                bool wasEnglish;
                do
                {
                    wasEnglish = LocalizedLabel.English;
                    yield return PlaySingleLine(lines[i], () =>
                        wasEnglish != LocalizedLabel.English || shouldDismiss?.Invoke() == true);
                }
                while (wasEnglish != LocalizedLabel.English && shouldDismiss?.Invoke() != true);
                if (i + 1 < lines.Length && gapBetweenLines > 0f)
                {
                    for (float t = 0f; t < gapBetweenLines; t += Time.unscaledDeltaTime)
                    {
                        if (shouldDismiss != null && shouldDismiss()) break;
                        yield return null;
                    }
                }
            }

            // Softly dissolve the bottom mist.
            float startScrim = scrimGroup.alpha;
            float scrimOutSeconds = (shouldDismiss != null && shouldDismiss()) ? 0.28f : 0.55f;
            if (startScrim > 0.001f)
            {
                for (float t = 0f; t < scrimOutSeconds; t += Time.unscaledDeltaTime)
                {
                    scrimGroup.alpha = Mathf.Lerp(startScrim, 0f,
                        Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / scrimOutSeconds)));
                    yield return null;
                }
            }
            Destroy(gameObject);
        }

        IEnumerator PlaySingleLine(Line line, Func<bool> shouldDismiss)
        {
            var holder = new GameObject("SubtitleLine", typeof(RectTransform), typeof(CanvasGroup));
            var holderRect = (RectTransform)holder.transform;
            holderRect.SetParent(rootRect, false);
            holderRect.anchorMin = holderRect.anchorMax = holderRect.pivot = new Vector2(0.5f, 0f);
            holderRect.anchoredPosition = Vector2.zero;
            holderRect.sizeDelta = new Vector2(1100f, 140f);

            var lineGroup = holder.GetComponent<CanvasGroup>();
            lineGroup.alpha = 1f;
            lineGroup.interactable = false;
            lineGroup.blocksRaycasts = false;

            string prefix = LocalizedLabel.Translate(line.Prefix);
            string suffix = LocalizedLabel.Translate(line.Suffix);
            Text prefixText = CreateStyledText(holderRect, "Prefix", prefix, line.TextColor);
            Text suffixText = null;
            MaskableGraphic keycapImage = null;
            Texture2D keycapTex = line.HasKeycap ? TutorialKeycaps.Texture : null;
            bool useKeycap = line.HasKeycap && (WebRuntimeBridge.UseTouchControls || keycapTex != null);

            float contentWidth;
            if (useKeycap)
            {
                float prefixW = prefixText.preferredWidth;
                suffixText = CreateStyledText(holderRect, "Suffix", suffix, line.TextColor);
                float suffixW = suffixText.preferredWidth;

                keycapImage = TutorialKeycaps.CreateAdaptive(holderRect, "InlineKeycap",
                    Vector2.zero, KeycapSize, line.KeycapIndex, keycapTex);
                var keyRect = keycapImage.rectTransform;
                float keyWidth = Mathf.Max(KeycapSize, keyRect.sizeDelta.x);

                contentWidth = prefixW + KeycapSideGap + keyWidth + KeycapSideGap + suffixW;
                float cursor = -contentWidth * 0.5f;

                prefixText.rectTransform.sizeDelta = new Vector2(prefixW + 8f, 48f);
                prefixText.rectTransform.anchoredPosition = new Vector2(cursor + prefixW * 0.5f, TextCenterY);
                cursor += prefixW + KeycapSideGap;

                keyRect.anchorMin = keyRect.anchorMax = new Vector2(0.5f, 0f);
                keyRect.pivot = new Vector2(0.5f, 0.5f);
                keyRect.anchoredPosition = new Vector2(cursor + keyWidth * 0.5f, TextCenterY);
                TutorialKeycaps.TintAdaptive(keycapImage, new Color(1f, 1f, 1f, 0f));
                keyRect.localScale = Vector3.one * 0.55f;
                cursor += keyWidth + KeycapSideGap;

                suffixText.rectTransform.sizeDelta = new Vector2(suffixW + 8f, 48f);
                suffixText.rectTransform.anchoredPosition = new Vector2(cursor + suffixW * 0.5f, TextCenterY);
            }
            else
            {
                string combined = line.HasKeycap
                    ? prefix + "W" + suffix
                    : prefix;
                prefixText.text = combined;
                contentWidth = prefixText.preferredWidth;
                prefixText.rectTransform.sizeDelta = new Vector2(contentWidth + 16f, 48f);
                prefixText.rectTransform.anchoredPosition = new Vector2(0f, TextCenterY);
            }

            float available = rootRect.rect.width * 0.92f;
            if (available > 0f && contentWidth > available)
                holderRect.localScale = Vector3.one * (available / contentWidth);

            // Feathered luminous hairline anchored just below the text.
            float ruleWidth = Mathf.Clamp(contentWidth * 0.72f, 180f, 520f);
            var ruleGo = new GameObject("AccentRule", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            var ruleRect = (RectTransform)ruleGo.transform;
            ruleRect.SetParent(holderRect, false);
            ruleRect.anchorMin = ruleRect.anchorMax = ruleRect.pivot = new Vector2(0.5f, 0f);
            ruleRect.anchoredPosition = new Vector2(0f, RuleY);
            ruleRect.sizeDelta = new Vector2(ruleWidth, 2f);
            ruleRect.localScale = new Vector3(0.15f, 1f, 1f);
            var ruleImage = ruleGo.GetComponent<RawImage>();
            ruleImage.texture = ruleTexture;
            ruleImage.color = new Color32(line.AccentColor.r, line.AccentColor.g, line.AccentColor.b, 0);
            ruleImage.raycastTarget = false;

            // Initialize masked (zero visible chars) without shifting layout.
            string prefixSource = prefixText.text;
            string suffixSource = suffixText != null ? suffixText.text : string.Empty;
            int prefixLen = prefixSource.Length;
            int suffixLen = suffixSource.Length;
            int keyStep = useKeycap ? 1 : 0;
            int totalSteps = Mathf.Max(1, prefixLen + keyStep + suffixLen);

            prefixText.text = MaskRichText(prefixSource, 0);
            if (suffixText != null) suffixText.text = MaskRichText(suffixSource, 0);

            float revealDuration = totalSteps / (LocalizedLabel.English ? 36f : CharsPerSecond);
            float keycapPopElapsed = -1f;
            float elapsed = 0f;
            int lastShown = -1;

            // Phase 1: Silent typewriter reveal + expanding hairline + spring-in keycap.
            while (elapsed < revealDuration)
            {
                if (shouldDismiss != null && shouldDismiss()) break;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                elapsed += dt;

                int shown = Mathf.Clamp(Mathf.FloorToInt(elapsed * CharsPerSecond) + 1, 0, totalSteps);
                if (shown != lastShown)
                {
                    lastShown = shown;
                    int pShown = Mathf.Min(shown, prefixLen);
                    prefixText.text = MaskRichText(prefixSource, pShown);

                    if (useKeycap && shown > prefixLen && keycapPopElapsed < 0f)
                        keycapPopElapsed = 0f;

                    if (suffixText != null)
                    {
                        int sShown = Mathf.Max(0, shown - prefixLen - keyStep);
                        suffixText.text = MaskRichText(suffixSource, sShown);
                    }
                }

                float ruleProgress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Min(0.45f, revealDuration)));
                ruleRect.localScale = new Vector3(Mathf.Lerp(0.15f, 1f, ruleProgress), 1f, 1f);
                ruleImage.color = new Color32(line.AccentColor.r, line.AccentColor.g, line.AccentColor.b,
                    (byte)Mathf.RoundToInt(line.AccentColor.a * ruleProgress));

                UpdateInlineKeycap(keycapImage, line, ref keycapPopElapsed, dt);
                yield return null;
            }

            if (shouldDismiss == null || !shouldDismiss())
            {
                prefixText.text = prefixSource;
                if (suffixText != null) suffixText.text = suffixSource;
                if (useKeycap && keycapPopElapsed < 0f) keycapPopElapsed = 0f;
                ruleRect.localScale = Vector3.one;
                ruleImage.color = line.AccentColor;

                // Phase 2: Hold full line while continuing live keycap response.
                for (float t = 0f; t < line.HoldSeconds; t += Time.unscaledDeltaTime)
                {
                    if (shouldDismiss != null && shouldDismiss()) break;
                    UpdateInlineKeycap(keycapImage, line, ref keycapPopElapsed, Time.unscaledDeltaTime);
                    yield return null;
                }
            }

            // Phase 3: Smooth fade-out.
            bool early = shouldDismiss != null && shouldDismiss();
            float fadeOutSeconds = early ? 0.26f : 0.55f;
            float startAlpha = lineGroup.alpha;
            for (float t = 0f; t < fadeOutSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeOutSeconds));
                lineGroup.alpha = Mathf.Lerp(startAlpha, 0f, k);
                UpdateInlineKeycap(keycapImage, line, ref keycapPopElapsed, Time.unscaledDeltaTime);
                yield return null;
            }

            Destroy(holder);
        }

        static Text CreateStyledText(RectTransform parent, string name, string content, Color32 color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1000f, 48f);

            var text = go.GetComponent<Text>();
            text.font = HubUi.Font;
            text.text = content;
            text.fontSize = FontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.useGraphicAlpha = true;

            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = ShadowColor;
            shadow.effectDistance = new Vector2(0f, -3f);
            shadow.useGraphicAlpha = true;

            return text;
        }

        static string MaskRichText(string source, int visibleChars)
        {
            if (string.IsNullOrEmpty(source) || visibleChars >= source.Length) return source;
            if (visibleChars <= 0) return "<color=#00000000>" + source + "</color>";
            return source.Substring(0, visibleChars) + "<color=#00000000>" + source.Substring(visibleChars) + "</color>";
        }

        static void UpdateInlineKeycap(MaskableGraphic keycapImage, Line line, ref float popElapsed, float dt)
        {
            if (keycapImage == null || popElapsed < 0f) return;
            popElapsed += dt;

            const float popDuration = 0.24f;
            float p = Mathf.Clamp01(popElapsed / popDuration);
            float scale = p < 0.65f
                ? Mathf.Lerp(0.55f, 1.14f, Mathf.SmoothStep(0f, 1f, p / 0.65f))
                : Mathf.Lerp(1.14f, 1.0f, Mathf.SmoothStep(0f, 1f, (p - 0.65f) / 0.35f));

            bool pressed = line.KeycapKey != Key.None &&
                Keyboard.current != null && Keyboard.current[line.KeycapKey].isPressed;
            if (p >= 1f && !pressed)
            {
                float pulse = 0.5f - 0.5f * Mathf.Cos((popElapsed - popDuration) * 4.2f);
                scale = Mathf.Lerp(1.0f, 1.08f, pulse);
            }

            keycapImage.rectTransform.localScale = Vector3.one * scale;
            TutorialKeycaps.SetAdaptiveFrame(keycapImage, line.KeycapIndex, pressed);
            TutorialKeycaps.TintAdaptive(keycapImage, new Color(1f, 1f, 1f, Mathf.Clamp01(p * 1.6f)));
        }

        void OnDestroy()
        {
            if (scrimTexture != null)
            {
                Destroy(scrimTexture);
                scrimTexture = null;
            }
            if (ruleTexture != null)
            {
                Destroy(ruleTexture);
                ruleTexture = null;
            }
            if (activeInstance == this) activeInstance = null;
        }
    }
}
