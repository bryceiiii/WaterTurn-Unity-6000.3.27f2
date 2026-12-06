using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WaterTurn
{
    internal sealed class PausePanel
    {
        enum Page { Audio, Display, Controls }

        static readonly Color Plate = new Color32(19, 37, 58, 255);
        static readonly Color ButtonBlue = new Color32(32, 55, 73, 255);
        static readonly Color Aqua = new Color32(103, 225, 203, 255);
        static readonly Color Paper = new Color32(235, 244, 248, 255);
        static readonly Color Muted = new Color32(161, 185, 201, 255);
        static readonly Color Danger = new Color32(238, 167, 172, 255);
        static readonly Color DangerPlate = new Color32(112, 44, 55, 255);
        static readonly Color TabActive = new Color32(46, 106, 118, 255);
        const string FullscreenKey = "WaterTurn.Display.Fullscreen";
        const string VSyncKey = "WaterTurn.Display.VSync";

        readonly RectTransform root, main, confirm;
        readonly RectTransform audioPage, displayPage, controlsPage;
        readonly Button audioTab, displayTab, controlsTab, screenMode, vsync;
        readonly Image audioTabWaterline, displayTabWaterline, controlsTabWaterline;
        readonly Text confirmMessage, musicReadout, effectsReadout;
        readonly Slider music, effects;
        readonly Sprite buttonArt, tideCrestArt, tideFillArt;
        Action confirmed;

        public bool IsOpen => root.gameObject.activeSelf;

        public PausePanel(Transform parent, InteractionAudio audio, string leaveLabel = null, Action leave = null)
        {
            root = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(parent, "ESC Pause"));
            root.gameObject.AddComponent<Image>().color = new Color32(3, 12, 24, 166);
            buttonArt = Resources.Load<Sprite>("Art/Pause/RoundedPauseButton");
            tideCrestArt = Resources.Load<Sprite>("Art/Pause/TideVolumeCrest");
            tideFillArt = Resources.Load<Sprite>("Art/Pause/TideVolumeFill");
            var frameArt = Resources.Load<Sprite>("Art/Pause/RoundedPausePanel");
            int footerY = leave == null ? 241 : 285;
            int height = footerY + 62;
            var bezel = HubUi.NewRect(root, "Bezel", Vector2.zero, new Vector2(520, height));
            var frame = Forge.ForgeUi.Box(bezel, "Pixel Frame", frameArt != null ? new Color32(189, 208, 235, 255) : Plate,
                0, 0, 520, height);
            ApplySkin(frame, frameArt);
            frame.pixelsPerUnitMultiplier = 4f;
            var panel = Forge.ForgeUi.Place(Forge.ForgeUi.Node(bezel, "Console"), 8, 8, 504, height - 16);
            Forge.ForgeUi.Box(panel, "Header Edge", ButtonBlue, 20, 50, 464, 1);
            Forge.ForgeUi.Label(panel.transform, "暂停", 24, Paper, TextAnchor.MiddleLeft, 20, 0, 220, 50);
            var back = PixelButton(panel.transform, "返回", 15, ButtonBlue, Paper, 380, 8, 104, 35, Back);
            Forge.ForgeUi.Place(Forge.ForgeUi.TextOf(back).rectTransform, 44, 0, 52, 35);
            var keycap = Forge.ForgeUi.Box(back.transform, "Esc Keycap", Color.white, 6, 6, 36, 24);
            keycap.sprite = Resources.Load<Sprite>("Art/Tutorial/WideKeycap");
            if (keycap.sprite == null) keycap.color = ButtonBlue;
            Forge.ForgeUi.Label(keycap.transform, "Esc", 13, Paper, TextAnchor.MiddleCenter, 0, 0, 36, 19, false);

            main = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(panel.transform, "Actions"));
            audioTab = PixelButton(main, "音量", 17, ButtonBlue, Paper, 20, 62, 148, 38, () => ShowPage(Page.Audio));
            displayTab = PixelButton(main, "画面", 17, ButtonBlue, Paper, 178, 62, 148, 38, () => ShowPage(Page.Display));
            controlsTab = PixelButton(main, "操作说明", 17, ButtonBlue, Paper, 336, 62, 148, 38, () => ShowPage(Page.Controls));
            audioTabWaterline = AddTabWaterline(audioTab);
            displayTabWaterline = AddTabWaterline(displayTab);
            controlsTabWaterline = AddTabWaterline(controlsTab);
            audioPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Audio"));
            displayPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Display"));
            controlsPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Controls"));
            bool inHall = leave == null;
            AddControl("WASD / 方向键", "游动", 0);
            AddControl("Q / E", inHall && GameSession.NeedsTutorial ? "教程后解锁旋转" : "左转 / 右转", 1);
            AddControl("Z", "撤销", 2);
            AddControl("R", inHall ? "重置大厅" : "重开本关", 3);
            AddControl("H", "提示", 4);
            AddControl(inHall ? "Tab" : "Esc", inHall ? "切换潮汐图" : "暂停 / 返回", 5);
            music = AddVolume("背景音乐", 117, true, out musicReadout);
            effects = AddVolume("游戏音效", 168, false, out effectsReadout);
            Forge.ForgeUi.Label(displayPage, "显示模式", 16, Paper, TextAnchor.MiddleLeft, 26, 117, 160, 40);
            screenMode = PixelButton(displayPage, "", 16, ButtonBlue, Paper, 320, 117, 164, 40, ToggleFullscreen);
            Forge.ForgeUi.Label(displayPage, "垂直同步", 16, Paper, TextAnchor.MiddleLeft, 26, 168, 160, 40);
            vsync = PixelButton(displayPage, "", 16, ButtonBlue, Paper, 320, 168, 164, 40, ToggleVSync);

            Forge.ForgeUi.Box(main, "Action Separator", ButtonBlue, 20, 226, 464, 1);
            if (leave != null)
                PixelButton(main, leaveLabel, 17, ButtonBlue, Aqua, 20, 238, 464, 37, () =>
                {
                    Close();
                    leave();
                });

            PixelButton(main, "重置进度", 16, ButtonBlue, Paper, 20, footerY, 228, 38,
                () => Ask("确定清除所有游戏进度？", ResetProgress));
            PixelButton(main, "结束游戏", 16, DangerPlate, Danger, 256, footerY, 228, 38,
                () => Ask("确定结束游戏？", Quit));

            confirm = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(panel.transform, "Confirmation"));
            confirmMessage = Forge.ForgeUi.Label(confirm, "", 22, Paper, TextAnchor.MiddleCenter, 20, 108, 464, 72);
            PixelButton(confirm, "取消", 16, ButtonBlue, Paper, 20, footerY, 228, 38, Back);
            PixelButton(confirm, "确认", 16, DangerPlate, Danger, 256, footerY, 228, 38, () =>
            {
                var action = confirmed;
                Close();
                action?.Invoke();
            });
            audio?.BindButtons(root);
            root.gameObject.SetActive(false);
        }

        Button PixelButton(Transform parent, string caption, int fontSize, Color background, Color text,
            float x, float y, float width, float height, Action action)
        {
            var button = Forge.ForgeUi.Button(parent, caption, fontSize, background, text, x, y, width, height, action);
            ApplySkin((Image)button.targetGraphic, buttonArt);
            SetButtonTone(button, background);
            return button;
        }

        void SetButtonTone(Button button, Color tone) =>
            Forge.ForgeUi.SetBg(button, buttonArt == null ? tone : Color.Lerp(tone, Paper, .32f));

        internal static void ApplySkin(Image image, Sprite art)
        {
            if (art == null) return;
            image.sprite = art;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 6f;
        }

        static Image AddTabWaterline(Button tab) =>
            Forge.ForgeUi.Box(tab.transform, "Active Waterline", Aqua, 42, 33, 64, 2);

        void AddControl(string keys, string action, int row)
        {
            const int rowHeight = 18;
            int y = 110 + row * rowHeight;
            Forge.ForgeUi.Label(controlsPage, action, 14, Paper, TextAnchor.MiddleLeft, 34, y, 230, rowHeight, false);
            Forge.ForgeUi.Label(controlsPage, keys, 13, Muted, TextAnchor.MiddleRight, 280, y, 190, rowHeight, false);
            if (row < 5)
                Forge.ForgeUi.Box(controlsPage, "Row Divider", new Color32(72, 108, 131, 76), 34,
                    y + rowHeight, 436, 1);
        }

        Slider AddVolume(string caption, int y, bool isMusic, out Text readout)
        {
            var recess = Forge.ForgeUi.Box(audioPage, "Meter Recess", Plate, 20, y - 2, 464, 42);
            ApplySkin(recess, buttonArt);
            Forge.ForgeUi.Label(audioPage, caption, 16, Paper, TextAnchor.MiddleLeft, 34, y, 96, 38);
            var track = Forge.ForgeUi.Box(audioPage, caption, ButtonBlue, 146, y + 9, 270, 20, raycast: true);
            ApplySkin(track, buttonArt);
            track.pixelsPerUnitMultiplier = 9f;
            var fillArea = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(track.transform, "Fill Rail"));
            const float inset = 17f;
            fillArea.offsetMin = new Vector2(inset, 4);
            fillArea.offsetMax = new Vector2(-inset, -4);
            var fill = Forge.ForgeUi.Box(fillArea, "Volume Fill", Aqua, 0, 0, 0, 0);
            Forge.ForgeUi.Fill(fill.rectTransform);
            if (tideFillArt != null)
            {
                fill.sprite = tideFillArt;
                fill.type = Image.Type.Tiled;
                fill.pixelsPerUnitMultiplier = 6.25f;
                fill.color = Color.white;
            }
            var handleRail = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(track.transform, "Handle Rail"));
            handleRail.offsetMin = new Vector2(inset, 0);
            handleRail.offsetMax = new Vector2(-inset, 0);
            var handleArt = tideCrestArt ?? Resources.Load<Sprite>("Art/Pause/ConsoleKnob");
            var handle = HubUi.NewImage(handleRail, "Tide Crest", Vector2.up, Vector2.one * 24f, handleArt, Color.white);
            handle.preserveAspect = true;
            handle.raycastTarget = true;
            var slider = track.gameObject.AddComponent<Slider>();
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            readout = Forge.ForgeUi.Label(audioPage, "", 16, Aqua, TextAnchor.MiddleRight, 424, y, 48, 38, false);
            var label = readout;
            slider.value = isMusic ? AudioMixConfig.MusicVolume : AudioMixConfig.EffectsVolume;
            label.text = Percent(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                AudioMixConfig.SetVolume(isMusic, value);
                label.text = Percent(value);
            });
            return slider;
        }

        static string Percent(float value) => $"{Mathf.RoundToInt(value * 100f)}%";

        void SelectTab(Button tab, Image waterline, bool selected)
        {
            SetButtonTone(tab, selected ? TabActive : ButtonBlue);
            waterline.enabled = selected;
            Forge.ForgeUi.TextOf(tab).color = selected ? Paper : Muted;
        }

        void ShowPage(Page page)
        {
            audioPage.gameObject.SetActive(page == Page.Audio);
            displayPage.gameObject.SetActive(page == Page.Display);
            controlsPage.gameObject.SetActive(page == Page.Controls);
            SelectTab(audioTab, audioTabWaterline, page == Page.Audio);
            SelectTab(displayTab, displayTabWaterline, page == Page.Display);
            SelectTab(controlsTab, controlsTabWaterline, page == Page.Controls);
            if (page != Page.Display) return;
            Forge.ForgeUi.SetLabel(screenMode, FullscreenEnabled ? "全屏" : "窗口");
            Forge.ForgeUi.SetLabel(vsync, QualitySettings.vSyncCount > 0 ? "开启" : "关闭");
        }

        static bool FullscreenEnabled => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestoreDisplaySettings()
        {
            if (PlayerPrefs.HasKey(FullscreenKey))
                Screen.fullScreenMode = FullscreenEnabled ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (PlayerPrefs.HasKey(VSyncKey))
                QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey);
        }

        void ToggleFullscreen()
        {
            bool fullscreen = !FullscreenEnabled;
            Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            PlayerPrefs.SetInt(FullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.Save();
            ShowPage(Page.Display);
        }

        void ToggleVSync()
        {
            QualitySettings.vSyncCount = QualitySettings.vSyncCount == 0 ? 1 : 0;
            PlayerPrefs.SetInt(VSyncKey, QualitySettings.vSyncCount);
            PlayerPrefs.Save();
            ShowPage(Page.Display);
        }

        public void Open()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            confirmed = null;
            confirm.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
            music.SetValueWithoutNotify(AudioMixConfig.MusicVolume);
            effects.SetValueWithoutNotify(AudioMixConfig.EffectsVolume);
            musicReadout.text = Percent(music.value);
            effectsReadout.text = Percent(effects.value);
            ShowPage(Page.Audio);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        public void Back()
        {
            if (!confirm.gameObject.activeSelf)
            {
                Close();
                return;
            }
            EventSystem.current?.SetSelectedGameObject(null);
            confirmed = null;
            confirm.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            EventSystem.current?.SetSelectedGameObject(null);
            root.gameObject.SetActive(false);
            confirmed = null;
            PlayerPrefs.Save();
        }

        void Ask(string message, Action action)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            confirmMessage.text = message;
            confirmed = action;
            main.gameObject.SetActive(false);
            confirm.gameObject.SetActive(true);
        }

        static void ResetProgress()
        {
            if (WaterFx.Busy) return;
            GameSession.ResetProgress();
            HubGame.ResetStartMenu();
            WaterFx.GoToHub(-1);
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
    }

    /// <summary>
    /// Minimal in-level UI built directly onto the existing GameHud Canvas:
    /// - Persistent bottom-left undo and restart controls with help at the top right.
    /// - Transient level entry banner (number + name, fades out automatically)
    /// - Transient first-time new-mechanism tutorial card (icon + explanation, fades out)
    /// - Top-right 3-stage Hint dropdown (never centered, never blocks the board;
    ///   Stage 1 mechanism icons + focus -> Stage 2 intermediate goal -> Stage 3 live solver next move)
    /// - Shared Esc pause panel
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

        const float HintWidth = 360f;
        const float SolverTimeoutSeconds = 0.65f;
        const int SolverMaxNodes = 25000;

        readonly MonoBehaviour host;
        readonly Transform canvasRoot;
        readonly Sprite rounded;
        readonly Sprite hintFrame = Resources.Load<Sprite>("Art/Pause/RoundedPausePanel");
        readonly Sprite hintButtonArt = Resources.Load<Sprite>("Art/Pause/RoundedPauseButton");
        readonly InteractionAudio audio;
        readonly Action onUndoClick;
        readonly Action onRestartClick;
        readonly Action onReturnHubClick;
        readonly Action onExitTutorialClick;
        readonly Action<PointerEventData> onUndoDown;
        readonly Action<PointerEventData> onUndoExit;
        readonly Action<PointerEventData> onUndoUp;
        readonly Func<Position> getLivePosition;
        readonly Func<Level> getCurrentLevel;
        readonly Func<LevelBoard> getBoardView;
        readonly Func<int> getLevelIndex;
        readonly Func<bool> getIsTutorial;
        readonly Func<int> getTutorialStep;

        RectTransform controls;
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
        RectTransform stage1Section;
        RectTransform stage2Section;
        RectTransform stage3Section;
        RectTransform stage3Body;
        Button hintAdvanceButton;
        Text hintAdvanceLabel;
        int hintStage; // 0 = closed, 1..3 = open stage
        Coroutine solverRoutine;
        bool hintContentBuiltForLevel;
        int hintBuiltLevelIndex = -1;

        PausePanel pausePanel;

        public bool IsHintOpen => hintPanel != null && hintPanel.gameObject.activeSelf;
        public bool IsQuickHintOpen { get; private set; }
        public bool IsPauseOpen => pausePanel != null && pausePanel.IsOpen;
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
            Action onExitTutorialClick)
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
            this.onExitTutorialClick = onExitTutorialClick;

            BuildControls();
            BuildEntryBanner();
            BuildHintDropdown();
            BuildPauseMenu();
            audio?.BindButtons(controls);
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
            if (getLevelIndex() == LevelDefinition.StandaloneIndex) return;
            ShowFirstTimeMechanismToast();
            ShowFirstTimeHintCallout();
        }

        public void RefreshUndoInteractable(bool canUndo)
        {
            if (undoButton != null) undoButton.interactable = canUndo;
            if (undoButtonGroup != null) undoButtonGroup.alpha = canUndo ? 1f : 0.68f;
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
            IsQuickHintOpen = false;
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
            stage1Section.gameObject.SetActive(true);
            ApplyHintStageVisibility();
            hintPanel.gameObject.SetActive(true);
            hintPanel.SetAsLastSibling();
            if (controls != null) controls.SetAsLastSibling();
            ApplyHintButtonVisual(active: true);
        }

        public void CloseHint()
        {
            IsQuickHintOpen = false;
            ClearSelection();
            StopSolver();
            hintStage = 0;
            if (hintPanel != null) hintPanel.gameObject.SetActive(false);
            ApplyHintButtonVisual(active: false);
        }

        public void OpenQuickHint()
        {
            OpenHint();
            if (!IsHintOpen) return;
            IsQuickHintOpen = true;
            hintStage = 3;
            ApplyHintStageVisibility();
            stage1Section.gameObject.SetActive(false);
            stage2Section.gameObject.SetActive(false);
            hintHeaderText.text = "下一步提示";
            StartLiveSolverForStage3();
        }

        public void OpenPause()
        {
            ClearSelection();
            if (IsHintOpen) CloseHint();
            DismissMechanismToastImmediately();
            DismissHintCalloutImmediately();
            pausePanel.Open();
        }

        public void ClosePause() => pausePanel?.Close();
        public void BackFromPause() => pausePanel?.Back();

        // ----------------------------------------------------------- persistent controls

        void BuildControls()
        {
            controls = NewAnchoredRect(canvasRoot, "Level Controls", Vector2.zero, Vector2.one,
                Vector2.one * .5f, Vector2.zero, Vector2.zero);

            undoButton = BuildActionButton(controls, "Btn_Undo", "Z", 2, "撤销",
                new Vector2(24f, 24f), new Vector2(112f, 48f), () =>
                {
                    ClearSelection();
                    onUndoClick?.Invoke();
                });
            undoButtonGroup = undoButton.gameObject.AddComponent<CanvasGroup>();
            var trigger = undoButton.gameObject.AddComponent<EventTrigger>();
            AddPointerEvent(trigger, EventTriggerType.PointerDown, onUndoDown);
            AddPointerEvent(trigger, EventTriggerType.PointerExit, onUndoExit);
            AddPointerEvent(trigger, EventTriggerType.PointerUp, onUndoUp);

            restartButton = BuildActionButton(controls, "Btn_Restart", "R", 7, "重开",
                new Vector2(146f, 24f), new Vector2(112f, 48f), () =>
                {
                    ClearSelection();
                    onRestartClick?.Invoke();
                });

            // Question-mark icon button (?)
            var qRect = NewAnchoredRect(controls, "Btn_Hint",
                Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-24f, -28f), new Vector2(38f, 36f));
            hintButtonBg = qRect.gameObject.AddComponent<Image>();
            hintButtonBg.sprite = rounded;
            hintButtonBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(hintButtonBg, hintButtonArt);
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

        Button BuildActionButton(RectTransform parent, string name, string keyLabel, int keyIndex, string actionLabel,
            Vector2 offset, Vector2 size, Action onClick)
        {
            var rect = NewAnchoredRect(parent, name,
                Vector2.zero, Vector2.zero, Vector2.zero, offset, size);
            var bg = rect.gameObject.AddComponent<Image>();
            bg.color = new Color32(16, 28, 43, 230);

            var btn = rect.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            ConfigureButtonTransition(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var keyPosition = new Vector2(-size.x * .5f + 24f, 0f);
            if (TutorialKeycaps.Texture is Texture2D texture)
                TutorialKeycaps.Create(rect, keyLabel, keyPosition, 38f, keyIndex, texture);
            else
                HubUi.NewText(rect, "Key", keyLabel, 20, PaperText, TextAnchor.MiddleCenter,
                    keyPosition, new Vector2(38f, 38f));

            var cap = HubUi.NewText(rect, "Label", actionLabel, 18, PaperText,
                TextAnchor.MiddleCenter, new Vector2(19f, 0f), new Vector2(54f, 34f));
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
            hintButtonBg.color = HintButtonTone(active ? new Color32(46, 106, 118, 255) : new Color32(32, 55, 73, 255));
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
            bool standalone = idx == LevelDefinition.StandaloneIndex;
            int tutStep = Mathf.Max(0, getTutorialStep != null ? getTutorialStep() : 0);
            entryTitle.text = standalone ? level.Name : getIsTutorial()
                ? $"{tutStep + 1:00} / {GameSession.TutorialCount}  {level.Name}"
                : idx >= Campaign.VisibleLevels
                    ? "EX  " + level.Name
                    : (idx + 1).ToString("00") + "  " + level.Name;
            entryChapter.text = standalone ? "备选关卡" : getIsTutorial()
                ? $"00 基础教程 · {tutStep + 1} / {GameSession.TutorialCount}"
                : Campaign.Chapters[Campaign.Chapter(idx)];
            entryRoutine = host.StartCoroutine(AnimateTransientBanner(entryBanner, entryGroup, 0.25f, 1.85f, 0.55f));
        }

        public void ShowStandaloneClear(int steps)
        {
            if (entryRoutine != null) host.StopCoroutine(entryRoutine);
            entryTitle.text = "备选关卡完成";
            entryChapter.text = $"步数 {steps}";
            entryRoutine = host.StartCoroutine(AnimateTransientBanner(entryBanner, entryGroup, 0.25f, 2.5f, 0.55f));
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
            PausePanel.ApplySkin(bg, hintFrame);
            bg.pixelsPerUnitMultiplier = 4f;
            bg.color = hintFrame != null ? new Color32(189, 208, 235, 255) : GlassSolid;
            bg.raycastTarget = true;

            var vlg = hintPanel.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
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
            var header = CreateLayoutRow(hintPanel, "Header", 28f, 8f);
            var badge = HubUi.NewImage(header, "Badge", Vector2.zero, new Vector2(22f, 22f),
                rounded, BtnPrimary);
            badge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            AddLayoutSize(badge.gameObject, 22f, 22f, flexibleWidth: 0f);
            var q = HubUi.NewText(badge.rectTransform, "Q", "?", 14, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(22f, 22f));
            q.fontStyle = FontStyle.Bold;

            hintHeaderText = CreateFlowText(header, "Title", "提示 · 1 / 3", 18, PaperText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(hintHeaderText.gameObject, 120f, 28f, flexibleWidth: 1f);

            var closeBtn = CreateInlineButton(header, "Close", "×", 16, new Color32(28, 56, 68, 220),
                PaperText, 28f, 26f, CloseHint);
            AddLayoutSize(closeBtn.gameObject, 28f, 26f, flexibleWidth: 0f);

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
            hintAdvanceButton = CreateInlineButton(hintPanel, "AdvanceHint", "展开中间目标 (2/3)", 16,
                BtnPrimary, PaperText, HintWidth - 28f, 35f, AdvanceHintStage);
            AddLayoutSize(hintAdvanceButton.gameObject, HintWidth - 28f, 35f, flexibleWidth: 1f);
            hintAdvanceLabel = hintAdvanceButton.GetComponentInChildren<Text>(true);

            var footerHint = CreateFlowText(hintPanel, "KeyCue", "按 G / H / Esc 收起提示", 13, MutedText,
                TextAnchor.MiddleCenter, FontStyle.Normal);
            AddLayoutSize(footerHint.gameObject, HintWidth - 28f, 20f, flexibleWidth: 1f);

            audio?.BindButtons(hintPanel);
            hintPanel.gameObject.SetActive(false);
        }

        void RebuildHintContent(int levelIndex, Level level, LevelBoard board)
        {
            for (int i = hintContentRoot.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(hintContentRoot.GetChild(i).gameObject);

            // ----- Stage 1: Visual Goal + Mechanism Icon Cards + Observation Focus -----
            var stage1 = CreateSectionCard(hintContentRoot, "Stage1", "① 观察与机制");
            stage1Section = stage1;

            // Visual Goal strip: [Fish] → ([Pearl] →) [Exit]  目标文字
            var goalRow = CreateLayoutRow(stage1, "GoalRow", 34f, 6f);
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
                15, PaperText, TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(goalText.gameObject, 120f, 32f, flexibleWidth: 1f);

            // Mechanism rows: [Mechanism Sprite Icon] + concise rule text
            var mechanisms = LevelHints.CollectMechanisms(level);
            for (int i = 0; i < mechanisms.Count; i++)
            {
                var spec = mechanisms[i];
                string fullDesc = spec.Name + "：" + spec.Description;
                float rowH = fullDesc.Length > 32 ? 56f : 40f;
                var mRow = CreateLayoutRow(stage1, "Mech_" + spec.Kind, rowH, 8f);
                var icon = LevelHints.CreateMechanismIcon(mRow, spec.Kind, 30f, board, rounded);
                AddLayoutSize(icon.gameObject, 30f, 30f, flexibleWidth: 0f);
                var desc = CreateFlowText(mRow, "Desc", fullDesc,
                    14, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal);
                desc.lineSpacing = 1.12f;
                AddLayoutSize(desc.gameObject, 180f, rowH, flexibleWidth: 1f);
            }

            // Stage 1 observation cue
            var focus = CreateFlowText(stage1, "Focus", LevelHints.GetStage1Focus(levelIndex, level),
                15, PaperText, TextAnchor.UpperLeft, FontStyle.Normal);
            focus.lineSpacing = 1.2f;

            // ----- Stage 2: Intermediate Objective -----
            stage2Section = CreateSectionCard(hintContentRoot, "Stage2", "② 中间目标");
            var goal2 = CreateFlowText(stage2Section, "Goal2", LevelHints.GetStage2Goal(levelIndex, level),
                15, PaperText, TextAnchor.UpperLeft, FontStyle.Normal);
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
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 15, AccentCyan,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                AddLayoutSize(done.gameObject, 240f, 22f, flexibleWidth: 1f);
                ForceHintLayoutRebuild();
                return;
            }

            var searching = CreateFlowText(stage3Body, "Searching", "正在推演当前局面…", 15, MutedText,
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
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 15, AccentCyan,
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
            var row = CreateLayoutRow(stage3Body, "MoveRow", 34f, 8f);

            int keycapIndex = nextMove == Move.TurnLeft ? 0
                : nextMove == Move.Turn ? 1
                : nextMove == Move.Up ? 3
                : nextMove == Move.Left ? 4
                : nextMove == Move.Down ? 5
                : 6; // Right = D (index 6)

            var tex = TutorialKeycaps.Texture;
            if (tex != null)
            {
                var capHolder = HubUi.NewRect(row, "Keycap", Vector2.zero, Vector2.one * 32f);
                AddLayoutSize(capHolder.gameObject, 32f, 32f, flexibleWidth: 0f);
                TutorialKeycaps.Create(capHolder, "Cap", Vector2.zero, 32f, keycapIndex, tex);
            }

            string symbol, label;
            switch (nextMove)
            {
                case Move.Up: symbol = "↑"; label = "向上游一格 (W / ↑)"; break;
                case Move.Right: symbol = "→"; label = "向右游一格 (D / →)"; break;
                case Move.Down: symbol = "↓"; label = "向下游一格 (S / ↓)"; break;
                case Move.Left: symbol = "←"; label = "向左游一格 (A / ←)"; break;
                case Move.Turn: symbol = "↻"; label = "顺时针旋转房间 (E / 空格)"; break;
                default: symbol = "↺"; label = tex != null ? "逆时针旋转房间" : "逆时针旋转房间 (Q)"; break;
            }

            var symBadge = HubUi.NewImage(row, "DirBadge", Vector2.zero, Vector2.one * 25f,
                rounded, HintButtonTone(BtnPrimary));
            symBadge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(symBadge, hintButtonArt);
            AddLayoutSize(symBadge.gameObject, 25f, 25f, flexibleWidth: 0f);
            var symTxt = HubUi.NewText(symBadge.rectTransform, "Symbol", symbol, 16, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one * 25f);
            if (!symTxt.font.HasCharacter(symbol[0]))
                symTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var moveTxt = CreateFlowText(row, "MoveLabel", label, 16, PaperText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(moveTxt.gameObject, 140f, 32f, flexibleWidth: 1f);
        }

        void RenderStage3DeadEnd(string message)
        {
            var warn = CreateFlowText(stage3Body, "DeadEnd", message, 15, AccentAmber,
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
            pausePanel = new PausePanel(canvasRoot, audio, getIsTutorial() ? "返回大厅" : "离开宫殿",
                getIsTutorial() ? onExitTutorialClick : onReturnHubClick);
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

            var titleText = CreateFlowText(rt, "SectionTitle", title, 15, AccentCyan,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(titleText.gameObject, 240f, 22f, flexibleWidth: 1f);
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

        Color HintButtonTone(Color tone) => hintButtonArt == null ? tone : Color.Lerp(tone, PaperText, .32f);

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
            PausePanel.ApplySkin(img, hintButtonArt);
            img.color = HintButtonTone(bgColor);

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
