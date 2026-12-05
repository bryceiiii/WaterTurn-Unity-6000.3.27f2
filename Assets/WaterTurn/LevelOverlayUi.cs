using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Minimal in-level UI built directly onto the existing GameHud Canvas:
    /// - Persistent top-right semi-transparent cluster: [Z 撤销] [R 重开] [?]
    /// - Transient level entry banner (number + name, fades out automatically)
    /// - Transient first-time new-mechanism tutorial card (icon + explanation, fades out)
    /// - Top-right 3-stage Hint dropdown (never centered, never blocks the board;
    ///   Stage 1 mechanism icons + focus -> Stage 2 intermediate goal -> Stage 3 live solver next move)
    /// - Esc Pause Menu (level title, controls guide, resume, restart, return to Tidal Hall)
    /// </summary>
    internal sealed class LevelOverlayUi
    {
        static readonly Color32 GlassBg = new Color32(12, 29, 39, 178);
        static readonly Color32 GlassSolid = new Color32(11, 27, 37, 240);
        static readonly Color32 CardInset = new Color32(18, 42, 54, 212);
        static readonly Color32 BorderTint = new Color32(94, 168, 178, 130);
        static readonly Color32 AccentCyan = new Color32(126, 238, 232, 255);
        static readonly Color32 AccentAmber = new Color32(255, 206, 134, 255);
        static readonly Color32 PaperText = new Color32(236, 247, 248, 255);
        static readonly Color32 MutedText = new Color32(174, 204, 211, 255);
        static readonly Color32 BtnIdle = new Color32(22, 52, 65, 224);
        static readonly Color32 BtnPrimary = new Color32(34, 96, 106, 245);
        static readonly Color32 BtnDanger = new Color32(72, 42, 46, 235);

        const float HintWidth = 332f;
        const float SolverTimeoutSeconds = 0.65f;
        const int SolverMaxNodes = 25000;

        readonly MonoBehaviour host;
        readonly Transform canvasRoot;
        readonly Sprite rounded;
        readonly InteractionAudio audio;
        readonly Action onUndoClick;
        readonly Action onRestartClick;
        readonly Action onReturnHubClick;
        readonly Action onSkipTutorialClick;
        readonly Action<PointerEventData> onUndoDown;
        readonly Action<PointerEventData> onUndoExit;
        readonly Action<PointerEventData> onUndoUp;
        readonly Func<Position> getLivePosition;
        readonly Func<Level> getCurrentLevel;
        readonly Func<LevelBoard> getBoardView;
        readonly Func<int> getLevelIndex;
        readonly Func<bool> getIsTutorial;
        readonly Func<int> getTutorialStep;

        RectTransform topRightBar;
        Button undoButton;
        Button restartButton;
        Button hintButton;
        CanvasGroup hintButtonGroup;
        Image hintButtonBg;
        Outline hintButtonGlow;
        CanvasGroup undoButtonGroup;

        // Subtle one-shot breathing glow on the ? icon
        Coroutine hintGlowRoutine;
        bool hintGlowConsumed;

        // Transient level entry banner
        RectTransform entryBanner;
        CanvasGroup entryGroup;
        Text entryTitle;
        Text entryChapter;
        Coroutine entryRoutine;

        // Transient new-mechanism toast
        RectTransform mechanismToast;
        CanvasGroup mechanismToastGroup;
        Coroutine mechanismToastRoutine;

        // Transient one-time "按 H 打开提示" callout under ? from Level 2+
        RectTransform hintCallout;
        CanvasGroup hintCalloutGroup;
        Coroutine hintCalloutRoutine;

        // 3-stage Hint dropdown (top-right, below ? button)
        RectTransform hintPanel;
        CanvasGroup hintPanelGroup;
        Text hintHeaderText;
        RectTransform hintContentRoot;
        RectTransform stage2Section;
        RectTransform stage3Section;
        RectTransform stage3Body;
        Button hintAdvanceButton;
        Text hintAdvanceLabel;
        int hintStage; // 0 = closed, 1..3 = open stage
        Coroutine solverRoutine;
        bool hintContentBuiltForLevel;
        int hintBuiltLevelIndex = -1;

        // Pause menu overlay
        RectTransform pauseOverlay;
        CanvasGroup pauseGroup;
        Text pauseLevelTitle;
        Text pauseChapterTitle;

        public bool IsHintOpen => hintPanel != null && hintPanel.gameObject.activeSelf;
        public bool IsPauseOpen => pauseOverlay != null && pauseOverlay.gameObject.activeSelf;
        public bool IsAnyOverlayOpen => IsHintOpen || IsPauseOpen;
        public Button UndoButton => undoButton;

        public LevelOverlayUi(
            MonoBehaviour host,
            Transform canvasRoot,
            Sprite rounded,
            InteractionAudio audio,
            Func<Level> getCurrentLevel,
            Func<LevelBoard> getBoardView,
            Func<Position> getLivePosition,
            Func<int> getLevelIndex,
            Func<bool> getIsTutorial,
            Func<int> getTutorialStep,
            Action onUndoClick,
            Action<PointerEventData> onUndoDown,
            Action<PointerEventData> onUndoExit,
            Action<PointerEventData> onUndoUp,
            Action onRestartClick,
            Action onReturnHubClick,
            Action onSkipTutorialClick)
        {
            this.host = host;
            this.canvasRoot = canvasRoot;
            this.rounded = rounded;
            this.audio = audio;
            this.getCurrentLevel = getCurrentLevel;
            this.getBoardView = getBoardView;
            this.getLivePosition = getLivePosition;
            this.getLevelIndex = getLevelIndex;
            this.getIsTutorial = getIsTutorial;
            this.getTutorialStep = getTutorialStep;
            this.onUndoClick = onUndoClick;
            this.onUndoDown = onUndoDown;
            this.onUndoExit = onUndoExit;
            this.onUndoUp = onUndoUp;
            this.onRestartClick = onRestartClick;
            this.onReturnHubClick = onReturnHubClick;
            this.onSkipTutorialClick = onSkipTutorialClick;

            BuildTopRightBar();
            BuildEntryBanner();
            BuildHintDropdown();
            BuildPauseMenu();
            audio?.BindButtons(topRightBar);
            audio?.BindButtons(pauseOverlay);
        }

        public void OnLevelLoaded()
        {
            CloseHint();
            ClosePause();
            StopHintGlow();
            hintGlowConsumed = false;
            hintContentBuiltForLevel = false;
            hintBuiltLevelIndex = -1;
            ApplyTutorialHintOpacity();
            ShowEntryBanner();
            ShowFirstTimeMechanismToast();
            ShowFirstTimeHintCallout();
        }

        public void RefreshUndoInteractable(bool canUndo)
        {
            if (undoButton != null) undoButton.interactable = canUndo;
            if (undoButtonGroup != null) undoButtonGroup.alpha = canUndo ? 0.86f : 0.42f;
        }

        public void OnBoardStateChanged()
        {
            // If hint was somehow open when state changed, close it cleanly so stage 3 never shows stale data.
            if (IsHintOpen) CloseHint();
        }

        public void TriggerGentleHintGlowOnce()
        {
            if (hintGlowConsumed || IsAnyOverlayOpen || hintButtonGlow == null) return;
            hintGlowConsumed = true;
            StopHintGlow();
            hintGlowRoutine = host.StartCoroutine(PlaySingleHintGlow());
        }

        public void ToggleHint()
        {
            ClearSelection();
            if (IsPauseOpen) return;
            if (IsHintOpen) CloseHint();
            else OpenHint();
        }

        public void OpenHint()
        {
            ClearSelection();
            if (IsPauseOpen) return;
            DismissMechanismToastImmediately();
            DismissHintCalloutImmediately();
            StopHintGlow();

            var level = getCurrentLevel();
            if (level == null) return;

            int idx = getLevelIndex();
            if (!hintContentBuiltForLevel || hintBuiltLevelIndex != idx)
                RebuildHintContent(idx, level, getBoardView());

            hintStage = 1;
            ApplyHintStageVisibility();
            hintPanel.gameObject.SetActive(true);
            hintPanel.SetAsLastSibling();
            if (topRightBar != null) topRightBar.SetAsLastSibling();
            ApplyHintButtonVisual(active: true);
        }

        public void CloseHint()
        {
            ClearSelection();
            StopSolver();
            hintStage = 0;
            if (hintPanel != null) hintPanel.gameObject.SetActive(false);
            ApplyHintButtonVisual(active: false);
        }

        public void OpenPause()
        {
            ClearSelection();
            if (IsHintOpen) CloseHint();
            DismissMechanismToastImmediately();
            DismissHintCalloutImmediately();
            var level = getCurrentLevel();
            int idx = getLevelIndex();
            int tutStep = Mathf.Max(0, getTutorialStep != null ? getTutorialStep() : 0);
            if (pauseLevelTitle != null && level != null)
            {
                pauseLevelTitle.text = getIsTutorial()
                    ? $"{tutStep + 1:00} / {GameSession.TutorialCount}  {level.Name}"
                    : idx >= Campaign.VisibleLevels
                        ? "EX  " + level.Name
                        : (idx + 1).ToString("00") + "  " + level.Name;
            }
            if (pauseChapterTitle != null)
                pauseChapterTitle.text = getIsTutorial()
                    ? $"开局教程 · {tutStep + 1} / {GameSession.TutorialCount}"
                    : Campaign.Chapters[Campaign.Chapter(idx)];
            pauseOverlay.gameObject.SetActive(true);
            pauseOverlay.SetAsLastSibling();
        }

        public void ClosePause()
        {
            ClearSelection();
            if (pauseOverlay != null) pauseOverlay.gameObject.SetActive(false);
        }

        // ----------------------------------------------------------- top-right bar

        void BuildTopRightBar()
        {
            topRightBar = NewAnchoredRect(canvasRoot, "TopRightControls",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -18f), new Vector2(216f, 38f));

            // Right-to-left with crisp 8px spacing: [Z 撤销] (78)  [R 重开] (78)  [?] (38)
            undoButton = BuildCornerButton(topRightBar, "Btn_Undo", "Z", "撤销",
                new Vector2(-132f, 0f), new Vector2(78f, 36f), () =>
                {
                    ClearSelection();
                    onUndoClick?.Invoke();
                });
            undoButtonGroup = undoButton.gameObject.AddComponent<CanvasGroup>();
            var trigger = undoButton.gameObject.AddComponent<EventTrigger>();
            AddPointerEvent(trigger, EventTriggerType.PointerDown, onUndoDown);
            AddPointerEvent(trigger, EventTriggerType.PointerExit, onUndoExit);
            AddPointerEvent(trigger, EventTriggerType.PointerUp, onUndoUp);

            restartButton = BuildCornerButton(topRightBar, "Btn_Restart", "R", "重开",
                new Vector2(-46f, 0f), new Vector2(78f, 36f), () =>
                {
                    ClearSelection();
                    onRestartClick?.Invoke();
                });

            // Question-mark icon button (?)
            var qRect = NewAnchoredRect(topRightBar, "Btn_Hint",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, new Vector2(38f, 36f));
            hintButtonBg = qRect.gameObject.AddComponent<Image>();
            hintButtonBg.sprite = rounded;
            hintButtonBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            hintButtonBg.color = GlassBg;
            hintButtonGlow = qRect.gameObject.AddComponent<Outline>();
            hintButtonGlow.effectColor = BorderTint;
            hintButtonGlow.effectDistance = new Vector2(1.5f, 1.5f);
            hintButtonGroup = qRect.gameObject.AddComponent<CanvasGroup>();

            hintButton = qRect.gameObject.AddComponent<Button>();
            hintButton.targetGraphic = hintButtonBg;
            ConfigureButtonTransition(hintButton);
            hintButton.onClick.AddListener(ToggleHint);

            var qText = HubUi.NewText(qRect, "QuestionMark", "?", 21, AccentCyan,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(36f, 34f));
            qText.fontStyle = FontStyle.Bold;
            AddShadowOutline(qText);
        }

        Button BuildCornerButton(RectTransform parent, string name, string keyLabel, string actionLabel,
            Vector2 anchoredRightOffset, Vector2 size, Action onClick)
        {
            var rect = NewAnchoredRect(parent, name,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                anchoredRightOffset, size);
            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = GlassBg;

            var border = rect.gameObject.AddComponent<Outline>();
            border.effectColor = BorderTint;
            border.effectDistance = new Vector2(1f, 1f);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            ConfigureButtonTransition(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            // Small key badge on the left
            var keyBg = HubUi.NewImage(rect, "KeyBadge", new Vector2(-size.x * .5f + 16f, 0f),
                new Vector2(20f, 20f), rounded, new Color32(28, 66, 80, 230));
            keyBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            var keyTxt = HubUi.NewText(keyBg.rectTransform, "Key", keyLabel, 13, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(20f, 20f));
            keyTxt.fontStyle = FontStyle.Bold;

            var cap = HubUi.NewText(rect, "Label", actionLabel, 14, PaperText,
                TextAnchor.MiddleCenter, new Vector2(11f, 0f), new Vector2(44f, 28f));
            AddShadowOutline(cap);
            return btn;
        }

        void ApplyTutorialHintOpacity()
        {
            ApplyHintButtonVisual(active: false);
        }

        void ApplyHintButtonVisual(bool active)
        {
            if (hintButtonGroup == null || hintButtonBg == null || hintButtonGlow == null) return;
            bool tutorial = getIsTutorial != null && getIsTutorial();
            hintButtonGroup.alpha = active ? 1f : (tutorial ? 0.26f : 0.84f);
            hintButtonBg.color = active ? BtnPrimary : GlassBg;
            hintButtonGlow.effectColor = active ? AccentCyan : BorderTint;
        }

        void StopHintGlow()
        {
            if (hintGlowRoutine != null)
            {
                host.StopCoroutine(hintGlowRoutine);
                hintGlowRoutine = null;
            }
            if (hintButtonGlow != null)
                hintButtonGlow.effectDistance = new Vector2(1.5f, 1.5f);
            ApplyHintButtonVisual(IsHintOpen);
        }

        IEnumerator PlaySingleHintGlow()
        {
            const float duration = 1.6f;
            float baseAlpha = (getIsTutorial != null && getIsTutorial()) ? 0.26f : 0.84f;
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (IsAnyOverlayOpen) break;
                float k = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                if (hintButtonGroup != null)
                    hintButtonGroup.alpha = Mathf.Lerp(baseAlpha, 1f, k * .85f);
                if (hintButtonGlow != null)
                {
                    hintButtonGlow.effectColor = Color32.Lerp(BorderTint, AccentCyan, k);
                    float dist = Mathf.Lerp(1.5f, 3.2f, k);
                    hintButtonGlow.effectDistance = new Vector2(dist, dist);
                }
                yield return null;
            }
            hintGlowRoutine = null;
            if (hintButtonGlow != null) hintButtonGlow.effectDistance = new Vector2(1.5f, 1.5f);
            ApplyHintButtonVisual(IsHintOpen);
        }

        // ----------------------------------------------------------- entry banner

        void BuildEntryBanner()
        {
            entryBanner = NewAnchoredRect(canvasRoot, "LevelEntryBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(280f, 44f));
            entryGroup = entryBanner.gameObject.AddComponent<CanvasGroup>();
            entryGroup.interactable = false;
            entryGroup.blocksRaycasts = false;

            var bg = entryBanner.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(10, 26, 35, 196);
            bg.raycastTarget = false;

            var outline = entryBanner.gameObject.AddComponent<Outline>();
            outline.effectColor = BorderTint;
            outline.effectDistance = new Vector2(1f, 1f);

            entryTitle = HubUi.NewText(entryBanner, "Title", "", 18, PaperText,
                TextAnchor.MiddleCenter, new Vector2(0f, 5f), new Vector2(260f, 24f));
            AddShadowOutline(entryTitle);

            entryChapter = HubUi.NewText(entryBanner, "Chapter", "", 11, AccentCyan,
                TextAnchor.MiddleCenter, new Vector2(0f, -12f), new Vector2(260f, 16f));
            entryBanner.gameObject.SetActive(false);
        }

        void ShowEntryBanner()
        {
            if (entryRoutine != null) host.StopCoroutine(entryRoutine);
            var level = getCurrentLevel();
            if (level == null || entryBanner == null) return;
            int idx = getLevelIndex();
            int tutStep = Mathf.Max(0, getTutorialStep != null ? getTutorialStep() : 0);
            entryTitle.text = getIsTutorial()
                ? $"{tutStep + 1:00} / {GameSession.TutorialCount}  {level.Name}"
                : idx >= Campaign.VisibleLevels
                    ? "EX  " + level.Name
                    : (idx + 1).ToString("00") + "  " + level.Name;
            entryChapter.text = getIsTutorial()
                ? $"开局教程 · {tutStep + 1} / {GameSession.TutorialCount}"
                : Campaign.Chapters[Campaign.Chapter(idx)];
            entryRoutine = host.StartCoroutine(AnimateTransientBanner(entryBanner, entryGroup, 0.25f, 1.85f, 0.55f));
        }

        // ----------------------------------------------------------- first-time mechanism toast

        void ShowFirstTimeMechanismToast()
        {
            DismissMechanismToastImmediately();
            if (getIsTutorial != null && getIsTutorial()) return;
            var level = getCurrentLevel();
            if (level == null) return;

            int seen = PlayerPrefs.GetInt(GameSession.SeenMechanismsKey, 0);
            var unseen = LevelHints.CollectUnseenMechanisms(level, seen, out int updatedMask);
            if (unseen.Count == 0) return;

            PlayerPrefs.SetInt(GameSession.SeenMechanismsKey, updatedMask);
            PlayerPrefs.Save();

            // Show at most 2 new mechanisms per toast to stay unobtrusive below the board.
            int count = Mathf.Min(unseen.Count, 2);
            float rowH = 38f;
            float pad = 12f;
            float totalH = pad * 2f + count * rowH + (count > 1 ? 6f : 0f);
            float width = 430f;

            mechanismToast = NewAnchoredRect(canvasRoot, "NewMechanismToast",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(width, totalH));
            mechanismToastGroup = mechanismToast.gameObject.AddComponent<CanvasGroup>();
            mechanismToastGroup.interactable = false;
            mechanismToastGroup.blocksRaycasts = false;

            var bg = mechanismToast.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(10, 26, 36, 224);
            bg.raycastTarget = false;
            var border = mechanismToast.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(114, 218, 214, 155);
            border.effectDistance = new Vector2(1.2f, 1.2f);

            var board = getBoardView();
            float y = totalH * .5f - pad - rowH * .5f;
            for (int i = 0; i < count; i++)
            {
                var spec = unseen[i];
                var row = HubUi.NewRect(mechanismToast, "Row_" + i, new Vector2(0f, y),
                    new Vector2(width - 20f, rowH));
                var icon = LevelHints.CreateMechanismIcon(row, spec.Kind, 32f, board, rounded);
                icon.anchoredPosition = new Vector2(-(width - 20f) * .5f + 18f, 0f);

                var label = HubUi.NewText(row, "Desc", spec.Name + "：" + spec.Description, 13, PaperText,
                    TextAnchor.MiddleLeft, new Vector2(20f, 0f), new Vector2(width - 68f, rowH));
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.lineSpacing = 1.1f;
                y -= rowH + 6f;
            }

            mechanismToastRoutine = host.StartCoroutine(
                AnimateTransientBanner(mechanismToast, mechanismToastGroup, 0.30f, 4.4f, 0.65f, destroyOnEnd: true));
        }

        public void DismissMechanismToastSoon()
        {
            if (mechanismToast == null || mechanismToastGroup == null) return;
            if (mechanismToastRoutine != null) host.StopCoroutine(mechanismToastRoutine);
            mechanismToastRoutine = host.StartCoroutine(FadeOutAndDestroyToast());
        }

        void DismissMechanismToastImmediately()
        {
            if (mechanismToastRoutine != null)
            {
                host.StopCoroutine(mechanismToastRoutine);
                mechanismToastRoutine = null;
            }
            if (mechanismToast != null)
            {
                UnityEngine.Object.Destroy(mechanismToast.gameObject);
                mechanismToast = null;
                mechanismToastGroup = null;
            }
        }

        void ShowFirstTimeHintCallout()
        {
            DismissHintCalloutImmediately();
            if (getIsTutorial != null && getIsTutorial()) return;
            if (PlayerPrefs.GetInt(GameSession.HintCalloutSeenKey, 0) != 0) return;

            PlayerPrefs.SetInt(GameSession.HintCalloutSeenKey, 1);
            PlayerPrefs.Save();

            hintCallout = NewAnchoredRect(canvasRoot, "HintKeyCallout",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -62f), new Vector2(138f, 30f));
            hintCalloutGroup = hintCallout.gameObject.AddComponent<CanvasGroup>();
            hintCalloutGroup.interactable = false;
            hintCalloutGroup.blocksRaycasts = false;

            var bg = hintCallout.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(10, 26, 36, 220);
            bg.raycastTarget = false;
            var border = hintCallout.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(114, 218, 214, 155);
            border.effectDistance = new Vector2(1f, 1f);

            var txt = HubUi.NewText(hintCallout, "Caption", "按 H 打开提示", 12, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(126f, 26f));
            AddShadowOutline(txt);

            hintCalloutRoutine = host.StartCoroutine(
                AnimateTransientBanner(hintCallout, hintCalloutGroup, 0.25f, 3.4f, 0.55f, destroyOnEnd: true));
        }

        void DismissHintCalloutImmediately()
        {
            if (hintCalloutRoutine != null)
            {
                host.StopCoroutine(hintCalloutRoutine);
                hintCalloutRoutine = null;
            }
            if (hintCallout != null)
            {
                UnityEngine.Object.Destroy(hintCallout.gameObject);
                hintCallout = null;
                hintCalloutGroup = null;
            }
        }

        IEnumerator FadeOutAndDestroyToast()
        {
            float start = mechanismToastGroup != null ? mechanismToastGroup.alpha : 0f;
            const float fade = 0.25f;
            for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
            {
                if (mechanismToastGroup != null)
                    mechanismToastGroup.alpha = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / fade));
                yield return null;
            }
            DismissMechanismToastImmediately();
        }

        IEnumerator AnimateTransientBanner(RectTransform target, CanvasGroup group,
            float fadeIn, float hold, float fadeOut, bool destroyOnEnd = false)
        {
            if (target == null || group == null) yield break;
            target.gameObject.SetActive(true);
            group.alpha = 0f;
            for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
            {
                if (group == null) yield break;
                group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeIn));
                yield return null;
            }
            if (group != null) group.alpha = 1f;
            for (float t = 0f; t < hold; t += Time.unscaledDeltaTime) yield return null;
            for (float t = 0f; t < fadeOut; t += Time.unscaledDeltaTime)
            {
                if (group == null) yield break;
                group.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / fadeOut));
                yield return null;
            }
            if (destroyOnEnd)
            {
                if (target != null) UnityEngine.Object.Destroy(target.gameObject);
                if (target == mechanismToast)
                {
                    mechanismToast = null;
                    mechanismToastGroup = null;
                    mechanismToastRoutine = null;
                }
                else if (target == hintCallout)
                {
                    hintCallout = null;
                    hintCalloutGroup = null;
                    hintCalloutRoutine = null;
                }
            }
            else if (target != null)
            {
                group.alpha = 0f;
                target.gameObject.SetActive(false);
            }
        }

        // ----------------------------------------------------------- 3-stage Hint dropdown

        void BuildHintDropdown()
        {
            hintPanel = NewAnchoredRect(canvasRoot, "HintDropdown",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -66f), new Vector2(HintWidth, 180f));
            hintPanelGroup = hintPanel.gameObject.AddComponent<CanvasGroup>();

            var bg = hintPanel.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = GlassSolid;
            bg.raycastTarget = true;

            var border = hintPanel.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(102, 188, 194, 165);
            border.effectDistance = new Vector2(1.4f, 1.4f);

            var vlg = hintPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 10, 10);
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = hintPanel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Header row
            var header = CreateLayoutRow(hintPanel, "Header", 24f, 8f);
            var badge = HubUi.NewImage(header, "Badge", Vector2.zero, new Vector2(22f, 22f),
                rounded, BtnPrimary);
            badge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            AddLayoutSize(badge.gameObject, 22f, 22f, flexibleWidth: 0f);
            var q = HubUi.NewText(badge.rectTransform, "Q", "?", 14, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(22f, 22f));
            q.fontStyle = FontStyle.Bold;

            hintHeaderText = CreateFlowText(header, "Title", "提示 · 1 / 3", 15, AccentCyan,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(hintHeaderText.gameObject, 120f, 22f, flexibleWidth: 1f);

            var closeBtn = CreateInlineButton(header, "Close", "×", 16, new Color32(28, 56, 68, 220),
                PaperText, 26f, 22f, CloseHint);
            AddLayoutSize(closeBtn.gameObject, 26f, 22f, flexibleWidth: 0f);

            // Dynamic content container
            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            hintContentRoot = (RectTransform)contentGo.transform;
            hintContentRoot.SetParent(hintPanel, false);
            var contentLayout = contentGo.GetComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 8f;
            contentLayout.childAlignment = TextAnchor.UpperLeft;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            // Footer advance button
            hintAdvanceButton = CreateInlineButton(hintPanel, "AdvanceHint", "展开中间目标 (2/3)", 13,
                BtnPrimary, PaperText, HintWidth - 28f, 32f, AdvanceHintStage);
            AddLayoutSize(hintAdvanceButton.gameObject, HintWidth - 28f, 32f, flexibleWidth: 1f);
            hintAdvanceLabel = hintAdvanceButton.GetComponentInChildren<Text>(true);

            var footerHint = CreateFlowText(hintPanel, "KeyCue", "按 H / Esc 收起提示", 11, MutedText,
                TextAnchor.MiddleCenter, FontStyle.Normal);
            AddLayoutSize(footerHint.gameObject, HintWidth - 28f, 16f, flexibleWidth: 1f);

            audio?.BindButtons(hintPanel);
            hintPanel.gameObject.SetActive(false);
        }

        void RebuildHintContent(int levelIndex, Level level, LevelBoard board)
        {
            for (int i = hintContentRoot.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(hintContentRoot.GetChild(i).gameObject);

            // ----- Stage 1: Visual Goal + Mechanism Icon Cards + Observation Focus -----
            var stage1 = CreateSectionCard(hintContentRoot, "Stage1", "① 观察与机制");

            // Visual Goal strip: [Fish] → ([Pearl] →) [Exit]  目标文字
            var goalRow = CreateLayoutRow(stage1, "GoalRow", 32f, 6f);
            AddIconBox(goalRow, LevelHints.FishSprite(), 26f);
            AddMiniArrow(goalRow, "→");
            if (level.Pearl >= 0)
            {
                var pIcon = LevelHints.CreateMechanismIcon(goalRow, MechanismKind.Pearl, 26f, board, rounded);
                AddLayoutSize(pIcon.gameObject, 26f, 26f, flexibleWidth: 0f);
                AddMiniArrow(goalRow, "→");
            }
            AddIconBox(goalRow, LevelHints.ExitSprite(), 26f);
            var goalText = CreateFlowText(goalRow, "GoalText",
                level.Pearl >= 0 ? "先取珍珠，再送小鱼进出口" : "送小鱼到达出口",
                13, PaperText, TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(goalText.gameObject, 120f, 28f, flexibleWidth: 1f);

            // Mechanism rows: [Mechanism Sprite Icon] + concise rule text
            var mechanisms = LevelHints.CollectMechanisms(level);
            for (int i = 0; i < mechanisms.Count; i++)
            {
                var spec = mechanisms[i];
                string fullDesc = spec.Name + "：" + spec.Description;
                float rowH = fullDesc.Length > 26 ? 44f : 34f;
                var mRow = CreateLayoutRow(stage1, "Mech_" + spec.Kind, rowH, 8f);
                var icon = LevelHints.CreateMechanismIcon(mRow, spec.Kind, 30f, board, rounded);
                AddLayoutSize(icon.gameObject, 30f, 30f, flexibleWidth: 0f);
                var desc = CreateFlowText(mRow, "Desc", fullDesc,
                    12, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal);
                desc.lineSpacing = 1.12f;
                AddLayoutSize(desc.gameObject, 180f, rowH, flexibleWidth: 1f);
            }

            // Stage 1 observation cue
            var focus = CreateFlowText(stage1, "Focus", LevelHints.GetStage1Focus(levelIndex, level),
                13, PaperText, TextAnchor.UpperLeft, FontStyle.Normal);
            focus.lineSpacing = 1.2f;

            // ----- Stage 2: Intermediate Objective -----
            stage2Section = CreateSectionCard(hintContentRoot, "Stage2", "② 中间目标");
            var goal2 = CreateFlowText(stage2Section, "Goal2", LevelHints.GetStage2Goal(levelIndex, level),
                13, PaperText, TextAnchor.UpperLeft, FontStyle.Normal);
            goal2.lineSpacing = 1.22f;

            // ----- Stage 3: Live Solver Next Move -----
            stage3Section = CreateSectionCard(hintContentRoot, "Stage3", "③ 当前局面下一步");
            var bodyGo = new GameObject("SolverBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stage3Body = (RectTransform)bodyGo.transform;
            stage3Body.SetParent(stage3Section, false);
            var bodyLayout = bodyGo.GetComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 6f;
            bodyLayout.childAlignment = TextAnchor.UpperLeft;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            hintContentBuiltForLevel = true;
            hintBuiltLevelIndex = levelIndex;
        }

        void AdvanceHintStage()
        {
            ClearSelection();
            if (!IsHintOpen || hintStage >= 3) return;
            hintStage++;
            ApplyHintStageVisibility();
            if (hintStage == 3) StartLiveSolverForStage3();
        }

        void ApplyHintStageVisibility()
        {
            if (hintHeaderText != null)
                hintHeaderText.text = $"提示 · {hintStage} / 3";
            if (stage2Section != null)
                stage2Section.gameObject.SetActive(hintStage >= 2);
            if (stage3Section != null)
                stage3Section.gameObject.SetActive(hintStage >= 3);

            if (hintAdvanceButton != null)
            {
                bool canAdvance = hintStage < 3;
                hintAdvanceButton.gameObject.SetActive(canAdvance);
                if (canAdvance && hintAdvanceLabel != null)
                    hintAdvanceLabel.text = hintStage == 1 ? "展开中间目标 (2/3)" : "推演当前下一步 (3/3)";
            }

            if (hintStage < 3) StopSolver();
            ForceHintLayoutRebuild();
        }

        void StartLiveSolverForStage3()
        {
            StopSolver();
            ClearStage3Body();

            var level = getCurrentLevel();
            var snapshot = getLivePosition();
            if (level == null || snapshot == null)
            {
                RenderStage3DeadEnd("无法读取当前局面，建议按 Z 撤销或按 R 重开。");
                return;
            }

            if (Puzzle.Won(level, snapshot))
            {
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 13, AccentCyan,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                AddLayoutSize(done.gameObject, 240f, 22f, flexibleWidth: 1f);
                ForceHintLayoutRebuild();
                return;
            }

            var searching = CreateFlowText(stage3Body, "Searching", "正在推演当前局面…", 13, MutedText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(searching.gameObject, 240f, 22f, flexibleWidth: 1f);
            ForceHintLayoutRebuild();

            solverRoutine = host.StartCoroutine(SolveCurrentPositionRoutine(level, snapshot));
        }

        IEnumerator SolveCurrentPositionRoutine(Level level, Position snapshot)
        {
            float deadline = Time.realtimeSinceStartup + SolverTimeoutSeconds;
            int expanded = 0;
            string foundRoute = null;
            bool timedOut = false;

            foreach (string route in Puzzle.SearchRoutes(level, level.Exit, snapshot, stopAtOtherExits: false))
            {
                if (!IsHintOpen || getLivePosition() != snapshot)
                {
                    solverRoutine = null;
                    yield break;
                }
                if (route != null)
                {
                    foundRoute = route;
                    break;
                }
                expanded++;
                if (expanded >= SolverMaxNodes || Time.realtimeSinceStartup >= deadline)
                {
                    timedOut = true;
                    break;
                }
                if (expanded % 40 == 0) yield return null;
            }

            solverRoutine = null;
            if (!IsHintOpen || getLivePosition() != snapshot) yield break;

            ClearStage3Body();
            if (foundRoute != null && foundRoute.Length > 0)
            {
                RenderStage3NextMove((Move)(foundRoute[0] - '0'));
            }
            else if (foundRoute != null)
            {
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 13, AccentCyan,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                AddLayoutSize(done.gameObject, 240f, 22f, flexibleWidth: 1f);
            }
            else if (timedOut)
            {
                RenderStage3DeadEnd("当前局面较复杂，推演超时。建议按 Z 撤销几步，或按 R 重开本关。");
            }
            else
            {
                RenderStage3DeadEnd("当前局面已无解。建议按 Z 撤销上一步，或按 R 重开本关。");
            }

            ForceHintLayoutRebuild();
        }

        void RenderStage3NextMove(Move nextMove)
        {
            var row = CreateLayoutRow(stage3Body, "MoveRow", 42f, 10f);

            int keycapIndex = nextMove == Move.TurnLeft ? 0
                : nextMove == Move.Turn ? 1
                : nextMove == Move.Up ? 3
                : nextMove == Move.Left ? 4
                : nextMove == Move.Down ? 5
                : 6; // Right = D (index 6)

            var tex = TutorialKeycaps.Texture;
            if (tex != null)
            {
                var capHolder = HubUi.NewRect(row, "Keycap", Vector2.zero, new Vector2(40f, 40f));
                AddLayoutSize(capHolder.gameObject, 40f, 40f, flexibleWidth: 0f);
                TutorialKeycaps.Create(capHolder, "Cap", Vector2.zero, 40f, keycapIndex, tex);
            }

            string symbol, label;
            switch (nextMove)
            {
                case Move.Up: symbol = "↑"; label = "向上游一格 (W / ↑)"; break;
                case Move.Right: symbol = "→"; label = "向右游一格 (D / →)"; break;
                case Move.Down: symbol = "↓"; label = "向下游一格 (S / ↓)"; break;
                case Move.Left: symbol = "←"; label = "向左游一格 (A / ←)"; break;
                case Move.Turn: symbol = "↻"; label = "顺时针旋转房间 (E / 空格)"; break;
                default: symbol = "↺"; label = "逆时针旋转房间 (Q)"; break;
            }

            var symBadge = HubUi.NewImage(row, "DirBadge", Vector2.zero, new Vector2(30f, 30f),
                rounded, BtnPrimary);
            symBadge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            AddLayoutSize(symBadge.gameObject, 30f, 30f, flexibleWidth: 0f);
            var symTxt = HubUi.NewText(symBadge.rectTransform, "Symbol", symbol, 18, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(30f, 30f));
            if (!symTxt.font.HasCharacter(symbol[0]))
                symTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var moveTxt = CreateFlowText(row, "MoveLabel", label, 13, PaperText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(moveTxt.gameObject, 140f, 36f, flexibleWidth: 1f);
        }

        void RenderStage3DeadEnd(string message)
        {
            var warn = CreateFlowText(stage3Body, "DeadEnd", message, 13, AccentAmber,
                TextAnchor.UpperLeft, FontStyle.Normal);
            warn.lineSpacing = 1.2f;

            var actions = CreateLayoutRow(stage3Body, "DeadEndActions", 30f, 8f);
            bool canUndoNow = undoButton != null && undoButton.interactable;
            var undoBtn = CreateInlineButton(actions, "UndoNow", "撤销一步 (Z)", 12, BtnIdle, PaperText,
                130f, 30f, () =>
                {
                    CloseHint();
                    onUndoClick?.Invoke();
                });
            undoBtn.interactable = canUndoNow;
            if (!canUndoNow)
            {
                var cg = undoBtn.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0.45f;
            }
            AddLayoutSize(undoBtn.gameObject, 120f, 30f, flexibleWidth: 1f);

            var restartBtn = CreateInlineButton(actions, "RestartNow", "重开本关 (R)", 12, BtnDanger, PaperText,
                130f, 30f, () =>
                {
                    CloseHint();
                    onRestartClick?.Invoke();
                });
            AddLayoutSize(restartBtn.gameObject, 120f, 30f, flexibleWidth: 1f);

            audio?.BindButtons(actions);
        }

        void ClearStage3Body()
        {
            if (stage3Body == null) return;
            for (int i = stage3Body.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(stage3Body.GetChild(i).gameObject);
        }

        void StopSolver()
        {
            if (solverRoutine != null)
            {
                host.StopCoroutine(solverRoutine);
                solverRoutine = null;
            }
        }

        void ForceHintLayoutRebuild()
        {
            if (hintContentRoot != null) LayoutRebuilder.ForceRebuildLayoutImmediate(hintContentRoot);
            if (hintPanel != null) LayoutRebuilder.ForceRebuildLayoutImmediate(hintPanel);
        }

        // ----------------------------------------------------------- Pause menu

        void BuildPauseMenu()
        {
            pauseOverlay = NewAnchoredRect(canvasRoot, "PauseMenuOverlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero);
            pauseGroup = pauseOverlay.gameObject.AddComponent<CanvasGroup>();

            var dim = pauseOverlay.gameObject.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.06f, 0.09f, 0.72f);
            dim.raycastTarget = true;

            bool isTutorial = getIsTutorial != null && getIsTutorial();
            float extraHeight = isTutorial ? 50f : 0f;
            float shiftY = isTutorial ? 25f : 0f;

            var card = NewAnchoredRect(pauseOverlay, "PauseCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(400f, 438f + extraHeight));
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = rounded;
            cardBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            cardBg.color = GlassSolid;
            cardBg.raycastTarget = true;
            var border = card.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(102, 188, 194, 175);
            border.effectDistance = new Vector2(1.5f, 1.5f);

            pauseChapterTitle = HubUi.NewText(card, "Chapter", "", 12, AccentCyan,
                TextAnchor.MiddleCenter, new Vector2(0f, 186f + shiftY), new Vector2(360f, 20f));
            pauseLevelTitle = HubUi.NewText(card, "LevelTitle", "暂停", 24, PaperText,
                TextAnchor.MiddleCenter, new Vector2(0f, 154f + shiftY), new Vector2(360f, 34f));
            AddShadowOutline(pauseLevelTitle);

            // Controls guide inset box
            var guide = HubUi.NewImage(card, "ControlsGuide", new Vector2(0f, 42f + shiftY),
                new Vector2(344f, 166f), rounded, CardInset);
            guide.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;

            HubUi.NewText(guide.rectTransform, "GuideTitle", "操作说明", 14, AccentCyan,
                TextAnchor.MiddleLeft, new Vector2(0f, 62f), new Vector2(312f, 22f));

            var lines = new (string key, string desc)[]
            {
                ("W A S D / 方向键", "在水中移动小鱼"),
                ("Q / E / 空格", "逆时针 / 顺时针旋转房间"),
                ("Z", "撤销一步（长按连续撤销）"),
                ("R", "重开本关"),
                ("H", "打开 / 收起三段提示"),
                ("Esc", "打开 / 关闭暂停菜单"),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                float y = 36f - i * 21f;
                HubUi.NewText(guide.rectTransform, "K_" + i, lines[i].key, 12, AccentCyan,
                    TextAnchor.MiddleLeft, new Vector2(-84f, y), new Vector2(144f, 20f));
                HubUi.NewText(guide.rectTransform, "D_" + i, lines[i].desc, 12, PaperText,
                    TextAnchor.MiddleRight, new Vector2(68f, y), new Vector2(176f, 20f));
            }

            BuildPauseButton(card, "Btn_Resume", "继续游戏  (Esc)", new Vector2(0f, -76f + shiftY), BtnPrimary, ClosePause);
            BuildPauseButton(card, "Btn_Restart", "重开本关", new Vector2(0f, -126f + shiftY), BtnIdle, () =>
            {
                ClosePause();
                onRestartClick?.Invoke();
            });
            if (isTutorial)
            {
                BuildPauseButton(card, "Btn_SkipTutorial", "跳过教程（进入大厅）", new Vector2(0f, -176f + shiftY), BtnIdle, () =>
                {
                    ClosePause();
                    onSkipTutorialClick?.Invoke();
                });
                BuildPauseButton(card, "Btn_ReturnHub", "返回主菜单",
                    new Vector2(0f, -226f + shiftY), BtnIdle, () =>
                {
                    ClosePause();
                    onReturnHubClick?.Invoke();
                });
            }
            else
            {
                BuildPauseButton(card, "Btn_ReturnHub", "返回潮汐大厅（选关）",
                    new Vector2(0f, -176f), BtnIdle, () =>
                {
                    ClosePause();
                    onReturnHubClick?.Invoke();
                });
            }

            pauseOverlay.gameObject.SetActive(false);
        }

        void BuildPauseButton(RectTransform parent, string name, string caption, Vector2 pos, Color bgColor, Action onClick)
        {
            var rect = HubUi.NewRect(parent, name, pos, new Vector2(280f, 40f));
            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = bgColor;

            var border = rect.gameObject.AddComponent<Outline>();
            border.effectColor = BorderTint;
            border.effectDistance = new Vector2(1f, 1f);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            ConfigureButtonTransition(btn);
            btn.onClick.AddListener(() =>
            {
                ClearSelection();
                onClick?.Invoke();
            });

            var text = HubUi.NewText(rect, "Label", caption, 15, PaperText,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(260f, 34f));
            AddShadowOutline(text);
        }

        // ----------------------------------------------------------- layout helpers

        RectTransform CreateSectionCard(Transform parent, string name, string title)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(VerticalLayoutGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);

            var img = go.GetComponent<Image>();
            img.sprite = rounded;
            img.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = CardInset;
            img.raycastTarget = false;

            var layout = go.GetComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(10, 10, 8, 8);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var titleText = CreateFlowText(rt, "SectionTitle", title, 12, AccentCyan,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(titleText.gameObject, 240f, 18f, flexibleWidth: 1f);
            return rt;
        }

        static RectTransform CreateLayoutRow(Transform parent, string name, float minHeight, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
            return rt;
        }

        void AddIconBox(Transform parent, Sprite sprite, float size)
        {
            var holder = HubUi.NewRect(parent, "Icon", Vector2.zero, new Vector2(size, size));
            var bg = holder.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(10, 24, 32, 220);
            bg.raycastTarget = false;
            AddLayoutSize(holder.gameObject, size, size, flexibleWidth: 0f);
            if (sprite != null) LevelHints.AddSprite(holder, sprite, size * .82f, Color.white);
        }

        static void AddMiniArrow(Transform parent, string arrow)
        {
            var txt = CreateFlowText(parent, "Arrow", arrow, 14, AccentCyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (!txt.font.HasCharacter(arrow[0]))
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            AddLayoutSize(txt.gameObject, 14f, 22f, flexibleWidth: 0f);
        }

        static Text CreateFlowText(Transform parent, string name, string content, int size, Color color,
            TextAnchor align, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = HubUi.Font;
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.fontStyle = style;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        Button CreateInlineButton(Transform parent, string name, string caption, int fontSize,
            Color bgColor, Color fgColor, float width, float height, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, height);
            var img = go.GetComponent<Image>();
            img.sprite = rounded;
            img.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = bgColor;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            ConfigureButtonTransition(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var label = HubUi.NewText(rt, "Label", caption, fontSize, fgColor,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width - 8f, height));
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 0f);
            label.rectTransform.offsetMax = new Vector2(-4f, 0f);
            return btn;
        }

        static void AddLayoutSize(GameObject go, float minWidth, float minHeight, float flexibleWidth)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.minWidth = minWidth;
            le.preferredWidth = minWidth;
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;
            le.flexibleWidth = flexibleWidth;
            if (go.transform is RectTransform rt)
                rt.sizeDelta = new Vector2(minWidth, minHeight);
        }

        static RectTransform NewAnchoredRect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static void ConfigureButtonTransition(Button btn)
        {
            btn.navigation = new Navigation { mode = Navigation.Mode.None };
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.7f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
        }

        static void AddShadowOutline(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color32(4, 14, 20, 220);
            outline.effectDistance = new Vector2(1.2f, -1.2f);
        }

        static void AddPointerEvent(EventTrigger trigger, EventTriggerType type, Action<PointerEventData> handler)
        {
            if (handler == null) return;
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer &&
                    (type == EventTriggerType.PointerExit || pointer.button == PointerEventData.InputButton.Left))
                    handler(pointer);
            });
            trigger.triggers.Add(entry);
        }

        static void ClearSelection()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
                EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
