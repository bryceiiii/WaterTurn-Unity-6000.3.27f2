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
        static readonly Color32 HeaderBeadCurrent = new Color32(236, 252, 250, 255);
        static readonly Color32 HeaderBeadCleared = new Color32(138, 228, 220, 215);
        static readonly Color32 HeaderBeadUnlocked = new Color32(142, 188, 198, 155);
        static readonly Color32 HeaderBeadLocked = new Color32(102, 134, 150, 52);
        const string FullscreenKey = "WaterTurn.Display.Fullscreen";
        const string VSyncKey = "WaterTurn.Display.VSync";

        readonly MonoBehaviour host;
        readonly Action onClosed;
        readonly RectTransform root, main, confirm, beadRow;
        readonly RectTransform audioPage, displayPage, controlsPage;
        readonly Button audioTab, displayTab, controlsTab, screenMode, vsync;
        readonly Button[] touchSizeButtons;
        readonly Image audioTabWaterline, displayTabWaterline, controlsTabWaterline;
        readonly Button[] beadButtons;
        readonly Image[] beadSockets, beadCores;
        readonly Image beadActiveGlow, beadHoverRing;
        readonly bool[] beadCleared, beadUnlocked;
        readonly Text confirmMessage, musicReadout, effectsReadout, touchOpacityReadout;
        readonly Slider music, effects, touchOpacitySlider;
        readonly Sprite buttonArt, tideCrestArt, tideFillArt;
        readonly bool isTouchMode;
        int beadCount, beadCurrentStep = -1, hoveredBead = -1;
        Action<int> onBeadSelect;
        Coroutine beadAnimRoutine;
        Action confirmed;
        bool closeOnCancel;

        public bool IsOpen => root.gameObject.activeSelf;

        public PausePanel(Transform parent, InteractionAudio audio, string leaveLabel = null, Action leave = null,
            MonoBehaviour host = null, Action onClosed = null)
        {
            this.host = host;
            this.onClosed = onClosed;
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
            Forge.ForgeUi.Label(panel.transform, "暂停", 24, Paper, TextAnchor.MiddleLeft, 20, 0, 120, 50);
            isTouchMode = WebRuntimeBridge.UseTouchControls;
            var back = PixelButton(panel.transform, "返回", 15, ButtonBlue, Paper, 380, 8, 104, 35, Back);
            if (!isTouchMode)
            {
                Forge.ForgeUi.Place(Forge.ForgeUi.TextOf(back).rectTransform, 44, 0, 52, 35);
                var keycap = Forge.ForgeUi.Box(back.transform, "Esc Keycap", Color.white, 6, 6, 36, 24);
                keycap.sprite = Resources.Load<Sprite>("Art/Tutorial/WideKeycap");
                if (keycap.sprite == null) keycap.color = ButtonBlue;
                Forge.ForgeUi.Label(keycap.transform, "Esc", 13, Paper, TextAnchor.MiddleCenter, 0, 0, 36, 19, false);
            }

            main = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(panel.transform, "Actions"));
            int maxBeads = Mathf.Max(Campaign.LevelsPerChapter, GameSession.TutorialCount);
            beadRow = Forge.ForgeUi.Place(Forge.ForgeUi.Node(main, "Header Chapter Beads"), 84, 0, 180, 50);
            beadActiveGlow = HubUi.NewImage(beadRow, "ActiveGlow", Vector2.zero, new Vector2(40f, 40f),
                HubArt.Glow, Color.clear);
            beadActiveGlow.raycastTarget = false;
            beadHoverRing = HubUi.NewImage(beadRow, "HoverRing", Vector2.zero, new Vector2(30f, 30f),
                HubArt.Ring, Color.clear);
            beadHoverRing.raycastTarget = false;
            beadButtons = new Button[maxBeads];
            beadSockets = new Image[maxBeads];
            beadCores = new Image[maxBeads];
            beadCleared = new bool[maxBeads];
            beadUnlocked = new bool[maxBeads];
            for (int i = 0; i < maxBeads; i++)
            {
                int step = i;
                var socket = HubUi.NewImage(beadRow, $"Bead {i + 1}", Vector2.zero, new Vector2(22f, 22f),
                    HubArt.Circle, new Color32(6, 18, 26, 175));
                socket.raycastTarget = true;
                var btn = socket.gameObject.AddComponent<Button>();
                btn.targetGraphic = socket;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => ClickBead(step));
                var trigger = socket.gameObject.AddComponent<EventTrigger>();
                AddBeadPointerEvent(trigger, EventTriggerType.PointerEnter, () =>
                {
                    if (step != beadCurrentStep && step < beadCount && beadUnlocked[step])
                        hoveredBead = step;
                });
                AddBeadPointerEvent(trigger, EventTriggerType.PointerExit, () =>
                {
                    if (hoveredBead == step) hoveredBead = -1;
                });
                var core = HubUi.NewImage(socket.rectTransform, "Core", Vector2.zero, new Vector2(13f, 13f),
                    HubArt.Circle, HeaderBeadLocked);
                core.raycastTarget = false;
                beadButtons[i] = btn;
                beadSockets[i] = socket;
                beadCores[i] = core;
            }
            beadHoverRing.transform.SetAsLastSibling();
            beadRow.gameObject.SetActive(false);
            audioTab = PixelButton(main, "音量", 17, ButtonBlue, Paper, 20, 62, 148, 38, () => ShowPage(Page.Audio));
            displayTab = PixelButton(main, isTouchMode ? "触控" : "画面", 17, ButtonBlue, Paper, 178, 62, 148, 38, () => ShowPage(Page.Display));
            controlsTab = PixelButton(main, "操作说明", 17, ButtonBlue, Paper, 336, 62, 148, 38, () => ShowPage(Page.Controls));
            audioTabWaterline = AddTabWaterline(audioTab);
            displayTabWaterline = AddTabWaterline(displayTab);
            controlsTabWaterline = AddTabWaterline(controlsTab);
            audioPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Audio"));
            displayPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Display"));
            controlsPage = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(main, "Controls"));
            bool inHall = leave == null;
            bool touch = isTouchMode;
            AddControl(touch ? "左侧方向键" : "WASD / 方向键", "游动", 0);
            AddControl(touch ? "左转 / 右转" : "Q / E",
                inHall && GameSession.NeedsTutorial ? "教程后解锁旋转" : (touch ? "旋转房间" : "左转 / 右转"), 1);
            AddControl(touch ? "按住撤销" : "Z", touch ? "连续撤销" : "撤销", 2);
            AddControl(touch ? (inHall ? "重置" : "重开") : "R", inHall ? "重置大厅" : "重开本关", 3);
            AddControl(touch ? (inHall ? "门前点进入" : "提示") : "H", touch ? (inHall ? "进入关卡" : "查看下一步") : "提示", 4);
            AddControl(touch ? (inHall ? "潮汐图" : "暂停") : (inHall ? "Tab" : "Esc"), inHall ? "切换潮汐图" : "暂停 / 返回", 5);
            PixelButton(panel.transform, "English", 15, ButtonBlue, Paper, 268, 8, 104, 35, LocalizedLabel.Toggle);
            music = AddVolume("背景音乐", 117, true, out musicReadout);
            effects = AddVolume("游戏音效", 168, false, out effectsReadout);
            if (isTouchMode)
            {
                Forge.ForgeUi.Label(displayPage, "按键大小", 16, Paper, TextAnchor.MiddleLeft, 26, 117, 150, 40);
                string[] sizeLabels = { "小", "中", "大" };
                touchSizeButtons = new Button[3];
                for (int i = 0; i < 3; i++)
                {
                    int preset = i;
                    touchSizeButtons[i] = PixelButton(displayPage, sizeLabels[i], 16, ButtonBlue, Paper,
                        236 + i * 84, 117, 76, 40, () =>
                        {
                            MobileControls.SetScalePreset(preset);
                            RefreshTouchControlsPage();
                        });
                }
                touchOpacitySlider = AddTouchOpacitySlider("按键透明度", 168, out touchOpacityReadout);
            }
            else
            {
                Forge.ForgeUi.Label(displayPage, "显示模式", 16, Paper, TextAnchor.MiddleLeft, 26, 117, 160, 40);
                screenMode = PixelButton(displayPage, "", 16, ButtonBlue, Paper, 320, 117, 164, 40, ToggleFullscreen);
                if (!WebRuntimeBridge.IsWebGLBuild)
                {
                    Forge.ForgeUi.Label(displayPage, "垂直同步", 16, Paper, TextAnchor.MiddleLeft, 26, 168, 160, 40);
                    vsync = PixelButton(displayPage, "", 16, ButtonBlue, Paper, 320, 168, 164, 40, ToggleVSync);
                }
            }

            Forge.ForgeUi.Box(main, "Action Separator", ButtonBlue, 20, 226, 464, 1);
            if (leave != null)
                PixelButton(main, leaveLabel, 17, ButtonBlue, Aqua, 20, 238, 464, 37, () =>
                {
                    Close(notifyClosed: false);
                    leave();
                });

            if (WebRuntimeBridge.IsWebGLBuild)
            {
                PixelButton(main, "重置进度", 16, ButtonBlue, Paper, 20, footerY, 464, 38,
                    () => Ask("确定清除所有游戏进度？", ResetProgress));
            }
            else
            {
                PixelButton(main, "重置进度", 16, ButtonBlue, Paper, 20, footerY, 228, 38,
                    () => Ask("确定清除所有游戏进度？", ResetProgress));
                PixelButton(main, "结束游戏", 16, DangerPlate, Danger, 256, footerY, 228, 38,
                    () => Ask("确定结束游戏？", Quit));
            }

            confirm = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(panel.transform, "Confirmation"));
            confirmMessage = Forge.ForgeUi.Label(confirm, "", 22, Paper, TextAnchor.MiddleCenter, 20, 108, 464, 72);
            PixelButton(confirm, "取消", 16, ButtonBlue, Paper, 20, footerY, 228, 38, Back);
            PixelButton(confirm, "确认", 16, DangerPlate, Danger, 256, footerY, 228, 38, () =>
            {
                var action = confirmed;
                Close(notifyClosed: false);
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

        Slider AddTouchOpacitySlider(string caption, int y, out Text readout)
        {
            var recess = Forge.ForgeUi.Box(displayPage, "Touch Opacity Recess", Plate, 20, y - 2, 464, 42);
            ApplySkin(recess, buttonArt);
            Forge.ForgeUi.Label(displayPage, caption, 16, Paper, TextAnchor.MiddleLeft, 34, y, 112, 38);
            var track = Forge.ForgeUi.Box(displayPage, caption, ButtonBlue, 152, y + 9, 264, 20, raycast: true);
            ApplySkin(track, buttonArt);
            track.pixelsPerUnitMultiplier = 9f;
            var fillArea = Forge.ForgeUi.Fill(Forge.ForgeUi.Node(track.transform, "Fill Rail"));
            const float inset = 17f;
            fillArea.offsetMin = new Vector2(inset, 4);
            fillArea.offsetMax = new Vector2(-inset, -4);
            var fill = Forge.ForgeUi.Box(fillArea, "Opacity Fill", Aqua, 0, 0, 0, 0);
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
            slider.minValue = 0.30f;
            slider.maxValue = 1.00f;
            slider.targetGraphic = handle;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            readout = Forge.ForgeUi.Label(displayPage, "", 16, Aqua, TextAnchor.MiddleRight, 424, y, 48, 38, false);
            var label = readout;
            slider.value = MobileControls.Opacity;
            label.text = Percent(slider.value);
            slider.onValueChanged.AddListener(value =>
            {
                MobileControls.SetOpacity(value);
                label.text = Percent(value);
            });
            return slider;
        }

        void RefreshTouchControlsPage()
        {
            if (touchSizeButtons != null)
            {
                int current = MobileControls.ScalePreset;
                for (int i = 0; i < touchSizeButtons.Length; i++)
                {
                    bool selected = i == current;
                    SetButtonTone(touchSizeButtons[i], selected ? TabActive : ButtonBlue);
                    Forge.ForgeUi.TextOf(touchSizeButtons[i]).color = selected ? Aqua : Paper;
                }
            }
            if (touchOpacitySlider != null)
            {
                touchOpacitySlider.SetValueWithoutNotify(MobileControls.Opacity);
                if (touchOpacityReadout != null)
                    touchOpacityReadout.text = Percent(touchOpacitySlider.value);
            }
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
            if (isTouchMode)
            {
                RefreshTouchControlsPage();
                return;
            }
            Forge.ForgeUi.SetLabel(screenMode, FullscreenEnabled ? "全屏" : "窗口");
            if (vsync != null)
                Forge.ForgeUi.SetLabel(vsync, QualitySettings.vSyncCount > 0 ? "开启" : "关闭");
        }

        static bool FullscreenEnabled => WebRuntimeBridge.IsWebGLBuild
            ? WebRuntimeBridge.IsFullscreen()
            : PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestoreDisplaySettings()
        {
            if (WebRuntimeBridge.IsWebGLBuild) return;
            if (PlayerPrefs.HasKey(FullscreenKey))
                Screen.fullScreenMode = FullscreenEnabled ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            if (PlayerPrefs.HasKey(VSyncKey))
                QualitySettings.vSyncCount = PlayerPrefs.GetInt(VSyncKey);
        }

        void ToggleFullscreen()
        {
            if (WebRuntimeBridge.IsWebGLBuild)
            {
                bool targetFullscreen = !FullscreenEnabled;
                WebRuntimeBridge.ToggleWebFullscreen();
                Forge.ForgeUi.SetLabel(screenMode, targetFullscreen ? "全屏" : "窗口");
                return;
            }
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

        static void AddBeadPointerEvent(EventTrigger trigger, EventTriggerType type, Action handler)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => handler());
            trigger.triggers.Add(entry);
        }

        public void ConfigureChapterBeads(int count, int currentStep, Func<int, bool> isCleared,
            Func<int, bool> isUnlocked, Action<int> onSelect)
        {
            beadCount = Mathf.Clamp(count, 0, beadButtons.Length);
            beadCurrentStep = beadCount > 0 ? Mathf.Clamp(currentStep, 0, beadCount - 1) : -1;
            hoveredBead = -1;
            onBeadSelect = onSelect;
            for (int i = 0; i < beadButtons.Length; i++)
            {
                bool used = i < beadCount;
                beadButtons[i].gameObject.SetActive(used);
                if (!used)
                {
                    beadCleared[i] = false;
                    beadUnlocked[i] = false;
                    continue;
                }
                beadCleared[i] = isCleared != null && isCleared(i);
                beadUnlocked[i] = isUnlocked != null && isUnlocked(i);
                beadButtons[i].interactable = i != beadCurrentStep && beadUnlocked[i];
            }
            beadRow.gameObject.SetActive(beadCount > 0);
        }

        void ClickBead(int step)
        {
            if (step < 0 || step >= beadCount || step == beadCurrentStep || !beadUnlocked[step]) return;
            var select = onBeadSelect;
            Close(notifyClosed: false);
            select?.Invoke(step);
        }

        void StopBeadAnimation()
        {
            if (beadAnimRoutine != null && host != null)
                host.StopCoroutine(beadAnimRoutine);
            beadAnimRoutine = null;
        }

        void ApplyHeaderBeadsFrame(float elapsed, float dt, bool instant)
        {
            if (beadCount <= 0) return;
            const float spacing = 32f;
            float wave = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.6f);
            Vector2 activePos = Vector2.zero;
            float activeReveal = 0f;
            Vector2 hoverPos = Vector2.zero;
            float hoverReveal = 0f;
            bool showHover = false;

            for (int i = 0; i < beadCount; i++)
            {
                bool isCurrent = i == beadCurrentStep;
                bool unlocked = beadUnlocked[i];
                bool cleared = beadCleared[i];
                bool isHovered = i == hoveredBead && !isCurrent && unlocked;

                float progress = instant ? 1f : Mathf.Clamp01((elapsed - i * .045f) / .26f);
                float reveal = 1f - Mathf.Pow(1f - progress, 3f);

                var rect = (RectTransform)beadButtons[i].transform;
                float x = (i - (beadCount - 1) * .5f) * spacing;
                float restY = isHovered ? 2.5f : (isCurrent ? 1f : 0f);
                float y = progress < 1f
                    ? Mathf.Lerp(-6f, restY, reveal)
                    : instant ? restY : Mathf.Lerp(rect.anchoredPosition.y, restY, 1f - Mathf.Exp(-18f * dt));
                Vector2 pos = new Vector2(x, y);
                rect.anchoredPosition = pos;
                rect.sizeDelta = isCurrent || isHovered ? new Vector2(25f, 25f) : new Vector2(22f, 22f);

                float targetScale = Mathf.Lerp(.74f, isHovered ? 1.12f : 1f, reveal);
                rect.localScale = instant
                    ? Vector3.one * targetScale
                    : Vector3.Lerp(rect.localScale, Vector3.one * targetScale, 1f - Mathf.Exp(-22f * dt));

                beadSockets[i].color = new Color(6f / 255f, 18f / 255f, 26f / 255f,
                    (isCurrent || unlocked ? .78f : .48f) * reveal);

                var core = beadCores[i];
                core.rectTransform.sizeDelta = isCurrent || isHovered ? new Vector2(16f, 16f) : new Vector2(13f, 13f);
                Color coreColor = isCurrent
                    ? (Color)HeaderBeadCurrent
                    : cleared
                        ? (Color)HeaderBeadCleared
                        : unlocked
                            ? (Color)HeaderBeadUnlocked
                            : (Color)HeaderBeadLocked;
                if (isHovered)
                    coreColor = Color.Lerp(coreColor, HeaderBeadCurrent, .55f);
                coreColor.a *= reveal;
                core.color = coreColor;

                if (isCurrent)
                {
                    activePos = pos;
                    activeReveal = reveal;
                }
                if (isHovered)
                {
                    hoverPos = pos;
                    hoverReveal = reveal;
                    showHover = true;
                }
            }

            beadActiveGlow.gameObject.SetActive(beadCurrentStep >= 0);
            if (beadCurrentStep >= 0)
            {
                beadActiveGlow.rectTransform.anchoredPosition = activePos;
                float glowSize = Mathf.Lerp(36f, 44f, wave);
                beadActiveGlow.rectTransform.sizeDelta = new Vector2(glowSize, glowSize);
                beadActiveGlow.color = new Color(Aqua.r, Aqua.g, Aqua.b,
                    Mathf.Lerp(.18f, .38f, wave) * activeReveal);
            }

            beadHoverRing.gameObject.SetActive(showHover);
            if (showHover)
            {
                beadHoverRing.rectTransform.anchoredPosition = hoverPos;
                float ringSize = Mathf.Lerp(30f, 33f, wave);
                beadHoverRing.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);
                beadHoverRing.color = new Color(Aqua.r, Aqua.g, Aqua.b, .84f * hoverReveal);
            }
        }

        IEnumerator AnimateHeaderBeads()
        {
            float elapsed = 0f;
            while (IsOpen && beadCount > 0)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                ApplyHeaderBeadsFrame(elapsed, dt, instant: false);
                yield return null;
            }
            beadAnimRoutine = null;
        }

        public void Open()
        {
            EventSystem.current?.SetSelectedGameObject(null);
            confirmed = null;
            closeOnCancel = false;
            hoveredBead = -1;
            confirm.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
            music.SetValueWithoutNotify(AudioMixConfig.MusicVolume);
            effects.SetValueWithoutNotify(AudioMixConfig.EffectsVolume);
            musicReadout.text = Percent(music.value);
            effectsReadout.text = Percent(effects.value);
            if (isTouchMode) RefreshTouchControlsPage();
            ShowPage(Page.Audio);
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            StopBeadAnimation();
            if (beadCount > 0)
            {
                for (int i = 0; i < beadCount; i++)
                    beadButtons[i].transform.localScale = Vector3.one * .74f;
                ApplyHeaderBeadsFrame(0f, 0f, instant: host == null);
                if (host != null)
                    beadAnimRoutine = host.StartCoroutine(AnimateHeaderBeads());
            }
        }

        public void OpenQuitConfirm()
        {
            StopBeadAnimation();
            if (beadRow != null) beadRow.gameObject.SetActive(false);
            closeOnCancel = true;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Ask("确定结束游戏？", Quit);
        }

        public void Back()
        {
            if (!confirm.gameObject.activeSelf)
            {
                Close();
                return;
            }
            if (closeOnCancel)
            {
                closeOnCancel = false;
                Close(notifyClosed: false);
                return;
            }
            EventSystem.current?.SetSelectedGameObject(null);
            confirmed = null;
            hoveredBead = -1;
            confirm.gameObject.SetActive(false);
            main.gameObject.SetActive(true);
        }

        public void Close() => Close(notifyClosed: true);

        void Close(bool notifyClosed)
        {
            if (!IsOpen) return;
            StopBeadAnimation();
            hoveredBead = -1;
            EventSystem.current?.SetSelectedGameObject(null);
            root.gameObject.SetActive(false);
            confirmed = null;
            PlayerPrefs.Save();
            if (notifyClosed) onClosed?.Invoke();
        }

        void Ask(string message, Action action)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            hoveredBead = -1;
            if (beadHoverRing != null) beadHoverRing.gameObject.SetActive(false);
            LocalizedLabel.Set(confirmMessage, message);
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
        static readonly Color32 GlassSolid = new Color32(10, 24, 34, 245);
        static readonly Color32 CardInset = new Color32(10, 23, 33, 240);
        static readonly Color32 BorderTint = new Color32(94, 168, 178, 150);
        static readonly Color32 AccentCyan = new Color32(142, 252, 244, 255);
        static readonly Color32 AccentGold = new Color32(255, 226, 138, 255);
        static readonly Color32 AccentAmber = new Color32(255, 214, 122, 255);
        static readonly Color32 PaperText = new Color32(250, 253, 255, 255);
        static readonly Color32 MutedText = new Color32(214, 234, 242, 255);
        static readonly Color32 BtnIdle = new Color32(22, 52, 65, 224);
        static readonly Color32 BtnPrimary = new Color32(34, 96, 106, 245);
        static readonly Color32 BtnDanger = new Color32(72, 42, 46, 235);

        const float HintWidth = 410f;
        const float SolverTimeoutSeconds = 30f;
        const int SolverMaxNodes = 100000;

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
        readonly Action<int> onSelectChapterStep;
        readonly Action<PointerEventData> onUndoDown;
        readonly Action<PointerEventData> onUndoExit;
        readonly Action<PointerEventData> onUndoUp;
        readonly Func<Position> getLivePosition;
        readonly Func<Level> getCurrentLevel;
        readonly Func<LevelBoard> getBoardView;
        readonly Func<int> getLevelIndex;
        readonly Func<bool> getIsTutorial;
        readonly Func<int> getTutorialStep;
        readonly Func<float> getBoardRightCanvasX;

        RectTransform controls;
        RectTransform rightThumbUndoHost;
        RectTransform mobileTopBar;
        Button undoButton;
        Button restartButton;
        Button hintButton;
        Button hintKeyButton;
        Image hintKeyBg;
        Outline hintKeyGlow;
        CanvasGroup hintButtonGroup;
        Image hintButtonBg;
        Outline hintButtonGlow;
        CanvasGroup undoButtonGroup;
        bool canUndoState;
        Rect lastFitSafeArea;
        Vector2 lastHintCanvasSize;
        bool hintLayoutDirty;

        // Subtle one-shot breathing glow on the ? icon
        Coroutine hintGlowRoutine;
        bool hintGlowConsumed;

        // Continuous breathing pulse on bottom-left [H] button when stuck in unsolvable state
        Coroutine hintKeyPulseRoutine;
        bool hintKeyPulseActive;

        // Diegetic chapter progress beads (top-center, outside rotating board)
        RectTransform beadBar;
        Image[] beadSockets;
        Image[] beadCores;
        Image beadActiveGlow;
        Coroutine beadPulseRoutine;

        // Transient standalone clear banner (created lazily only for standalone levels)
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
        RectTransform hintBackdrop;
        RectTransform hintPanel;
        CanvasGroup hintPanelGroup;
        Text hintHeaderText;
        ScrollRect hintScrollRect;
        LayoutElement hintScrollLayout;
        RectTransform hintContentRoot;
        RectTransform stage1Section;
        RectTransform stage3Section;
        RectTransform stage3Body;
        Button hintAdvanceButton;
        Text hintAdvanceLabel;
        int hintStage; // 0 = closed, 1..2 = open stage
        Coroutine solverRoutine;
        bool hintContentBuiltForLevel;
        int hintBuiltLevelIndex = -1;
        readonly HashSet<string> hintedStates = new HashSet<string>();

        PausePanel pausePanel;

        public bool IsHintOpen => hintPanel != null && hintPanel.gameObject.activeSelf;
        public bool IsQuickHintOpen { get; private set; }
        public int HintUseCount => hintedStates.Count;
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
            Action onExitTutorialClick,
            Action<int> onSelectChapterStep = null,
            Func<float> getBoardRightCanvasX = null)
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
            this.onSelectChapterStep = onSelectChapterStep;
            this.getBoardRightCanvasX = getBoardRightCanvasX;

            BuildControls();
            BuildChapterBeads();
            BuildHintDropdown();
            BuildPauseMenu();
            audio?.BindButtons(controls);
            MobileControls.PreferencesChanged += OnTouchPreferencesChanged;
        }

        public void Dispose()
        {
            MobileControls.PreferencesChanged -= OnTouchPreferencesChanged;
        }

        void OnTouchPreferencesChanged()
        {
            ApplyTouchUndoStyle();
            hintLayoutDirty = true;
            if (IsHintOpen) LayoutHintPanel();
        }

        void ApplyTouchUndoStyle()
        {
            if (!WebRuntimeBridge.UseTouchControls) return;
            if (rightThumbUndoHost != null)
                rightThumbUndoHost.localScale = Vector3.one * MobileControls.EffectiveClusterScale(canvasRoot);
            if (undoButtonGroup != null)
                undoButtonGroup.alpha = (canUndoState ? 1f : 0.52f) * MobileControls.Opacity;
        }

        public void OnLevelLoaded()
        {
            CloseHint();
            ClosePause();
            StopHintGlow();
            SetUnsolvableHintPulse(false);
            hintGlowConsumed = false;
            hintContentBuiltForLevel = false;
            hintBuiltLevelIndex = -1;
            hintedStates.Clear();
            ApplyTutorialHintOpacity();
            RefreshChapterBeads();
            if (getLevelIndex() == LevelDefinition.StandaloneIndex) return;
            ShowFirstTimeMechanismToast();
            ShowFirstTimeHintCallout();
        }

        public void RefreshUndoInteractable(bool canUndo)
        {
            canUndoState = canUndo;
            if (undoButton != null) undoButton.interactable = canUndo;
            if (undoButtonGroup != null)
                undoButtonGroup.alpha = WebRuntimeBridge.UseTouchControls
                    ? (canUndo ? 1f : 0.52f) * MobileControls.Opacity
                    : (canUndo ? 1f : 0.68f);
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
            SetUnsolvableHintPulse(false);

            var level = getCurrentLevel();
            if (level == null) return;

            int idx = getLevelIndex();
            if (!hintContentBuiltForLevel || hintBuiltLevelIndex != idx)
                RebuildHintContent(idx, level, getBoardView());

            hintStage = 1;
            stage1Section.gameObject.SetActive(true);
            ApplyHintStageVisibility();
            hintPanel.gameObject.SetActive(true);
            LayoutHintPanel();
            if (hintBackdrop != null && controls != null)
                hintBackdrop.SetSiblingIndex(controls.GetSiblingIndex());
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
            if (hintBackdrop != null) hintBackdrop.gameObject.SetActive(false);
            ApplyHintButtonVisual(active: false);
        }

        public void ToggleQuickHint()
        {
            ClearSelection();
            if (IsPauseOpen) return;
            if (IsHintOpen) CloseHint();
            else OpenQuickHint();
        }

        public void OpenQuickHint()
        {
            OpenHint();
            if (!IsHintOpen) return;
            IsQuickHintOpen = true;
            hintStage = 2;
            ApplyHintStageVisibility();
            stage1Section.gameObject.SetActive(false);
            LocalizedLabel.Set(hintHeaderText, "下一步提示");
            StartLiveSolverForStage3();
        }

        public void OpenPause()
        {
            ClearSelection();
            if (IsHintOpen) CloseHint();
            DismissMechanismToastImmediately();
            DismissHintCalloutImmediately();
            HideChapterBeads();
            ConfigurePauseBeads();
            pausePanel.Open();
        }

        public void ClosePause() => pausePanel?.Close();
        public void BackFromPause() => pausePanel?.Back();

        // ----------------------------------------------------------- persistent controls

        void BuildControls()
        {
            controls = NewAnchoredRect(canvasRoot, "Level Controls", Vector2.zero, Vector2.one,
                Vector2.one * .5f, Vector2.zero, Vector2.zero);

            bool touch = WebRuntimeBridge.UseTouchControls;
            if (touch)
            {
                rightThumbUndoHost = NewAnchoredRect(controls, "RightThumbUndoHost",
                    Vector2.right, Vector2.right, Vector2.right, Vector2.zero, Vector2.zero);
                var undoPlate = MobileControls.ActionPlate(rightThumbUndoHost, "Btn_Undo", "撤销",
                    MobileControls.UndoPosition, MobileControls.UndoSize);
                undoPlate.rectTransform.anchorMin = undoPlate.rectTransform.anchorMax = Vector2.right;
                undoButton = MobileControls.TouchButton(undoPlate);
                undoButton.onClick.AddListener(() =>
                {
                    ClearSelection();
                    onUndoClick?.Invoke();
                });
                undoButtonGroup = undoButton.gameObject.AddComponent<CanvasGroup>();
                var trigger = undoButton.gameObject.AddComponent<EventTrigger>();
                AddPointerEvent(trigger, EventTriggerType.PointerDown, onUndoDown);
                AddPointerEvent(trigger, EventTriggerType.PointerExit, onUndoExit);
                AddPointerEvent(trigger, EventTriggerType.PointerUp, onUndoUp);

                float refScale = MobileControls.ReferenceScale(canvasRoot);
                mobileTopBar = NewAnchoredRect(controls, "MobileTopBar",
                    Vector2.up, Vector2.up, Vector2.up, new Vector2(20f, -20f), new Vector2(316f, 58f));
                mobileTopBar.localScale = Vector3.one * refScale;

                BuildMobileTopButton(mobileTopBar, "Btn_Pause", "暂停", 0f, 98f, OpenPause);
                restartButton = BuildMobileTopButton(mobileTopBar, "Btn_Restart", "重开", 108f, 98f, () =>
                {
                    ClearSelection();
                    onRestartClick?.Invoke();
                });
                hintKeyButton = BuildMobileTopButton(mobileTopBar, "Btn_HintKey", "提示", 216f, 98f, ToggleQuickHint);
                hintKeyBg = hintKeyButton.GetComponent<Image>();
                hintKeyGlow = hintKeyButton.gameObject.AddComponent<Outline>();
                hintKeyGlow.effectColor = new Color32(126, 238, 232, 0);
                hintKeyGlow.effectDistance = new Vector2(1.5f, 1.5f);

                float hintOffsetX = -(20f + MobileControls.WeChatCapsuleRightInset());
                var qRect = NewAnchoredRect(controls, "Btn_Hint",
                    Vector2.one, Vector2.one, Vector2.one,
                    new Vector2(hintOffsetX, -20f), new Vector2(58f, 58f));
                qRect.localScale = Vector3.one * refScale;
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

                var qText = HubUi.NewText(qRect, "QuestionMark", "?", 28, AccentCyan,
                    TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(54f, 54f));
                qText.fontStyle = FontStyle.Bold;
                AddShadowOutline(qText);

                ApplyTouchUndoStyle();
                FitTouchControls();
                return;
            }

            undoButton = BuildActionButton(controls, "Btn_Undo", "Z", 2, "撤销",
                new Vector2(24f, 24f), new Vector2(112f, 48f), () =>
                {
                    ClearSelection();
                    onUndoClick?.Invoke();
                });
            undoButtonGroup = undoButton.gameObject.AddComponent<CanvasGroup>();
            var pcTrigger = undoButton.gameObject.AddComponent<EventTrigger>();
            AddPointerEvent(pcTrigger, EventTriggerType.PointerDown, onUndoDown);
            AddPointerEvent(pcTrigger, EventTriggerType.PointerExit, onUndoExit);
            AddPointerEvent(pcTrigger, EventTriggerType.PointerUp, onUndoUp);

            restartButton = BuildActionButton(controls, "Btn_Restart", "R", 7, "重开",
                new Vector2(146f, 24f), new Vector2(112f, 48f), () =>
                {
                    ClearSelection();
                    onRestartClick?.Invoke();
                });

            hintKeyButton = BuildActionButton(controls, "Btn_HintKey", "H", -1, "提示",
                new Vector2(268f, 24f), new Vector2(112f, 48f), ToggleQuickHint,
                Resources.Load<Texture2D>("Art/Tutorial/HintKey"));
            hintKeyBg = hintKeyButton.GetComponent<Image>();
            hintKeyGlow = hintKeyButton.gameObject.AddComponent<Outline>();
            hintKeyGlow.effectColor = new Color32(126, 238, 232, 0);
            hintKeyGlow.effectDistance = new Vector2(1.5f, 1.5f);

            var pauseAnchor = Forge.ForgeUi.Place(Forge.ForgeUi.Node(controls, "Btn_Pause"), 24, 28, 91, 36);
            HubGame.HubKeyButton(pauseAnchor, "Esc", "暂停", 0, 91, OpenPause);

            // Question-mark icon button (?)
            var qRectPc = NewAnchoredRect(controls, "Btn_Hint",
                Vector2.one, Vector2.one, Vector2.one,
                new Vector2(-24f, -28f), new Vector2(38f, 36f));
            hintButtonBg = qRectPc.gameObject.AddComponent<Image>();
            hintButtonBg.sprite = rounded;
            hintButtonBg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(hintButtonBg, hintButtonArt);
            hintButtonBg.color = GlassBg;
            hintButtonGlow = qRectPc.gameObject.AddComponent<Outline>();
            hintButtonGlow.effectColor = BorderTint;
            hintButtonGlow.effectDistance = new Vector2(1.5f, 1.5f);
            hintButtonGroup = qRectPc.gameObject.AddComponent<CanvasGroup>();

            hintButton = qRectPc.gameObject.AddComponent<Button>();
            hintButton.targetGraphic = hintButtonBg;
            ConfigureButtonTransition(hintButton);
            hintButton.onClick.AddListener(ToggleHint);

            var qTextPc = HubUi.NewText(qRectPc, "QuestionMark", "?", 21, AccentCyan,
                TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(36f, 34f));
            qTextPc.fontStyle = FontStyle.Bold;
            AddShadowOutline(qTextPc);
        }

        Button BuildMobileTopButton(RectTransform parent, string name, string caption, float x, float width, Action onClick)
        {
            var rect = NewAnchoredRect(parent, name,
                Vector2.up, Vector2.up, Vector2.up, new Vector2(x, 0f), new Vector2(width, 58f));
            var bg = rect.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(bg, hintButtonArt);
            bg.color = HintButtonTone(new Color32(28, 60, 76, 236));
            var btn = MobileControls.TouchButton(bg);
            if (onClick != null) btn.onClick.AddListener(() => onClick());
            var label = HubUi.NewText(rect, "Label", caption, 23, PaperText,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width - 8f, 54f));
            label.fontStyle = FontStyle.Bold;
            AddShadowOutline(label);
            return btn;
        }

        public void FitTouchControls()
        {
            MobileControls.FitSafeArea(controls);
            lastFitSafeArea = Screen.safeArea;
        }

        public void RefreshHintLayoutIfNeeded()
        {
            var canvasRect = canvasRoot as RectTransform;
            Vector2 canvasSize = canvasRect != null ? canvasRect.rect.size : Vector2.zero;
            bool changed = Screen.safeArea != lastFitSafeArea || canvasSize != lastHintCanvasSize || hintLayoutDirty;
            if (!changed) return;
            if (WebRuntimeBridge.UseTouchControls) FitTouchControls();
            lastHintCanvasSize = canvasSize;
            hintLayoutDirty = false;
            if (IsHintOpen) LayoutHintPanel();
        }

        Button BuildActionButton(RectTransform parent, string name, string keyLabel, int keyIndex, string actionLabel,
            Vector2 offset, Vector2 size, Action onClick, Texture2D keyTexture = null)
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
            if (keyTexture != null)
            {
                var keyRect = HubUi.NewRect(rect, keyLabel, keyPosition, Vector2.one * 38f);
                var keyImage = keyRect.gameObject.AddComponent<RawImage>();
                keyImage.texture = keyTexture;
                keyImage.raycastTarget = false;
            }
            else if (keyIndex >= 0 && TutorialKeycaps.Texture is Texture2D texture)
                TutorialKeycaps.Create(rect, keyLabel, keyPosition, 38f, keyIndex, texture);
            else
                HubUi.NewText(rect, "Key", keyLabel, 20, PaperText, TextAnchor.MiddleCenter,
                    keyPosition, new Vector2(38f, 38f));

            var cap = HubUi.NewText(rect, "Label", actionLabel, 19, PaperText,
                TextAnchor.MiddleCenter, new Vector2(19f, 0f), new Vector2(56f, 34f));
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

        public void SetUnsolvableHintPulse(bool active)
        {
            if (hintKeyPulseActive == active) return;
            hintKeyPulseActive = active;
            if (!active)
            {
                if (hintKeyPulseRoutine != null)
                {
                    host.StopCoroutine(hintKeyPulseRoutine);
                    hintKeyPulseRoutine = null;
                }
                if (hintKeyButton != null) hintKeyButton.transform.localScale = Vector3.one;
                if (hintKeyBg != null)
                    hintKeyBg.color = WebRuntimeBridge.UseTouchControls
                        ? HintButtonTone(new Color32(28, 60, 76, 236))
                        : (Color)new Color32(16, 28, 43, 230);
                if (hintKeyGlow != null)
                {
                    hintKeyGlow.effectColor = new Color32(126, 238, 232, 0);
                    hintKeyGlow.effectDistance = new Vector2(1.5f, 1.5f);
                }
                return;
            }
            if (hintKeyButton != null && hintKeyPulseRoutine == null)
                hintKeyPulseRoutine = host.StartCoroutine(PlayUnsolvableHintPulse());
        }

        IEnumerator PlayUnsolvableHintPulse()
        {
            float t = 0f;
            while (hintKeyPulseActive)
            {
                if (IsAnyOverlayOpen)
                {
                    if (hintKeyButton != null) hintKeyButton.transform.localScale = Vector3.one;
                    if (hintKeyBg != null)
                        hintKeyBg.color = WebRuntimeBridge.UseTouchControls
                            ? HintButtonTone(new Color32(28, 60, 76, 236))
                            : (Color)new Color32(16, 28, 43, 230);
                    if (hintKeyGlow != null) hintKeyGlow.effectColor = new Color32(126, 238, 232, 0);
                    yield return null;
                    continue;
                }

                t += Time.unscaledDeltaTime;
                float k = 0.5f - 0.5f * Mathf.Cos(t * 3.4f);
                if (hintKeyButton != null)
                    hintKeyButton.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.075f, k);
                if (hintKeyBg != null)
                {
                    Color idle = WebRuntimeBridge.UseTouchControls
                        ? HintButtonTone(new Color32(28, 60, 76, 236))
                        : (Color)new Color32(16, 28, 43, 230);
                    Color active = WebRuntimeBridge.UseTouchControls
                        ? HintButtonTone(new Color32(46, 112, 128, 245))
                        : (Color)new Color32(34, 82, 98, 245);
                    hintKeyBg.color = Color.Lerp(idle, active, k);
                }
                if (hintKeyGlow != null)
                {
                    hintKeyGlow.effectColor = new Color32(126, 238, 232, (byte)Mathf.RoundToInt(Mathf.Lerp(70f, 235f, k)));
                    float dist = Mathf.Lerp(1.5f, 3.2f, k);
                    hintKeyGlow.effectDistance = new Vector2(dist, dist);
                }
                yield return null;
            }
            hintKeyPulseRoutine = null;
        }

        // ----------------------------------------------------------- diegetic chapter beads

        static readonly Color32 BeadSocketColor = new Color32(6, 18, 26, 145);
        static readonly Color32 BeadUnreachedColor = new Color32(142, 188, 198, 56);
        static readonly Color32 BeadClearedColor = new Color32(138, 228, 220, 188);
        static readonly Color32 BeadCurrentColor = new Color32(236, 252, 250, 245);
        static readonly Color32 BeadExColor = new Color32(255, 224, 152, 245);
        static readonly Color32 BeadExGlowColor = new Color32(255, 206, 112, 255);

        void BuildChapterBeads()
        {
            const int maxBeads = Campaign.LevelsPerChapter;
            beadBar = NewAnchoredRect(canvasRoot, "ChapterProgressBeads",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(140f, 24f));

            var cg = beadBar.gameObject.AddComponent<CanvasGroup>();
            cg.interactable = false;
            cg.blocksRaycasts = false;

            beadActiveGlow = HubUi.NewImage(beadBar, "ActiveGlow", Vector2.zero, new Vector2(28f, 28f),
                HubArt.Glow, new Color(AccentCyan.r / 255f, AccentCyan.g / 255f, AccentCyan.b / 255f, 0.28f));
            beadActiveGlow.raycastTarget = false;
            beadActiveGlow.gameObject.SetActive(false);

            beadSockets = new Image[maxBeads];
            beadCores = new Image[maxBeads];
            for (int i = 0; i < maxBeads; i++)
            {
                var socket = HubUi.NewImage(beadBar, "Socket " + i, Vector2.zero, new Vector2(12f, 12f),
                    HubArt.Circle, BeadSocketColor);
                socket.raycastTarget = false;
                beadSockets[i] = socket;

                var core = HubUi.NewImage(socket.rectTransform, "Core", Vector2.zero, new Vector2(7f, 7f),
                    HubArt.Circle, BeadUnreachedColor);
                core.raycastTarget = false;
                beadCores[i] = core;
            }

            beadBar.gameObject.SetActive(false);
        }

        void RefreshChapterBeads()
        {
            if (beadPulseRoutine != null)
            {
                host.StopCoroutine(beadPulseRoutine);
                beadPulseRoutine = null;
            }
            if (beadBar == null) return;

            int idx = getLevelIndex();
            bool standalone = idx == LevelDefinition.StandaloneIndex;
            if (standalone)
            {
                beadBar.gameObject.SetActive(false);
                return;
            }

            bool isTutorial = getIsTutorial != null && getIsTutorial();
            bool isEx = !isTutorial && idx >= Campaign.VisibleLevels;
            int count = isEx ? 1 : (isTutorial ? Mathf.Min(GameSession.TutorialCount, beadSockets.Length) : Campaign.LevelsPerChapter);
            int currentStep = isEx
                ? 0
                : isTutorial
                    ? Mathf.Clamp(getTutorialStep != null ? getTutorialStep() : 0, 0, count - 1)
                    : idx % Campaign.LevelsPerChapter;
            int chapter = isTutorial ? -1 : Campaign.Chapter(idx);

            const float spacing = 22f;
            float startX = -(count - 1) * 0.5f * spacing;
            Vector2 activePos = Vector2.zero;

            for (int i = 0; i < beadSockets.Length; i++)
            {
                bool used = i < count;
                beadSockets[i].gameObject.SetActive(used);
                if (!used) continue;

                Vector2 pos = new Vector2(startX + i * spacing, 0f);
                beadSockets[i].rectTransform.anchoredPosition = pos;
                bool isCurrent = i == currentStep;
                bool isCleared = isEx
                    ? PlayerPrefs.GetInt(GameSession.HiddenClearedKey, 0) != 0
                    : GameSession.IsPalaceStepCleared(chapter, i);

                beadSockets[i].rectTransform.sizeDelta = isCurrent ? new Vector2(14f, 14f) : new Vector2(12f, 12f);
                beadCores[i].rectTransform.sizeDelta = isCurrent ? new Vector2(9f, 9f) : new Vector2(7f, 7f);
                beadCores[i].color = isCurrent
                    ? (isEx ? BeadExColor : BeadCurrentColor)
                    : isCleared
                        ? BeadClearedColor
                        : BeadUnreachedColor;

                if (isCurrent) activePos = pos;
            }

            beadBar.gameObject.SetActive(true);
            beadActiveGlow.rectTransform.anchoredPosition = activePos;
            beadActiveGlow.gameObject.SetActive(true);
            beadPulseRoutine = host.StartCoroutine(PulseActiveBead(isEx ? BeadExGlowColor : AccentCyan));
        }

        IEnumerator PulseActiveBead(Color32 glowTint)
        {
            float t = 0f;
            while (beadActiveGlow != null && beadBar != null && beadBar.gameObject.activeSelf)
            {
                t += Time.unscaledDeltaTime;
                float wave = 0.5f + 0.5f * Mathf.Sin(t * 2.4f);
                float alpha = Mathf.Lerp(0.16f, 0.40f, wave);
                float size = Mathf.Lerp(24f, 30f, wave);
                beadActiveGlow.color = new Color(glowTint.r / 255f, glowTint.g / 255f, glowTint.b / 255f, alpha);
                beadActiveGlow.rectTransform.sizeDelta = new Vector2(size, size);
                yield return null;
            }
            beadPulseRoutine = null;
        }

        void HideChapterBeads()
        {
            if (beadPulseRoutine != null)
            {
                host.StopCoroutine(beadPulseRoutine);
                beadPulseRoutine = null;
            }
            if (beadBar != null) beadBar.gameObject.SetActive(false);
        }

        void ConfigurePauseBeads()
        {
            if (pausePanel == null) return;
            int idx = getLevelIndex();
            bool isTutorial = getIsTutorial != null && getIsTutorial();
            if (idx == LevelDefinition.StandaloneIndex || (!isTutorial && idx >= Campaign.VisibleLevels))
            {
                pausePanel.ConfigureChapterBeads(0, -1, null, null, null);
                return;
            }
            int chapter = isTutorial ? -1 : Campaign.Chapter(idx);
            int count = GameSession.PalaceStepCount(chapter);
            int currentStep = isTutorial
                ? Mathf.Clamp(getTutorialStep != null ? getTutorialStep() : 0, 0, count - 1)
                : idx % Campaign.LevelsPerChapter;
            pausePanel.ConfigureChapterBeads(
                count,
                currentStep,
                step => GameSession.IsPalaceStepCleared(chapter, step),
                step => GameSession.IsPalaceStepUnlocked(chapter, step),
                onSelectChapterStep);
        }

        // ----------------------------------------------------------- standalone clear banner

        void EnsureStandaloneBanner()
        {
            if (entryBanner != null) return;
            entryBanner = NewAnchoredRect(canvasRoot, "StandaloneClearBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(300f, 52f));
            entryGroup = entryBanner.gameObject.AddComponent<CanvasGroup>();
            entryGroup.interactable = false;
            entryGroup.blocksRaycasts = false;

            var bg = entryBanner.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(10, 26, 35, 220);
            bg.raycastTarget = false;

            var outline = entryBanner.gameObject.AddComponent<Outline>();
            outline.effectColor = BorderTint;
            outline.effectDistance = new Vector2(1f, 1f);

            entryTitle = HubUi.NewText(entryBanner, "Title", "", 20, PaperText,
                TextAnchor.MiddleCenter, new Vector2(0f, 7f), new Vector2(280f, 26f));
            AddShadowOutline(entryTitle);

            entryChapter = HubUi.NewText(entryBanner, "Chapter", "", 15, AccentGold,
                TextAnchor.MiddleCenter, new Vector2(0f, -14f), new Vector2(280f, 20f));
            AddTextShadow(entryChapter);
            entryBanner.gameObject.SetActive(false);
        }

        public void ShowStandaloneClear(int steps)
        {
            EnsureStandaloneBanner();
            if (entryRoutine != null) host.StopCoroutine(entryRoutine);
            LocalizedLabel.Set(entryTitle, "备选关卡完成");
            LocalizedLabel.Set(entryChapter, $"步数 {steps}");
            entryRoutine = host.StartCoroutine(AnimateTransientBanner(entryBanner, entryGroup, 0.25f, 2.5f, 0.55f));
        }

        // ----------------------------------------------------------- first-time mechanism toast

        void ShowFirstTimeMechanismToast()
        {
            DismissMechanismToastImmediately();
            bool isTutorial = getIsTutorial != null && getIsTutorial();
            var level = getCurrentLevel();
            if (level == null) return;

            List<MechanismSpec> unseen;
            if (isTutorial)
            {
                // Tutorial levels always show their mechanism toast and do not consume main-campaign seen state.
                unseen = LevelHints.CollectMechanisms(level);
                if (unseen.Count == 0) return;
            }
            else
            {
                int seen = PlayerPrefs.GetInt(GameSession.SeenMechanismsKey, 0);
                unseen = LevelHints.CollectUnseenMechanisms(level, seen, out int updatedMask);
                if (unseen.Count == 0) return;

                PlayerPrefs.SetInt(GameSession.SeenMechanismsKey, updatedMask);
                PlayerPrefs.Save();
            }

            // Show at most 2 new mechanisms per toast to stay unobtrusive below the board.
            int count = Mathf.Min(unseen.Count, 2);
            float rowH = 54f;
            float pad = 14f;
            float totalH = pad * 2f + count * rowH + (count > 1 ? 8f : 0f);
            float width = 520f;

            mechanismToast = NewAnchoredRect(canvasRoot, "NewMechanismToast",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(width, totalH));
            mechanismToastGroup = mechanismToast.gameObject.AddComponent<CanvasGroup>();
            mechanismToastGroup.interactable = false;
            mechanismToastGroup.blocksRaycasts = false;

            var bg = mechanismToast.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            PausePanel.ApplySkin(bg, hintFrame);
            bg.pixelsPerUnitMultiplier = 4f;
            bg.color = hintFrame != null ? new Color32(165, 190, 220, 255) : GlassSolid;
            bg.raycastTarget = false;

            var board = getBoardView();
            float y = totalH * .5f - pad - rowH * .5f;
            for (int i = 0; i < count; i++)
            {
                var spec = unseen[i];
                var row = HubUi.NewRect(mechanismToast, "Row_" + i, new Vector2(0f, y),
                    new Vector2(width - 24f, rowH));
                var icon = LevelHints.CreateMechanismIcon(row, spec.Kind, 36f, board, rounded);
                icon.anchoredPosition = new Vector2(-(width - 24f) * .5f + 20f, 0f);

                string richDesc = $"<color=#FFE28A>{spec.Name}：</color>{spec.Description}";
                var label = HubUi.NewText(row, "Desc", richDesc, 18, PaperText,
                    TextAnchor.MiddleLeft, new Vector2(24f, 0f), new Vector2(width - 78f, rowH));
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                label.lineSpacing = 1.18f;
                AddTextShadow(label);
                y -= rowH + 8f;
            }

            mechanismToastRoutine = host.StartCoroutine(isTutorial
                ? FadeInPersistentToast(mechanismToast, mechanismToastGroup, 0.30f)
                : AnimateTransientBanner(mechanismToast, mechanismToastGroup, 0.30f, 4.4f, 0.65f, destroyOnEnd: true));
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

            float topY = (beadBar != null && beadBar.gameObject.activeSelf) ? -58f : -18f;
            hintCallout = NewAnchoredRect(canvasRoot, "HintKeyCallout",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, topY), new Vector2(292f, 64f));
            hintCalloutGroup = hintCallout.gameObject.AddComponent<CanvasGroup>();
            hintCalloutGroup.interactable = false;
            hintCalloutGroup.blocksRaycasts = false;

            var bg = hintCallout.gameObject.AddComponent<Image>();
            bg.sprite = rounded;
            bg.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.color = new Color32(14, 33, 44, 240);
            bg.raycastTarget = false;

            if (WebRuntimeBridge.UseTouchControls)
            {
                var txt = HubUi.NewText(hintCallout, "Caption", "卡关时点「提示」\n查看下一步", 23, Color.white,
                    TextAnchor.MiddleCenter, Vector2.zero, new Vector2(264f, 66f));
                var outline = txt.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(3, 12, 18, 255);
                outline.effectDistance = new Vector2(2f, -2f);
            }
            else
            {
                var hintTex = Resources.Load<Texture2D>("Art/Tutorial/HintKey");
                if (hintTex != null)
                {
                    var keyRect = HubUi.NewRect(hintCallout, "H", new Vector2(-104f, 0f), Vector2.one * 60f);
                    var keyImage = keyRect.gameObject.AddComponent<RawImage>();
                    keyImage.texture = hintTex;
                    keyImage.raycastTarget = false;
                }

                var txt = HubUi.NewText(hintCallout, "Caption", "卡关时可按\n查看下一步提示", 23, Color.white,
                    TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(210f, 66f));
                var outline = txt.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color32(3, 12, 18, 255);
                outline.effectDistance = new Vector2(2f, -2f);
            }

            hintCalloutRoutine = host.StartCoroutine(
                AnimateTransientBanner(hintCallout, hintCalloutGroup, 0.25f, 4.2f, 0.55f, destroyOnEnd: true));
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

        IEnumerator FadeInPersistentToast(RectTransform target, CanvasGroup group, float fadeIn)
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
            mechanismToastRoutine = null;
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
            hintBackdrop = NewAnchoredRect(canvasRoot, "HintBackdrop",
                Vector2.zero, Vector2.one, Vector2.one * .5f, Vector2.zero, Vector2.zero);
            var backdropImg = hintBackdrop.gameObject.AddComponent<Image>();
            backdropImg.color = new Color(0f, 0f, 0f, 0f);
            backdropImg.raycastTarget = true;
            var backdropBtn = hintBackdrop.gameObject.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            backdropBtn.onClick.AddListener(CloseHint);
            hintBackdrop.gameObject.SetActive(false);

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
            var header = CreateLayoutRow(hintPanel, "Header", 34f, 8f);
            var badge = HubUi.NewImage(header, "Badge", Vector2.zero, new Vector2(26f, 26f),
                rounded, BtnPrimary);
            badge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
            AddLayoutSize(badge.gameObject, 26f, 26f, flexibleWidth: 0f);
            var q = HubUi.NewText(badge.rectTransform, "Q", "?", 17, AccentCyan,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(26f, 26f));
            q.fontStyle = FontStyle.Bold;

            hintHeaderText = CreateFlowText(header, "Title", "提示 · 1 / 2", 22, PaperText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(hintHeaderText.gameObject, 100f, 32f, flexibleWidth: 1f);

            var closeBtn = CreateInlineButton(header, "Close", "×", 20, new Color32(28, 56, 68, 220),
                PaperText, 32f, 30f, CloseHint);
            AddLayoutSize(closeBtn.gameObject, 32f, 30f, flexibleWidth: 0f);

            // Scrollable content area so narrow/short spaces never collide with bottom-right Undo
            var scrollGo = new GameObject("HintScroll", typeof(RectTransform), typeof(ScrollRect), typeof(LayoutElement));
            var scrollRectTransform = (RectTransform)scrollGo.transform;
            scrollRectTransform.SetParent(hintPanel, false);
            hintScrollLayout = scrollGo.GetComponent<LayoutElement>();
            hintScrollLayout.minHeight = 60f;
            hintScrollLayout.preferredHeight = 120f;
            hintScrollLayout.flexibleWidth = 1f;

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            var viewportRect = (RectTransform)viewportGo.transform;
            viewportRect.SetParent(scrollRectTransform, false);
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = Vector2.zero;
            var viewportImg = viewportGo.GetComponent<Image>();
            viewportImg.color = new Color(0f, 0f, 0f, 0f);
            viewportImg.raycastTarget = true;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            hintContentRoot = (RectTransform)contentGo.transform;
            hintContentRoot.SetParent(viewportRect, false);
            hintContentRoot.anchorMin = new Vector2(0f, 1f);
            hintContentRoot.anchorMax = new Vector2(1f, 1f);
            hintContentRoot.pivot = new Vector2(0.5f, 1f);
            hintContentRoot.anchoredPosition = Vector2.zero;
            hintContentRoot.sizeDelta = Vector2.zero;
            var contentLayout = contentGo.GetComponent<VerticalLayoutGroup>();
            contentLayout.spacing = 8f;
            contentLayout.childAlignment = TextAnchor.UpperLeft;
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;
            var contentFitter = contentGo.GetComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            hintScrollRect = scrollGo.GetComponent<ScrollRect>();
            hintScrollRect.viewport = viewportRect;
            hintScrollRect.content = hintContentRoot;
            hintScrollRect.horizontal = false;
            hintScrollRect.vertical = false;
            hintScrollRect.movementType = ScrollRect.MovementType.Clamped;
            hintScrollRect.scrollSensitivity = 24f;

            // Footer advance button
            hintAdvanceButton = CreateInlineButton(hintPanel, "AdvanceHint", "推演当前下一步 (2/2)", 18,
                BtnPrimary, PaperText, 200f, 40f, AdvanceHintStage);
            AddLayoutSize(hintAdvanceButton.gameObject, 120f, 40f, flexibleWidth: 1f);
            hintAdvanceLabel = hintAdvanceButton.GetComponentInChildren<Text>(true);

            var footerHint = CreateFlowText(hintPanel, "KeyCue",
                WebRuntimeBridge.UseTouchControls ? "再次点「提示」或空白处收起" : "按 H / Esc 收起提示",
                15, MutedText, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddLayoutSize(footerHint.gameObject, 120f, 24f, flexibleWidth: 1f);

            audio?.BindButtons(hintPanel);
            hintPanel.gameObject.SetActive(false);
        }

        void RebuildHintContent(int levelIndex, Level level, LevelBoard board)
        {
            for (int i = hintContentRoot.childCount - 1; i >= 0; i--)
                UnityEngine.Object.Destroy(hintContentRoot.GetChild(i).gameObject);

            // ----- Stage 1: Visual Goal + Mechanism Icon Cards -----
            var stage1 = CreateSectionCard(hintContentRoot, "Stage1", "① 观察与机制");
            stage1Section = stage1;

            // Visual Goal strip: [Fish] → ([Pearl] →) [Exit]  目标文字
            var goalRow = CreateLayoutRow(stage1, "GoalRow", 38f, 6f);
            AddIconBox(goalRow, LevelHints.FishSprite(), 28f);
            AddMiniArrow(goalRow, "→");
            if (level.Pearl >= 0)
            {
                var pIcon = LevelHints.CreateMechanismIcon(goalRow, MechanismKind.Pearl, 28f, board, rounded);
                AddLayoutSize(pIcon.gameObject, 28f, 28f, flexibleWidth: 0f);
                AddMiniArrow(goalRow, "→");
            }
            AddIconBox(goalRow, LevelHints.ExitSprite(), 28f);
            var goalText = CreateFlowText(goalRow, "GoalText",
                level.Pearl >= 0 ? "先取珍珠，再送小鱼进出口" : "送小鱼到达出口",
                18, PaperText, TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(goalText.gameObject, 100f, 36f, flexibleWidth: 1f);

            // Mechanism rows: [Mechanism Sprite Icon] + concise rule text
            var mechanisms = LevelHints.CollectMechanisms(level);
            for (int i = 0; i < mechanisms.Count; i++)
            {
                var spec = mechanisms[i];
                string richDesc = $"<color=#FFE28A>{spec.Name}：</color>{spec.Description}";
                var mRow = CreateAutoHeightRow(stage1, "Mech_" + spec.Kind, 38f, 8f);
                var icon = LevelHints.CreateMechanismIcon(mRow, spec.Kind, 32f, board, rounded);
                AddLayoutSize(icon.gameObject, 32f, 32f, flexibleWidth: 0f);
                var desc = CreateFlowText(mRow, "Desc", richDesc,
                    17, PaperText, TextAnchor.MiddleLeft, FontStyle.Normal);
                desc.lineSpacing = 1.18f;
                var descLe = desc.gameObject.AddComponent<LayoutElement>();
                descLe.minWidth = 80f;
                descLe.flexibleWidth = 1f;
            }

            // ----- Stage 2: Live Solver Next Move -----
            stage3Section = CreateSectionCard(hintContentRoot, "Stage3", "② 当前局面下一步");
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
            if (!IsHintOpen || hintStage >= 2) return;
            hintStage++;
            ApplyHintStageVisibility();
            if (hintStage == 2) StartLiveSolverForStage3();
        }

        void ApplyHintStageVisibility()
        {
            if (hintHeaderText != null)
                LocalizedLabel.Set(hintHeaderText, $"提示 · {hintStage} / 2");
            if (stage3Section != null)
                stage3Section.gameObject.SetActive(hintStage >= 2);

            if (hintAdvanceButton != null)
            {
                bool canAdvance = hintStage < 2;
                hintAdvanceButton.gameObject.SetActive(canAdvance);
                if (canAdvance && hintAdvanceLabel != null)
                {
                    var snap = getLivePosition();
                    bool alreadyHinted = snap != null && hintedStates.Contains(Puzzle.Key(snap));
                    int lvlIdx = getLevelIndex();
                    bool isTut = getIsTutorial != null && getIsTutorial();
                    bool needAd = AdService.ShouldRequireAdForHint(lvlIdx, isTut, alreadyHinted, hintedStates.Count);
                    if (needAd)
                        LocalizedLabel.Set(hintAdvanceLabel, "看视频解锁本关提示 (2/2)");
                    else if (!isTut && AdService.IsAdGatingActive && AdService.IsLevelHintsUnlocked(lvlIdx))
                        LocalizedLabel.Set(hintAdvanceLabel, "推演当前下一步（已解锁）");
                    else if (!isTut && AdService.IsAdGatingActive && hintedStates.Count == 0)
                        LocalizedLabel.Set(hintAdvanceLabel, "推演当前下一步（首步免费）");
                    else
                        LocalizedLabel.Set(hintAdvanceLabel, "推演当前下一步 (2/2)");
                }
            }

            if (hintStage < 2) StopSolver();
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
                RenderStage3DeadEnd(WebRuntimeBridge.UseTouchControls
                    ? "无法读取当前局面，建议点「撤销」或点「重开」。"
                    : "无法读取当前局面，建议按 Z 撤销或按 R 重开。");
                return;
            }

            if (Puzzle.Won(level, snapshot))
            {
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 18, AccentCyan,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                AddLayoutSize(done.gameObject, 120f, 26f, flexibleWidth: 1f);
                ForceHintLayoutRebuild();
                return;
            }

            int levelIndex = getLevelIndex();
            bool isTutorial = getIsTutorial != null && getIsTutorial();
            bool alreadyHintedThisState = hintedStates.Contains(Puzzle.Key(snapshot));
            if (AdService.ShouldRequireAdForHint(levelIndex, isTutorial, alreadyHintedThisState, hintedStates.Count))
            {
                RenderStage3AdUnlockPrompt(levelIndex, null);
                ForceHintLayoutRebuild();
                return;
            }

            var searching = CreateFlowText(stage3Body, "Searching", "正在推演当前局面…", 17, MutedText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(searching.gameObject, 120f, 26f, flexibleWidth: 1f);
            ForceHintLayoutRebuild();

            solverRoutine = host.StartCoroutine(SolveCurrentPositionRoutine(level, snapshot));
        }

        IEnumerator SolveCurrentPositionRoutine(Level level, Position snapshot)
        {
            float deadline = Time.realtimeSinceStartup + SolverTimeoutSeconds;
            int expanded = 0;
            string foundRoute = null;
            bool timedOut = false;
            double sliceEnd = Time.realtimeSinceStartupAsDouble + 0.004;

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
                if (expanded % 40 == 0 || Time.realtimeSinceStartupAsDouble >= sliceEnd)
                {
                    yield return null;
                    sliceEnd = Time.realtimeSinceStartupAsDouble + 0.004;
                }
            }

            solverRoutine = null;
            if (!IsHintOpen || getLivePosition() != snapshot) yield break;

            ClearStage3Body();
            if (foundRoute != null && foundRoute.Length > 0)
            {
                hintedStates.Add(Puzzle.Key(snapshot));
                RenderStage3NextMove((Move)(foundRoute[0] - '0'));
            }
            else if (foundRoute != null)
            {
                var done = CreateFlowText(stage3Body, "Done", "小鱼已经到达出口。", 18, AccentCyan,
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                AddLayoutSize(done.gameObject, 120f, 26f, flexibleWidth: 1f);
            }
            else if (timedOut)
            {
                RenderStage3DeadEnd(WebRuntimeBridge.UseTouchControls
                    ? "当前局面较复杂，推演超时。建议点「撤销」几步，或点「重开」本关。"
                    : "当前局面较复杂，推演超时。建议按 Z 撤销几步，或按 R 重开本关。");
            }
            else
            {
                hintedStates.Add(Puzzle.Key(snapshot));
                RenderStage3DeadEnd(WebRuntimeBridge.UseTouchControls
                    ? "当前局面已无解。建议点「撤销」上一步，或点「重开」本关。"
                    : "当前局面已无解。建议按 Z 撤销上一步，或按 R 重开本关。");
            }

            ForceHintLayoutRebuild();
        }

        void RenderStage3NextMove(Move nextMove)
        {
            var row = CreateLayoutRow(stage3Body, "MoveRow", 38f, 8f);
            bool touch = WebRuntimeBridge.UseTouchControls;

            int keycapIndex = nextMove == Move.TurnLeft ? 0
                : nextMove == Move.Turn ? 1
                : nextMove == Move.Up ? 3
                : nextMove == Move.Left ? 4
                : nextMove == Move.Down ? 5
                : 6; // Right = D (index 6)

            var tex = TutorialKeycaps.Texture;
            if (!touch && tex != null)
            {
                var capHolder = HubUi.NewRect(row, "Keycap", Vector2.zero, Vector2.one * 32f);
                AddLayoutSize(capHolder.gameObject, 32f, 32f, flexibleWidth: 0f);
                TutorialKeycaps.Create(capHolder, "Cap", Vector2.zero, 32f, keycapIndex, tex);
            }

            string symbol, label;
            int arrowIndex = -1;
            switch (nextMove)
            {
                case Move.Up: symbol = "↑"; arrowIndex = 0; label = touch ? "向上游一格" : "向上游一格 (W / ↑)"; break;
                case Move.Right: symbol = "→"; arrowIndex = 1; label = touch ? "向右游一格" : "向右游一格 (D / →)"; break;
                case Move.Down: symbol = "↓"; arrowIndex = 2; label = touch ? "向下游一格" : "向下游一格 (S / ↓)"; break;
                case Move.Left: symbol = "←"; arrowIndex = 3; label = touch ? "向左游一格" : "向左游一格 (A / ←)"; break;
                case Move.Turn: symbol = "↻"; label = touch ? "点「右转」" : "顺时针旋转房间 (E / 空格)"; break;
                default: symbol = "↺"; label = touch ? "点「左转」" : (tex != null ? "逆时针旋转房间" : "逆时针旋转房间 (Q)"); break;
            }

            var arrowTex = arrowIndex >= 0 ? TutorialKeycaps.ArrowTexture : null;
            if (arrowTex != null)
            {
                var arrowHolder = HubUi.NewRect(row, "ArrowKeycap", Vector2.zero, Vector2.one * 32f);
                AddLayoutSize(arrowHolder.gameObject, 32f, 32f, flexibleWidth: 0f);
                TutorialKeycaps.CreateArrow(arrowHolder, "ArrowCap", Vector2.zero, 32f, arrowIndex, arrowTex);
            }
            else
            {
                var symBadge = HubUi.NewImage(row, "DirBadge", Vector2.zero, Vector2.one * 25f,
                    rounded, HintButtonTone(BtnPrimary));
                symBadge.type = rounded != null ? Image.Type.Sliced : Image.Type.Simple;
                PausePanel.ApplySkin(symBadge, hintButtonArt);
                AddLayoutSize(symBadge.gameObject, 25f, 25f, flexibleWidth: 0f);
                var symTxt = HubUi.NewText(symBadge.rectTransform, "Symbol", symbol, 16, AccentCyan,
                    TextAnchor.MiddleCenter, Vector2.zero, Vector2.one * 25f);
                if (!symTxt.font.HasCharacter(symbol[0]))
                    symTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            var moveTxt = CreateFlowText(row, "MoveLabel", label, 19, PaperText,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(moveTxt.gameObject, 110f, 36f, flexibleWidth: 1f);
        }

        void RenderStage3AdUnlockPrompt(int levelIndex, string statusNote)
        {
            ClearStage3Body();
            string msg = string.IsNullOrEmpty(statusNote)
                ? "本关免费首步提示已使用。观看一段激励视频，即可永久解锁本关全部步数提示。"
                : statusNote;
            var info = CreateFlowText(stage3Body, "AdPrompt", msg, 18,
                string.IsNullOrEmpty(statusNote) ? PaperText : AccentAmber,
                TextAnchor.UpperLeft, FontStyle.Normal);
            info.lineSpacing = 1.24f;

            var actions = CreateLayoutRow(stage3Body, "AdActions", 38f, 8f);
            var watchBtn = CreateInlineButton(actions, "WatchRewardAd", "观看激励视频 · 解锁本关提示", 16,
                BtnPrimary, AccentCyan, 160f, 38f, () =>
                {
                    AdService.ShowRewardedHintAd(
                        onRewarded: () =>
                        {
                            AdService.UnlockLevelHints(levelIndex);
                            if (IsHintOpen) StartLiveSolverForStage3();
                        },
                        onFailedOrCancelled: err =>
                        {
                            if (IsHintOpen)
                            {
                                RenderStage3AdUnlockPrompt(levelIndex, string.IsNullOrEmpty(err)
                                    ? "未完成观看，暂未解锁本关提示，可重试。"
                                    : err);
                                ForceHintLayoutRebuild();
                            }
                        });
                });
            AddLayoutSize(watchBtn.gameObject, 140f, 38f, flexibleWidth: 1f);
            audio?.BindButtons(actions);
        }

        void RenderStage3DeadEnd(string message)
        {
            var warn = CreateFlowText(stage3Body, "DeadEnd", message, 18, AccentAmber,
                TextAnchor.UpperLeft, FontStyle.Normal);
            warn.lineSpacing = 1.24f;

            var actions = CreateLayoutRow(stage3Body, "DeadEndActions", 36f, 8f);
            bool canUndoNow = undoButton != null && undoButton.interactable;
            bool touch = WebRuntimeBridge.UseTouchControls;
            var undoBtn = CreateInlineButton(actions, "UndoNow", touch ? "撤销一步" : "撤销一步 (Z)", 16, BtnIdle, PaperText,
                100f, 36f, () =>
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
            AddLayoutSize(undoBtn.gameObject, 96f, 36f, flexibleWidth: 1f);

            var restartBtn = CreateInlineButton(actions, "RestartNow", touch ? "重开本关" : "重开本关 (R)", 16, BtnDanger, PaperText,
                100f, 36f, () =>
                {
                    CloseHint();
                    onRestartClick?.Invoke();
                });
            AddLayoutSize(restartBtn.gameObject, 96f, 36f, flexibleWidth: 1f);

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
            if (hintPanel == null) return;
            LayoutHintPanel();
        }

        void LayoutHintPanel()
        {
            if (hintPanel == null) return;
            var rootRect = canvasRoot as RectTransform;
            float canvasW = rootRect != null && rootRect.rect.width > 100f ? rootRect.rect.width : 1280f;
            float canvasH = rootRect != null && rootRect.rect.height > 100f ? rootRect.rect.height : 800f;
            lastHintCanvasSize = new Vector2(canvasW, canvasH);

            bool touch = WebRuntimeBridge.UseTouchControls;
            float safeRightMargin = controls != null ? (1f - controls.anchorMax.x) * canvasW : 0f;
            float safeTopMargin = controls != null ? (1f - controls.anchorMax.y) * canvasH : 0f;
            float safeBottomMargin = controls != null ? controls.anchorMin.y * canvasH : 0f;

            float rightInset = safeRightMargin + 16f;
            float refScale = touch ? MobileControls.ReferenceScale(canvasRoot) : 1f;
            float topInset = safeTopMargin + (touch ? 20f + 58f * refScale + 12f : 66f);
            float bottomReserved = touch
                ? safeBottomMargin + MobileControls.RightThumbReservedTop(canvasRoot) + 14f
                : 24f;

            float panelWidth = HintWidth;
            bool floatingOverBoard = false;
            if (touch)
            {
                float safeRightX = canvasW * 0.5f - rightInset;
                float boardRightX = getBoardRightCanvasX != null ? getBoardRightCanvasX() : canvasW * 0.25f;
                float availableWidth = safeRightX - (boardRightX + 14f);
                if (availableWidth >= 240f)
                {
                    panelWidth = Mathf.Clamp(availableWidth, 240f, HintWidth);
                }
                else
                {
                    floatingOverBoard = true;
                    panelWidth = Mathf.Clamp(canvasW * 0.44f, 250f, 340f);
                }
            }

            if (hintPanelGroup != null)
                hintPanelGroup.alpha = floatingOverBoard ? 0.90f : 1f;
            if (hintBackdrop != null)
                hintBackdrop.gameObject.SetActive(IsHintOpen && floatingOverBoard);

            hintPanel.sizeDelta = new Vector2(panelWidth, hintPanel.sizeDelta.y);
            hintPanel.anchoredPosition = new Vector2(-rightInset, -topInset);

            if (hintContentRoot != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(hintContentRoot);
                float contentH = Mathf.Max(40f, LayoutUtility.GetPreferredHeight(hintContentRoot));
                float maxPanelHeight = Mathf.Max(180f, canvasH - topInset - bottomReserved);
                // Padding (24) + Header (34) + KeyCue (24) + Advance (40 if active) + spacings
                float chromeH = 24f + 34f + 24f + 16f
                    + (hintAdvanceButton != null && hintAdvanceButton.gameObject.activeSelf ? 48f : 0f);
                float maxViewportH = Mathf.Max(72f, maxPanelHeight - chromeH);
                if (hintScrollLayout != null)
                    hintScrollLayout.preferredHeight = Mathf.Min(contentH, maxViewportH);
                if (hintScrollRect != null)
                {
                    bool overflow = contentH > maxViewportH + 2f;
                    hintScrollRect.vertical = overflow;
                    if (!overflow) hintScrollRect.verticalNormalizedPosition = 1f;
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(hintPanel);
            if (hintContentRoot != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(hintContentRoot);
        }

        // ----------------------------------------------------------- Pause menu

        void BuildPauseMenu()
        {
            pausePanel = new PausePanel(canvasRoot, audio, getIsTutorial() ? "返回大厅" : "离开宫殿",
                getIsTutorial() ? onExitTutorialClick : onReturnHubClick, host, RefreshChapterBeads);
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

            var titleText = CreateFlowText(rt, "SectionTitle", title, 18, AccentGold,
                TextAnchor.MiddleLeft, FontStyle.Normal);
            AddLayoutSize(titleText.gameObject, 120f, 26f, flexibleWidth: 1f);
            return rt;
        }

        static RectTransform CreateAutoHeightRow(Transform parent, string name, float minHeight, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = minHeight;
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
            LocalizedLabel.Set(text, content);
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.fontStyle = style;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            AddTextShadow(text);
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

        static void AddTextShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(3, 10, 16, 225);
            shadow.effectDistance = new Vector2(1f, -1f);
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
