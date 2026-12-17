using Array = System.Array;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WaterTurn
{
    /// <summary>
    /// Runs one chamber. The board it plays on is already built in the scene from
    /// prefab instances (see <see cref="LevelBoard"/>); this component only moves
    /// them and drives the HUD, so the puzzle rules in <see cref="Puzzle"/> stay
    /// untouched.
    /// </summary>
    public sealed class WaterGame : MonoBehaviour
    {
        public bool hubMode;
        internal RectTransform FishTransform => fish;
        public event System.Action<int> HubFocusChanged;
        public event System.Action<int> HubInteractionRequested;
        public event System.Action HubExitRequested;

        internal static class PressurePlateArt
        {
            internal const float Size = .76f;
            internal static readonly Color32 PressedTint = new Color32(255, 255, 255, 255);
            internal static readonly Sprite[] IdleFrames = new Sprite[4];
            internal static readonly Sprite Released;
            internal static readonly Sprite Pressing;
            internal static readonly Sprite Pressed;

            static PressurePlateArt()
            {
                for (int i = 0; i < IdleFrames.Length; i++)
                    IdleFrames[i] = Resources.Load<Sprite>("Art/PressurePlate/plate_" + (i + 1));
                Released = IdleFrames[0];
                Pressing = Resources.Load<Sprite>("Art/PressurePlate/plate_5");
                Pressed = Resources.Load<Sprite>("Art/PressurePlate/plate_6");
            }

            internal static Sprite IdleSpriteAt(int index, float time)
            {
                if (Released == null) return null;
                float cycle = (time + index * 0.45f) % 2.3f;
                if (cycle < 2.0f) return IdleFrames[0];
                int frame = 1 + Mathf.Min(2, (int)((cycle - 2.0f) / 0.10f));
                return IdleFrames[frame] ?? Released;
            }
        }

        internal static class ReverseButtonArt
        {
            internal const float Size = .90f;
            internal static readonly Sprite[] IdleFrames = new Sprite[4];
            internal static readonly Sprite Released;
            internal static readonly Sprite Pressing;
            internal static readonly Sprite Pressed;

            static ReverseButtonArt()
            {
                for (int i = 0; i < IdleFrames.Length; i++)
                    IdleFrames[i] = Resources.Load<Sprite>("Art/ReverseButton/reverse_" + (i + 1));
                Released = IdleFrames[0];
                Pressing = Resources.Load<Sprite>("Art/ReverseButton/reverse_5");
                Pressed = Resources.Load<Sprite>("Art/ReverseButton/reverse_6");
            }

            internal static Sprite IdleSpriteAt(float time)
            {
                if (Released == null) return null;
                float cycle = time % 2.3f;
                if (cycle < 2.0f) return IdleFrames[0];
                int frame = 1 + Mathf.Min(2, (int)((cycle - 2.0f) / 0.10f));
                return IdleFrames[frame] ?? Released;
            }
        }

        internal static class ValveArt
        {
            internal const float SocketSize = .74f;
            internal const float TipRotation = 45f;
            internal static readonly Color32 SocketColor = new Color32(28, 42, 52, 255);
            internal static readonly Color32 ArrowColor = new Color32(150, 245, 240, 255);
            internal static readonly Vector2 StemSize = new Vector2(.11f, .34f);
            internal static readonly Vector2 StemCenter = new Vector2(0f, -.10f);
            internal static readonly Vector2 TipSize = new Vector2(.24f, .24f);
            internal static readonly Vector2 TipCenter = new Vector2(0f, .16f);
        }

        static readonly Color Slate = new Color32(39, 59, 69, 255);
        static readonly Color Teal = new Color32(120, 239, 234, 255);
        static readonly Color Amber = new Color32(255, 193, 124, 255);
        static readonly Color WaterTint = new Color(.88f, .98f, .99f, .94f);
        static readonly Color WaterGlowTint = new Color(.10f, .82f, .88f, .10f);
        const float PortalFramesPerSecond = 6f;
        const int PortalIdleFrameCount = 4;
        const int PortalFlashFrameCount = 6;
        const double UndoHoldDelay = .35;
        const double UndoRepeatInterval = .12;
        static Sprite[] portalFrames;

        static void EnsurePortalFrames()
        {
            if (portalFrames != null) return;
            int total = PortalIdleFrameCount + PortalFlashFrameCount;
            portalFrames = new Sprite[total];
            bool hasFx = false;
            for (int i = 0; i < total; i++)
            {
                portalFrames[i] = Resources.Load<Sprite>("Art/Portal/portal_fx_" + i);
                if (portalFrames[i] != null) hasFx = true;
            }
            if (hasFx) return;
            foreach (var sprite in Resources.LoadAll<Sprite>(DungeonSkinPreview.AtlasPath))
            {
                switch (sprite.name)
                {
                    case "T16_9": portalFrames[0] = sprite; break;
                    case "T17_9": portalFrames[1] = sprite; break;
                    case "T18_9": portalFrames[2] = sprite; break;
                    case "T19_9": portalFrames[3] = sprite; break;
                    case "T20_9": portalFrames[4] = sprite; break;
                    case "T21_9": portalFrames[5] = sprite; break;
                    case "T22_9": portalFrames[6] = sprite; break;
                    case "T23_9": portalFrames[7] = sprite; break;
                    case "T24_9": portalFrames[8] = sprite; break;
                    case "T25_9": portalFrames[9] = sprite; break;
                }
            }
        }

        public static Sprite PortalSprite
        {
            get
            {
                EnsurePortalFrames();
                return portalFrames[0];
            }
        }

        internal static void AnimatePortals(List<Image> images)
        {
            if (images.Count == 0) return;
            var sprite = PortalIdleFrame();
            foreach (var image in images)
                if (image != null && image.sprite != sprite)
                    image.sprite = sprite;
        }

        internal static Sprite PortalIdleFrame()
        {
            EnsurePortalFrames();
            int frame = (int)(Time.unscaledTimeAsDouble * PortalFramesPerSecond % PortalIdleFrameCount);
            return portalFrames[frame] ?? portalFrames[0];
        }

        internal static Sprite PortalFlashFrame(float progress)
        {
            var idle = PortalIdleFrame();
            int frame = Mathf.Clamp((int)(progress * PortalFlashFrameCount), 0, PortalFlashFrameCount - 1);
            return portalFrames[PortalIdleFrameCount + frame] ?? idle;
        }

        GameHud hud;
        LevelDefinition definition;
        LevelBoard boardView;
        Level current;
        FishFacing fishFacing = FishFacing.Right, fishShown = (FishFacing)(-1);
        Image fishImage;
        Material fishUnderwaterMaterial;
        RectTransform fishShadowRect;
        Image fishShadowImage;
        RectTransform fishRippleLayer;
        readonly UIFishRipple[] fishRipples = new UIFishRipple[6];
        float fishSubmerge = 1f;
        float fishIdleRippleTimer = 1.4f;
        float fishSwimRippleCooldown;
        Vector2 lastFishRipplePos;
        bool hasLastFishRipplePos;

        struct UIFishRipple
        {
            public RectTransform Rect;
            public Image Image;
            public float Age;
            public float Duration;
            public float StartSize;
            public float EndSize;
            public Color BaseColor;
            public bool Active;
        }

        Sprite waterGlowSprite;
        RectTransform waterGlowLayer;
        WaterSurface waterSurface;
        Image[] waterGlows;
        float fishAnim, fishIdleAnim;
        bool fishIdle, fishShownIdle;
        int fishFrame = -1;

        // One-off idle flourishes: bubbles while facing sideways, a doze while
        // facing up/down. Both start on idle frame 0 and hand back to the idle
        // frame their last pose matches, so neither end pops.
        float fishOnceClock, fishOnceWait;
        bool fishOnceActive;
        FishFacing fishOnceFacing = (FishFacing)(-1);
        Sprite[] waterFrames, waterFlowFrames, foamFrames;
        Sprite[][][] waterVariants, waterFlowVariants;
        int[] waterMasks;
        bool[] waterIsSpring;
        float[] waterMergeStarts;
        int[] waterMergeAxes;
        float[] waterPaintScales;
        Color[] waterPaintColors;
        bool waterSliding;
        float waterFlowUntil;
        int activeTurn;
        Button next, undo, home;
        int? undoPointerId;
        bool undoPointerRepeated;
        int suppressUndoClickFrame = -1;
        double pointerUndoAt = double.PositiveInfinity;
        double keyboardUndoAt = double.PositiveInfinity;
        double nextUndoRepeatAt;
        readonly List<Button> levels = new List<Button>();
        readonly Stack<(Position Position, List<PortalTransit>[] PortalPaths, BoxPortalMotion BoxMotion, SpongeEat[] SpongeEats)> history =
            new Stack<(Position, List<PortalTransit>[], BoxPortalMotion, SpongeEat[])>();
        Vector3[] crateScales;

        struct SpongeEat
        {
            public int SpongeCell;
            public int SpongeIndex;
            public int Order;
            public int GroupCount;
        }

        sealed class BoxPortalMotion
        {
            public readonly BoxTransit Transit;
            public readonly PortalTransit[] Path;

            public BoxPortalMotion(BoxTransit transit)
            {
                Transit = transit;
                Path = new[] { transit.Portal };
            }

            public BoxPortalMotion Reverse() => new BoxPortalMotion(new BoxTransit(Transit.To, Transit.From,
                new PortalTransit(Transit.Portal.Exit, Transit.Portal.Entrance)));
        }
        RectTransform[] waters, foams;
        Vector3[] waterScales;
        Image[] waterImages, foamImages;
        RectTransform fish, geometry;
        RectTransform[] crates;
        Image gate, gateFrame, pearl, sensor;
        bool gateTargetOpen;
        bool sensorGateOpening;
        float gateOpenAmount;
        RectTransform mechanismLayer, surfaceMechanismLayer;
        readonly Dictionary<int, Image> portalImages = new Dictionary<int, Image>();
        ExitWhirlpoolView exitView;
        readonly Dictionary<int, int> portalFlashes = new Dictionary<int, int>();
        readonly List<Image> plateImages = new List<Image>();
        readonly List<int> plateCells = new List<int>();
        readonly List<bool> platePressed = new List<bool>();
        readonly List<float> plateTransitionUntil = new List<float>();
        /// <summary>阀门箭头与它们的基准朝向（0 上 1 右 2 下 3 左）。按钮压住时整体转 180°。</summary>
        readonly List<RectTransform> valveArrows = new List<RectTransform>();
        readonly List<int> valveDirs = new List<int>();
        readonly List<Image> valveSockets = new List<Image>();
        /// <summary>反向按钮的底座与内芯，按下时切到压住态（无素材时退回白模缩放）。</summary>
        RectTransform reverseButton;
        Image reverseButtonFace;
        Image reverseButtonImage;
        bool reversePressed;
        float reverseTransitionUntil;
        int reverseCell = -1;
        readonly List<Image> latchImages = new List<Image>();
        readonly List<int> latchCells = new List<int>();
        readonly List<Image> spongeImages = new List<Image>();
        readonly List<Vector3> spongeScales = new List<Vector3>();
        readonly List<int> spongeCells = new List<int>();
        readonly List<bool> spongeSoaked = new List<bool>();
        readonly List<Image> spikeImages = new List<Image>();
        readonly List<int> spikeCells = new List<int>();
        readonly List<float> spikeNextGlint = new List<float>();
        readonly List<float> spikeGlintUntil = new List<float>();
        readonly List<Coroutine> spikeRoutines = new List<Coroutine>();
        /// <summary>吸水演出期间 HUD 的水位要立刻掉一格，而 position 还是旧的——用这个临时值顶替。</summary>
        int waterShownOverride = -1;
        Image timedSensorButton;
        Vector2 timedSensorCenter, timedSensorDown;
        float timedSensorTarget, timedSensorDepth, timedSensorVelocity;
        bool sensorSoundPressed;
        int index, waterFrame = -1, foamFrame = -1;
        float cell;
        bool busy, won, dying, respawning;
        Position position;
        bool inputLocked;
        int[] hubDoorCells = Array.Empty<int>();
        int hubSpawnCell = -1;
        string hubHeadline = "";
        string hubHint = "";
        string hubMechanism = "";

        const float BoardFrameLeft = 57f;
        const float BoardFrameWidth = 694f;
        const float BoardFrameWidthExpanded = 1167f;
        const float BoardFrameHeight = 594f;
        const float BoardCenterShownX = 404f;
        const float BoardCenterY = -452f;
        const float SidePanelShownX = 774f;
        const float SidePanelHiddenX = 1264f;
        const float SidePanelTop = -157f;
        const float PanelSlideSeconds = .34f;

        RectTransform sidePanel, boardFrame, boardCenter;
        CanvasGroup sideGroup;
        Text panelToggleLabel;
        Coroutine panelRoutine;
        bool panelHidden;
        bool leaving;

        ITutorialSigns tutorialSigns;
        TutorialPracticeSigns practiceSigns;
        LevelOverlayUi overlay;
        Sprite roundedSprite;
        RectTransform hudCanvasRect;
        Vector2 lastCanvasSize;
        float lastActionTime;
        int consecutiveUndos;
        const float IdleGlowSeconds = 22f;
        static int restartStreakLevel = -1;
        static int restartStreakCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSessionUiCounters()
        {
            restartStreakLevel = -1;
            restartStreakCount = 0;
        }

        Coroutine restartTutorialSearch;
        RectTransform restartTutorial;
        const float UnsolvableHintDelaySeconds = 8f;
        Coroutine deadEndCheckRoutine;
        bool isCurrentPositionUnsolvable;
        float unsolvableElapsed;
        bool IsTutorial => !hubMode && definition != null &&
            GameSession.IsTutorialLevel(definition.levelIndex);
        int TutorialStep => definition != null ? GameSession.TutorialStepOf(definition.levelIndex) : -1;
        bool IsStandalone => index == LevelDefinition.StandaloneIndex;

        AudioSource splashSource;
        SceneMusic levelMusic;
        InteractionAudio interactionAudio;
        AudioClip[] splashClips;
        int lastSplash = -1;
        const float SplashVolume = .55f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var scene = SceneManager.GetActiveScene();
            if (!GameSession.IsTutorialSceneName(scene.name) && !scene.name.StartsWith("Level_")) return;
            if (FindFirstObjectByType<WaterGame>() == null)
                new GameObject("WaterTurn").AddComponent<WaterGame>();
        }

        MobileControls mobileControls;

        void Awake()
        {
            definition = FindFirstObjectByType<LevelDefinition>();
            boardView = FindFirstObjectByType<LevelBoard>();
            hud = FindFirstObjectByType<GameHud>();
            if (definition == null || boardView == null || hud == null)
            {
                Debug.LogError("WaterTurn: 关卡场景缺少 LevelDefinition / LevelBoard / GameHud，无法启动。");
                enabled = false;
                return;
            }

            roundedSprite = MakeRounded();
            hud.ApplySkin(HubUi.Font, roundedSprite);
            hudCanvasRect = hud.transform as RectTransform;
            FishArt.Swim(fishFacing);   // loads all four swim sets up front
            FishArt.Idle(fishFacing);   // and the idle hovers, so the first one does not hitch
            FishArt.Bubble(fishFacing); // preload both one-off sets (33 sprites)
            FishArt.Doze(fishFacing);
            FishArt.Death();            // preload the 6-frame death animation so dying never hitches
            LoadArt();
            LoadSplashAudio();
            interactionAudio = new InteractionAudio(gameObject, splashSource);
            if (hubMode) EnsureTurnButtons();
            WireHud();
            Load();
            if (WebRuntimeBridge.UseTouchControls && !hubMode)
                mobileControls = new MobileControls(hudCanvasRect, false);
        }

        void EnsureTurnButtons()
        {
            if (hud.turn == null || hud.turnLeft != null) return;

            var source = (RectTransform)hud.turn.transform;
            float width = source.sizeDelta.x;
            float height = source.sizeDelta.y;
            Vector2 position = source.anchoredPosition;
            const float gap = 10f;
            float half = Mathf.Max(48f, (width - gap) * .5f);
            float offset = (width + gap) * .25f;

            var clone = Instantiate(hud.turn.gameObject, source.parent);
            clone.name = "逆时针 / Q";
            var cloneRect = (RectTransform)clone.transform;
            cloneRect.sizeDelta = new Vector2(half, height);
            cloneRect.anchoredPosition = new Vector2(position.x - offset, position.y);
            cloneRect.SetSiblingIndex(source.GetSiblingIndex());

            source.sizeDelta = new Vector2(half, height);
            source.anchoredPosition = new Vector2(position.x + offset, position.y);

            var clockwise = source.GetComponentInChildren<Text>(true);
            if (clockwise != null)
            {
                LocalizedLabel.Set(clockwise, WebRuntimeBridge.UseTouchControls ? "右转" : "顺时针 空格");
                clockwise.fontSize = 13;
                FitTurnLabel(clockwise, half, height);
            }
            var counter = clone.GetComponentInChildren<Text>(true);
            if (counter != null)
            {
                LocalizedLabel.Set(counter, WebRuntimeBridge.UseTouchControls ? "左转" : "逆时针 Q");
                counter.fontSize = 13;
                FitTurnLabel(counter, half, height);
            }
            hud.turnLeft = clone.GetComponent<Button>();
        }

        static void FitTurnLabel(Text label, float width, float height)
        {
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(Mathf.Max(48f, width - 10f), height - 12f);
            label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 9;
            label.resizeTextMaxSize = 13;
        }

        void WireHud()
        {
            home = hud.home;
            next = hud.next;
            undo = hud.undo;

            sidePanel = hud.sidePanel;
            sideGroup = hud.sidePanelGroup;
            boardFrame = hud.boardFrame;
            boardCenter = hud.boardArea;
            panelToggleLabel = hud.panelToggleLabel;

            if (!hubMode)
            {
                HideLegacyLevelHud();
                overlay = new LevelOverlayUi(
                    this,
                    hud.transform,
                    roundedSprite,
                    interactionAudio,
                    () => current,
                    () => boardView,
                    () => position,
                    () => index,
                    () => IsTutorial,
                    () => TutorialStep,
                    () =>
                    {
                        if (suppressUndoClickFrame != Time.frameCount) Undo();
                    },
                    HandleUndoPointerDown,
                    HandleUndoPointerExit,
                    HandleUndoPointerUp,
                    Restart,
                    ReturnToHub,
                    ExitTutorial,
                    JumpToChapterStep,
                    GetBoardRightCanvasX);
                undo = overlay.UndoButton;
                return;
            }

            if (home != null) home.onClick.AddListener(ReturnToHub);
            if (next != null) next.onClick.AddListener(Advance);
            if (undo != null)
            {
                undo.onClick.AddListener(() =>
                {
                    if (suppressUndoClickFrame != Time.frameCount) Undo();
                });
                var undoEvents = undo.GetComponent<EventTrigger>() ?? undo.gameObject.AddComponent<EventTrigger>();
                AddUndoPointerEvent(undoEvents, EventTriggerType.PointerDown, HandleUndoPointerDown);
                AddUndoPointerEvent(undoEvents, EventTriggerType.PointerExit, HandleUndoPointerExit);
                AddUndoPointerEvent(undoEvents, EventTriggerType.PointerUp, HandleUndoPointerUp);
            }
            if (hud.restart != null) hud.restart.onClick.AddListener(Restart);
            if (hud.hint != null) hud.hint.onClick.AddListener(Hint);
            if (hud.up != null) hud.up.onClick.AddListener(() => Play(Move.Up));
            if (hud.down != null) hud.down.onClick.AddListener(() => Play(Move.Down));
            if (hud.left != null) hud.left.onClick.AddListener(() => Play(Move.Left));
            if (hud.right != null) hud.right.onClick.AddListener(() => Play(Move.Right));
            if (hud.turn != null) hud.turn.onClick.AddListener(() => Play(Move.Turn));
            if (hud.turnLeft != null)
                hud.turnLeft.onClick.AddListener(() => Play(Move.TurnLeft));
            if (hud.panelToggle != null) hud.panelToggle.onClick.AddListener(ToggleSidePanel);

            if (hud.levelButtons != null)
            {
                for (int i = 0; i < hud.levelButtons.Length; i++)
                {
                    int target = i;
                    var button = hud.levelButtons[i];
                    if (button == null) continue;
                    levels.Add(button);
                    button.onClick.AddListener(() => NavigateToLevel(target));
                }
            }
            interactionAudio.BindButtons(hud.transform);
        }

        void HandleUndoPointerDown(PointerEventData pointer)
        {
            if (overlay != null && overlay.IsPauseOpen) return;
            if (undoPointerId.HasValue || undo == null || !undo.IsInteractable()) return;
            undoPointerId = pointer.pointerId;
            undoPointerRepeated = false;
            pointerUndoAt = Time.unscaledTimeAsDouble + UndoHoldDelay;
        }

        void HandleUndoPointerExit(PointerEventData pointer)
        {
            if (undoPointerId == pointer.pointerId) pointerUndoAt = double.PositiveInfinity;
        }

        void HandleUndoPointerUp(PointerEventData pointer)
        {
            if (undoPointerId != pointer.pointerId) return;
            // The UI module may dispatch a click immediately after PointerUp.
            if (undoPointerRepeated) suppressUndoClickFrame = Time.frameCount;
            undoPointerId = null;
            pointerUndoAt = double.PositiveInfinity;
        }

        void HideLegacyLevelHud()
        {
            var layout = hud.transform.Find("Layout");
            if (layout != null)
            {
                for (int i = 0; i < layout.childCount; i++)
                {
                    var child = layout.GetChild(i);
                    if (child == boardFrame || child == boardCenter) continue;
                    child.gameObject.SetActive(false);
                }
            }
            if (sidePanel != null) sidePanel.gameObject.SetActive(false);
            if (sideGroup != null)
            {
                sideGroup.alpha = 0f;
                sideGroup.interactable = false;
                sideGroup.blocksRaycasts = false;
            }
            if (hud.panelToggle != null) hud.panelToggle.gameObject.SetActive(false);
            if (hud.home != null) hud.home.gameObject.SetActive(false);
        }

        public void ConfigureHub(int[] doorCells, int spawnCell, string headline, string hint, string mechanism)
        {
            hubMode = true;
            hubDoorCells = doorCells ?? Array.Empty<int>();
            hubSpawnCell = spawnCell;
            hubHeadline = headline ?? "";
            hubHint = hint ?? "";
            hubMechanism = mechanism ?? "";
        }

        public void SetInputLocked(bool locked)
        {
            inputLocked = locked;
            if (locked)
            {
                CancelUndoHold();
            }
        }

        public void SetHubStatus(string message)
        {
            if (hud != null && hud.status != null) LocalizedLabel.Set(hud.status, message);
        }

        /// <summary>
        /// 静水大厅：整片水面都是泉眼，转房间只会把地图转过去，水格一格都不会动。
        /// 这种房间不再提供转动按钮，重力提示也换成"静水"——不然玩家会以为按钮坏了。
        /// </summary>
        bool StillWaterRoom => hubMode && current != null && current.SpringCount > 8;

        void ApplyStillWaterHud()
        {
            bool still = StillWaterRoom;
            if (hud == null) return;
            if (hud.turn != null) hud.turn.interactable = !still;
            if (hud.turnLeft != null) hud.turnLeft.interactable = !still;
            foreach (var label in hud.GetComponentsInChildren<Text>(true))
            {
                if (label.text != null && (label.text.StartsWith("重力") || label.text.StartsWith("Gravity")))
                {
                    // 静水大厅没有重力方向可言，那行字直接收起来，省得误导。
                    LocalizedLabel.Set(label, still ? "" : "重力  ↓");
                    label.gameObject.SetActive(!still);
                    break;
                }
            }
        }

        /// <summary>
        /// 静水大厅是一整张洞穴地图，右侧面板连着开关一起收起，盘面自己占满窗口；
        /// 这里只管面板，不动盘面的位置与缩放（那是场景烘焙时摆好的）。
        /// </summary>
        void ApplyStillWaterPanel()
        {
            panelHidden = true;
            if (sidePanel != null) sidePanel.gameObject.SetActive(false);
            if (sideGroup != null)
            {
                sideGroup.alpha = 0f;
                sideGroup.interactable = false;
                sideGroup.blocksRaycasts = false;
            }
            if (hud != null && hud.panelToggle != null) hud.panelToggle.gameObject.SetActive(false);
        }

        bool IsHubFocusCell()
        {
            return hubMode && position != null && Array.IndexOf(hubDoorCells, position.Fish) >= 0;
        }

        void NotifyHubFocus()
        {
            if (!hubMode) return;
            int focus = position != null && Array.IndexOf(hubDoorCells, position.Fish) >= 0
                ? position.Fish
                : -1;
            HubFocusChanged?.Invoke(focus);
        }

        static void AddUndoPointerEvent(EventTrigger trigger, EventTriggerType type, System.Action<PointerEventData> handle)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data =>
            {
                if (data is PointerEventData pointer &&
                    (type == EventTriggerType.PointerExit || pointer.button == PointerEventData.InputButton.Left))
                    handle(pointer);
            });
            trigger.triggers.Add(entry);
        }

        void LoadArt()
        {
            var frames = new List<Sprite>();
            for (int i = 0; i < 8; i++)
            {
                var frame = Resources.Load<Sprite>("Art/Water/water_" + i);
                if (frame != null) frames.Add(frame);
            }
            if (frames.Count == 0)
                Debug.LogWarning("WaterTurn: 水流动画帧缺失，回退到纯色水格。");
            waterFrames = frames.ToArray();
            var flow = new List<Sprite>();
            for (int i = 0; i < 4; i++)
            {
                var frame = Resources.Load<Sprite>("Art/Water/water_flow_" + i);
                if (frame != null) flow.Add(frame);
            }
            waterFlowFrames = flow.ToArray();
            BuildWaterVariants();
            waterGlowSprite = MakeWaterGlow();
            var foam = new List<Sprite>();
            for (int i = 0; i < 8; i++)
            {
                var frame = Resources.Load<Sprite>("Art/Water/foam_" + i);
                if (frame != null) foam.Add(frame);
            }
            foamFrames = foam.ToArray();
        }

        // ------------------------------------------------------------- room audio

        /// <summary>
        /// Preload both room-turn splash takes.
        /// </summary>
        void LoadSplashAudio()
        {
            var clips = new List<AudioClip>();
            for (int i = 1; i <= 2; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/splash" + i);
                if (clip != null) clips.Add(clip);
            }
            if (clips.Count == 0)
            {
                Debug.LogWarning("WaterTurn: 缺少流水音效（Resources/Audio/splash1..2），转动房间将没有声音。");
                return;
            }

            splashClips = clips.ToArray();
            splashSource = gameObject.AddComponent<AudioSource>();
            splashSource.playOnAwake = false;
            splashSource.loop = false;
            splashSource.spatialBlend = 0f;   // pure 2D: the room turns, not a point in space
            splashSource.volume = 1f;
        }

        /// <summary>
        /// One splash per turn.  The takes alternate (randomised, never the same
        /// one twice) and the pitch drifts a little, so mashing Space does not
        /// turn into a machine gun.  The previous take is cut because the clip is
        /// a full second while a turn only lasts about .35 s.
        /// </summary>
        void PlaySplash(bool stopPrevious = true)
        {
            if (splashSource == null || splashClips == null || splashClips.Length == 0) return;
            int pick = splashClips.Length == 1
                ? 0
                : (lastSplash + 1 + Random.Range(0, splashClips.Length - 1)) % splashClips.Length;
            lastSplash = pick;
            if (stopPrevious)
            {
                splashSource.Stop();
                splashSource.pitch = Random.Range(.94f, 1.06f);
            }
            var mix = AudioMixConfig.Current;
            float splashVol = mix != null ? mix.splash : SplashVolume;
            splashSource.PlayOneShot(splashClips[pick], AudioMixConfig.Scale(splashVol));
        }

        void PlayRoomTurnAudio()
        {
            if (interactionAudio.PlayRoomRotate())
                PlaySplash(stopPrevious: false);
            else if (!interactionAudio.HasRoomRotateClip)
                PlaySplash(stopPrevious: true);
        }

        void BuildWaterVariants()
        {
            waterVariants = BuildWaterVariantSet(waterFrames, rotateSource: true);
            waterFlowVariants = BuildWaterVariantSet(waterFlowFrames, rotateSource: true);
        }

        public static Sprite[][][] BuildWaterVariantSet(Sprite[] frames, bool rotateSource)
        {
            if (frames == null || frames.Length == 0) return null;
            var result = new Sprite[frames.Length][][];
            for (int frame = 0; frame < frames.Length; frame++)
            {
                var texture = frames[frame] != null ? frames[frame].texture : null;
                if (texture == null) continue;
                Color32[] source = texture.GetPixels32();
                int width = texture.width;
                int height = texture.height;
                result[frame] = new Sprite[16][];
                for (int mask = 0; mask < 16; mask++)
                {
                    result[frame][mask] = new Sprite[4];
                    for (int gravitySide = 0; gravitySide < 4; gravitySide++)
                    {
                        var edgeTexture = MakeWaterEdgeTexture(source, width, height, mask, gravitySide, rotateSource);
                        result[frame][mask][gravitySide] = Sprite.Create(edgeTexture,
                            new Rect(0, 0, width, height), new Vector2(.5f, .5f), 16f);
                    }
                }
            }
            return result;
        }

        static Texture2D MakeWaterEdgeTexture(Color32[] source, int width, int height, int open,
            int gravitySide, bool rotateSource)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            var pixels = new Color32[width * height];

            bool openTop = (open & 1) != 0;
            bool openBottom = (open & 2) != 0;
            bool openLeft = (open & 4) != 0;
            bool openRight = (open & 8) != 0;
            int surfaceSide = (gravitySide + 2) & 3; // 0=Top, 1=Right, 2=Bottom, 3=Left
            var surfaceTint = new Color32(212, 255, 255, 255);
            var deepTint = new Color32(18, 94, 122, 255);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool cutCorner =
                        (openTop && openLeft && x == 0 && y == height - 1) ||
                        (openTop && openRight && x == width - 1 && y == height - 1) ||
                        (openBottom && openLeft && x == 0 && y == 0) ||
                        (openBottom && openRight && x == width - 1 && y == 0);
                    if (cutCorner)
                    {
                        pixels[y * width + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    int sx = x, sy = y;
                    if (rotateSource)
                    {
                        switch (gravitySide)
                        {
                            case 0: sx = width - 1 - x; sy = height - 1 - y; break;  // Up
                            case 1: sx = y; sy = height - 1 - x; break;              // Right
                            case 3: sx = width - 1 - y; sy = x; break;               // Left
                            default: sx = x; sy = y; break;                          // Down (2)
                        }
                    }

                    Color32 color = source[sy * width + sx];
                    bool onTop = openTop && y == height - 1;
                    bool onBottom = openBottom && y == 0;
                    bool onLeft = openLeft && x == 0;
                    bool onRight = openRight && x == width - 1;
                    bool onRim = onTop || onBottom || onLeft || onRight;
                    bool onSurface =
                        (surfaceSide == 0 && onTop) ||
                        (surfaceSide == 1 && onRight) ||
                        (surfaceSide == 2 && onBottom) ||
                        (surfaceSide == 3 && onLeft);

                    if (onSurface)
                    {
                        Color32 crest = Color32.Lerp(color, surfaceTint, .58f);
                        crest.a = (byte)Mathf.RoundToInt(color.a * .95f);
                        pixels[y * width + x] = crest;
                    }
                    else if (onRim)
                    {
                        Color32 edge = Color32.Lerp(color, deepTint, .32f);
                        edge.a = (byte)Mathf.RoundToInt(color.a * .9f);
                        pixels[y * width + x] = edge;
                    }
                    else
                    {
                        pixels[y * width + x] = color;
                    }
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        int WaterMask(int index, int[] water) => ComputeWaterMask(current, index, water);

        public static int ComputeWaterMask(Level level, int index, int[] water)
        {
            if (level == null || index < 0) return 15;
            int width = level.Width;
            int count = level.Width * level.Height;
            if (index == level.Exit) return 15;
            bool Has(int cell) => cell >= 0 && cell < count && cell != level.Exit &&
                System.Array.IndexOf(water, cell) >= 0;

            int mask = 0;
            if (!Has(index - width)) mask |= 1;   // open top
            if (!Has(index + width)) mask |= 2;   // open bottom
            if (!Has(index - 1) || index % width == 0) mask |= 4;    // open left
            if (!Has(index + 1) || index % width == width - 1) mask |= 8; // open right
            return mask;
        }

        void CreateWaterGlowLayer()
        {
            if (geometry == null || waters == null || waters.Length == 0 || waterGlowSprite == null)
                return;

            var layerObject = new GameObject("WaterGlow", typeof(RectTransform));
            waterGlowLayer = layerObject.GetComponent<RectTransform>();
            waterGlowLayer.SetParent(geometry, false);
            waterGlowLayer.anchorMin = waterGlowLayer.anchorMax = new Vector2(.5f, .5f);
            waterGlowLayer.pivot = new Vector2(.5f, .5f);
            waterGlowLayer.sizeDelta = new Vector2(current.Width * cell, current.Height * cell);
            waterGlowLayer.anchoredPosition = Vector2.zero;

            waterGlows = new Image[waters.Length];
            for (int i = 0; i < waters.Length; i++)
            {
                if (waters[i] == null) continue;
                var glowObject = new GameObject("Glow " + i,
                    typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rect = glowObject.GetComponent<RectTransform>();
                rect.SetParent(waterGlowLayer, false);
                rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(cell * 1.55f, cell * 1.55f);
                rect.anchoredPosition = waters[i].anchoredPosition;

                var image = glowObject.GetComponent<Image>();
                image.sprite = waterGlowSprite;
                image.color = WaterGlowTint;
                image.material = waterSurface.Material;
                image.raycastTarget = false;
                waterGlows[i] = image;
            }
        }

        static readonly Color StillWaterTint = new Color32(126, 208, 198, 232);

        void AnimateWater()
        {
            int gravitySide = (6 - activeTurn) & 3;
            int idleTick = Mathf.FloorToInt(Time.unscaledTime * 6f);
            int calmTick = Mathf.FloorToInt(Time.unscaledTime * 3f);
            int flowTick = Mathf.FloorToInt(Time.unscaledTime * 15f);
            bool flowing = waterSliding || Time.unscaledTime < waterFlowUntil;
            if (waterVariants != null && waterVariants.Length > 0 && waterMasks != null &&
                waterImages != null)
            {
                waterFrame = idleTick % waterVariants.Length;
                int calmFrame = calmTick % waterVariants.Length;
                int flowFrame = waterFlowVariants != null && waterFlowVariants.Length > 0
                    ? flowTick % waterFlowVariants.Length : 0;
                var idleSet = waterVariants[waterFrame];
                var calmSet = waterVariants[calmFrame];
                var flowSet = waterFlowVariants != null && waterFlowVariants.Length > 0
                    ? waterFlowVariants[flowFrame] : null;
                for (int i = 0; i < waterImages.Length; i++)
                {
                    if (waterImages[i] == null) continue;
                    int mask = i < waterMasks.Length ? waterMasks[i] : 0;
                    bool isSpring = waterIsSpring != null && i < waterIsSpring.Length && waterIsSpring[i];
                    var set = isSpring ? calmSet : (flowing && flowSet != null ? flowSet : idleSet);
                    var perMask = set != null && mask >= 0 && mask < set.Length ? set[mask] : null;
                    var sprite = perMask != null && gravitySide < perMask.Length ? perMask[gravitySide] : null;
                    if (sprite != null) waterImages[i].sprite = sprite;
                }
            }
            else if (waterFrames.Length > 0 && waterImages != null && idleTick % waterFrames.Length != waterFrame)
            {
                waterFrame = idleTick % waterFrames.Length;
                for (int i = 0; i < waterImages.Length; i++)
                    if (waterImages[i] != null) waterImages[i].sprite = waterFrames[waterFrame];
            }

            ApplyWaterMergeVisuals();
            int foamTick = Mathf.FloorToInt(Time.unscaledTime * 4f);
            if (foamFrames.Length > 0 && foamImages != null && foamTick % foamFrames.Length != foamFrame)
            {
                foamFrame = foamTick % foamFrames.Length;
                for (int i = 0; i < foamImages.Length; i++)
                    if (foamImages[i] != null) foamImages[i].sprite = foamFrames[foamFrame];
            }
        }

        void AnimateFish()
        {
            if (fishImage == null || dying) return;
            // Between moves the fish hovers on its idle set; the swim loop only
            // runs while the room/step animation is actually carrying it.
            bool idle = !busy || respawning;
            float dt = Time.unscaledDeltaTime;
            if (idle && !fishIdle)
            {
                fishIdleAnim = 0f;
                fishOnceFacing = fishFacing;
                ResetFishOnce();
            }
            else if (!idle && fishIdle)
            {
                // Moving or turning interrupts a bubble/doze and restarts the wait.
                fishOnceActive = false;
                fishOnceClock = 0f;
                ResetFishOnce();
            }
            fishIdle = idle;

            int frame;
            Sprite[] frames;
            if (idle)
            {
                if (!fishOnceActive && fishOnceFacing != fishFacing)
                {
                    fishOnceFacing = fishFacing;
                    ResetFishOnce();
                }

                if (fishOnceActive)
                {
                    fishOnceClock += dt;
                    bool bubble = SideIdle(fishOnceFacing);
                    frames = bubble ? FishArt.Bubble(fishOnceFacing) : FishArt.Doze(fishOnceFacing);
                    frame = FishArt.OnceFrameAt(fishOnceClock,
                        bubble ? FishArt.BubbleSeconds : FishArt.DozeSeconds);
                    if (fishOnceClock >= (bubble ? FishArt.BubbleTotalSeconds : FishArt.DozeTotalSeconds))
                    {
                        fishIdleAnim = FishArt.IdleFrameStart(
                            bubble ? FishArt.BubbleReturnIdleFrame : FishArt.DozeReturnIdleFrame);
                        fishOnceActive = false;
                        ResetFishOnce();
                    }
                }
                else
                {
                    fishIdleAnim += dt;
                    frame = FishArt.IdleFrameAt(fishIdleAnim);
                    frames = FishArt.Idle(fishFacing);
                    fishOnceWait -= dt;
                    // Start only on idle frame 0 — bubble_0 / doze_0 are that exact
                    // pose, so entering the flourish never jumps.
                    if (fishOnceWait <= 0f && FishArt.IdleFrameAt(fishIdleAnim) == 0)
                    {
                        fishOnceActive = true;
                        fishOnceClock = 0f;
                        fishOnceFacing = fishFacing;
                    }
                }
            }
            else
            {
                fishAnim += dt;
                frame = FishArt.FrameAt(fishAnim);
                frames = FishArt.Swim(fishFacing);
            }

            // The four sets per direction are separate drawings, so a change of
            // facing (or of set) has to repaint even when the index did not move.
            if (frame == fishFrame && fishFacing == fishShown && idle == fishShownIdle) return;
            fishFrame = frame;
            fishShown = fishFacing;
            fishShownIdle = idle;
            if (frames != null && frames.Length > 0)
                fishImage.sprite = frames[Mathf.Clamp(frame, 0, frames.Length - 1)];
        }

        /// <summary>Sideways facings idle with bubbles, up/down with a doze.</summary>
        static bool SideIdle(FishFacing facing) =>
            facing == FishFacing.Left || facing == FishFacing.Right;

        /// <summary>3–5 s between bubble bursts, 6–10 s between dozes.</summary>
        void ResetFishOnce()
        {
            bool vertical = !SideIdle(fishFacing);
            fishOnceWait = UnityEngine.Random.Range(vertical ? 6f : 3f, vertical ? 10f : 5f);
        }

        void SetupFishUnderwaterVisuals()
        {
            if (fishShadowRect != null) Destroy(fishShadowRect.gameObject);
            if (fishRippleLayer != null) Destroy(fishRippleLayer.gameObject);
            fishShadowRect = null;
            fishShadowImage = null;
            fishRippleLayer = null;
            for (int i = 0; i < fishRipples.Length; i++) fishRipples[i] = default;

            if (fishUnderwaterMaterial == null)
                fishUnderwaterMaterial = FishUnderwaterFx.CreateUIMaterial();
            if (fishImage != null && fishUnderwaterMaterial != null)
                fishImage.material = fishUnderwaterMaterial;

            fishSubmerge = IsFishInWater() ? 1f : 0f;
            fishIdleRippleTimer = UnityEngine.Random.Range(0.9f, 1.6f);
            fishSwimRippleCooldown = 0f;
            hasLastFishRipplePos = false;

            if (fish == null || geometry == null) return;

            var shadowGo = new GameObject("FishUnderwaterShadow", typeof(RectTransform), typeof(Image));
            fishShadowRect = shadowGo.GetComponent<RectTransform>();
            fishShadowRect.SetParent(geometry, false);
            fishShadowRect.anchorMin = fish.anchorMin;
            fishShadowRect.anchorMax = fish.anchorMax;
            fishShadowRect.pivot = fish.pivot;
            fishShadowRect.sizeDelta = fish.sizeDelta;
            fishShadowImage = shadowGo.GetComponent<Image>();
            fishShadowImage.preserveAspect = true;
            fishShadowImage.raycastTarget = false;
            fishShadowImage.color = FishUnderwaterFx.ShadowColor;

            fishRippleLayer = HubUi.NewRect(geometry, "FishSurfaceRipples", Vector2.zero, Vector2.zero);
            for (int i = 0; i < fishRipples.Length; i++)
            {
                var rGo = new GameObject("FishRipple_" + i, typeof(RectTransform), typeof(Image));
                var rRect = rGo.GetComponent<RectTransform>();
                rRect.SetParent(fishRippleLayer, false);
                rRect.anchorMin = rRect.anchorMax = new Vector2(0.5f, 0.5f);
                rRect.pivot = new Vector2(0.5f, 0.5f);
                var rImg = rGo.GetComponent<Image>();
                rImg.preserveAspect = true;
                rImg.raycastTarget = false;
                rImg.enabled = false;
                fishRipples[i] = new UIFishRipple { Rect = rRect, Image = rImg };
            }
            EnsureFishUnderwaterOrder();
        }

        void EnsureFishUnderwaterOrder()
        {
            if (fishShadowRect != null) fishShadowRect.SetAsLastSibling();
            if (fish != null) fish.SetAsLastSibling();
            if (fishRippleLayer != null) fishRippleLayer.SetAsLastSibling();
        }

        bool IsFishInWater()
        {
            if (position == null) return true;
            if (dying)
            {
                if (position.GateDeathCell >= 0) return true;
                return Array.IndexOf(position.Water, position.FishVisual) >= 0;
            }
            return position.Rider >= 0 && position.Rider < position.Water.Length && position.Water[position.Rider] >= 0;
        }

        void SpawnUIFishRipple(Vector2 pos, Color color, float duration, float startSize, float endSize)
        {
            var frames = FishUnderwaterFx.RippleFrames();
            if (frames.Length == 0 || fishRippleLayer == null) return;
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < fishRipples.Length; i++)
            {
                if (fishRipples[i].Image == null) continue;
                if (!fishRipples[i].Active) { slot = i; break; }
                if (fishRipples[i].Age > oldest) { oldest = fishRipples[i].Age; slot = i; }
            }
            if (slot < 0) return;
            var r = fishRipples[slot];
            r.Active = true;
            r.Age = 0f;
            r.Duration = duration;
            r.StartSize = startSize;
            r.EndSize = endSize;
            r.BaseColor = color;
            r.Rect.anchoredPosition = pos;
            r.Rect.sizeDelta = new Vector2(startSize, startSize);
            r.Rect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            r.Image.sprite = frames[0];
            r.Image.color = color;
            r.Image.enabled = true;
            fishRipples[slot] = r;
        }

        void UpdateFishUnderwaterVisuals()
        {
            if (fish == null || fishImage == null) return;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            float targetSubmerge = IsFishInWater() ? 1f : 0f;
            fishSubmerge = Mathf.MoveTowards(fishSubmerge, targetSubmerge, dt * 6f);
            FishUnderwaterFx.UpdateMaterial(fishUnderwaterMaterial, fishSubmerge, now);

            // Synchronized underwater floor silhouette shadow (screen-down in geometry local space).
            if (fishShadowRect != null && fishShadowImage != null)
            {
                bool showShadow = fishImage.enabled && fish.gameObject.activeInHierarchy && fishImage.sprite != null && fishSubmerge > 0.05f;
                fishShadowImage.enabled = showShadow;
                if (showShadow)
                {
                    float bob = !busy && !dying ? FishUnderwaterFx.IdleBob(now) : 0.35f;
                    Vector2 screenOffset = new Vector2(cell * 0.045f, -cell * (0.105f + 0.032f * bob));
                    Vector2 localOffset = (Vector2)(fish.localRotation * (Vector3)screenOffset);
                    fishShadowRect.anchoredPosition = fish.anchoredPosition + localOffset;
                    fishShadowRect.sizeDelta = fish.sizeDelta;
                    fishShadowRect.localRotation = fish.localRotation;
                    fishShadowRect.localScale = fish.localScale * (0.95f - 0.03f * bob);
                    fishShadowImage.sprite = fishImage.sprite;
                    Color sc = FishUnderwaterFx.ShadowColor;
                    sc.a *= fishSubmerge * (1f - 0.14f * bob);
                    fishShadowImage.color = sc;
                }
            }

            // Surface ripples above fish: wake when swimming/flowing, gentle breathing ring while idling.
            if (fishSwimRippleCooldown > 0f) fishSwimRippleCooldown -= dt;
            Vector2 currentPos = fish.anchoredPosition;
            if (!hasLastFishRipplePos)
            {
                lastFishRipplePos = currentPos;
                hasLastFishRipplePos = true;
            }
            else if (fishSubmerge > 0.5f && !dying && !leaving)
            {
                float moved = Vector2.Distance(currentPos, lastFishRipplePos);
                if (moved >= cell * 0.42f && fishSwimRippleCooldown <= 0f)
                {
                    Vector2 trailPos = Vector2.Lerp(lastFishRipplePos, currentPos, 0.35f);
                    SpawnUIFishRipple(trailPos, FishUnderwaterFx.SwimRippleColor, 0.62f, cell * 0.78f, cell * 1.28f);
                    lastFishRipplePos = currentPos;
                    fishSwimRippleCooldown = FishUnderwaterFx.SwimRippleCooldown;
                    fishIdleRippleTimer = UnityEngine.Random.Range(FishUnderwaterFx.IdleRippleMinInterval, FishUnderwaterFx.IdleRippleMaxInterval);
                }
                else if (!busy)
                {
                    lastFishRipplePos = currentPos;
                    fishIdleRippleTimer -= dt;
                    if (fishIdleRippleTimer <= 0f)
                    {
                        SpawnUIFishRipple(currentPos, FishUnderwaterFx.IdleRippleColor, 0.96f, cell * 0.84f, cell * 1.32f);
                        fishIdleRippleTimer = UnityEngine.Random.Range(FishUnderwaterFx.IdleRippleMinInterval, FishUnderwaterFx.IdleRippleMaxInterval);
                    }
                }
            }
            else
            {
                lastFishRipplePos = currentPos;
            }

            var frames = FishUnderwaterFx.RippleFrames();
            for (int i = 0; i < fishRipples.Length; i++)
            {
                var r = fishRipples[i];
                if (!r.Active || r.Image == null) continue;
                r.Age += dt;
                float k = r.Duration > 0f ? r.Age / r.Duration : 1f;
                if (k >= 1f || frames.Length == 0)
                {
                    r.Active = false;
                    r.Image.enabled = false;
                    fishRipples[i] = r;
                    continue;
                }
                int f = Mathf.Clamp(Mathf.FloorToInt(k * frames.Length), 0, frames.Length - 1);
                r.Image.sprite = frames[f];
                float size = Mathf.Lerp(r.StartSize, r.EndSize, Mathf.SmoothStep(0f, 1f, k));
                r.Rect.sizeDelta = new Vector2(size, size);
                Color c = r.BaseColor;
                float fadeIn = Mathf.Clamp01(k / 0.16f);
                float fadeOut = 1f - Mathf.SmoothStep(0.32f, 1f, k);
                c.a *= fadeIn * fadeOut;
                r.Image.color = c;
                fishRipples[i] = r;
            }
        }

        /// <summary>
        /// The fish is counter-rotated so it stays upright on screen while the room
        /// turns, so its swim set has to be picked from the direction it travels on
        /// screen, not from the room's grid axes.
        /// </summary>
        FishFacing ScreenFacing(Vector2 step, float angle)
        {
            if (step.sqrMagnitude < 1f) return fishFacing;
            float radians = -angle * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            var screen = new Vector2(step.x * cos - step.y * sin, step.x * sin + step.y * cos);
            return FishArt.FacingOf(screen, fishFacing);
        }

        void Update()
        {
            AnimateWater();
            AnimateFish();
            PaintPortals();
            AnimateTimedSensor();
            AnimateLinkedGate();
            AnimateSpikes();
            AnimatePressurePlates();
            AnimateReverseButton();
            var keyboard = Keyboard.current;
            if (!hubMode && hudCanvasRect != null && hudCanvasRect.rect.size != lastCanvasSize)
                ApplyMinimalLevelLayout();
            bool overlayOpen = overlay != null && overlay.IsAnyOverlayOpen;
            tutorialSigns?.Update(keyboard, dimmed: overlayOpen);
            practiceSigns?.Update(keyboard, dimmed: overlayOpen);
            if (dying || respawning || leaving || inputLocked || WaterFx.Busy) return;

            if (!hubMode && overlay != null)
            {
                if (overlay.IsHintOpen)
                {
                    unsolvableElapsed = 0f;
                    if (keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.hKey.wasPressedThisFrame))
                    {
                        overlay.CloseHint();
                        return;
                    }
                    // Allow gameplay while hint is open; OnBoardStateChanged closes the stale hint after a move.
                }
                if (overlay.IsPauseOpen)
                {
                    CancelUndoHold();
                    if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                        overlay.BackFromPause();
                    return;
                }
                if (!won && !busy && !IsTutorial && Time.unscaledTime - lastActionTime >= IdleGlowSeconds)
                    overlay.TriggerGentleHintGlowOnce();
                if (!won && !busy && !IsTutorial && isCurrentPositionUnsolvable && !overlay.IsAnyOverlayOpen)
                {
                    unsolvableElapsed += Time.unscaledDeltaTime;
                    if (unsolvableElapsed >= UnsolvableHintDelaySeconds)
                        overlay.SetUnsolvableHintPulse(true);
                }
            }

            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (hubMode) HubExitRequested?.Invoke();
                else if (!busy && !WaterFx.Busy)
                {
                    CancelUndoHold();
                    lastActionTime = Time.unscaledTime;
                    overlay?.OpenPause();
                }
                return;
            }
            if (keyboard?.rKey.wasPressedThisFrame == true) { Restart(); return; }
            UpdateUndoHold(keyboard);
            if (keyboard == null || keyboard.zKey.isPressed || keyboard.zKey.wasPressedThisFrame) return;
            if (keyboard.hKey.wasPressedThisFrame)
            {
                if (hubMode) Hint();
                else if (!busy && !won)
                {
                    CancelUndoHold();
                    lastActionTime = Time.unscaledTime;
                    overlay?.OpenQuickHint();
                }
                return;
            }
            if (hubMode && keyboard.tabKey.wasPressedThisFrame) { ToggleSidePanel(); return; }
            if (hubMode && IsHubFocusCell() &&
                (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
            {
                HubInteractionRequested?.Invoke(position.Fish);
                return;
            }
            if (keyboard.qKey.wasPressedThisFrame) Play(Move.TurnLeft, Key.Q);
            else if (keyboard.eKey.wasPressedThisFrame) Play(Move.Turn, Key.E);
            else if (keyboard.spaceKey.wasPressedThisFrame) Play(Move.Turn);
            else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) Play(Move.Up);
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) Play(Move.Right);
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) Play(Move.Down);
            else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) Play(Move.Left);
        }

        void UpdateUndoHold(Keyboard keyboard)
        {
            double now = Time.unscaledTimeAsDouble;
            if (keyboard?.zKey.wasPressedThisFrame == true)
            {
                keyboardUndoAt = now + UndoHoldDelay;
                Undo();
            }
            if (keyboard?.zKey.isPressed != true) keyboardUndoAt = double.PositiveInfinity;

            bool pointerHeld = now >= pointerUndoAt;
            if ((!pointerHeld && now < keyboardUndoAt) || now < nextUndoRepeatAt || !CanUndo) return;
            if (pointerHeld) undoPointerRepeated = true;
            nextUndoRepeatAt = now + UndoRepeatInterval;
            overlay?.OnBoardStateChanged();
            StartCoroutine(AnimateUndo(quick: true));
        }

        void CancelUndoHold()
        {
            undoPointerId = null;
            pointerUndoAt = keyboardUndoAt = double.PositiveInfinity;
            nextUndoRepeatAt = 0;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelUndoHold();
        }

        void OnDisable() => CancelUndoHold();

        void LateUpdate()
        {
            overlay?.RefreshHintLayoutIfNeeded();
            mobileControls?.Show(!won && !dying && !respawning && !leaving && !inputLocked &&
                !WaterFx.Busy && !CutsceneOverlay.Active &&
                (overlay == null || !overlay.IsPauseOpen));
            waterSurface?.UpdateTransform(geometry);
            UpdateFishUnderwaterVisuals();
        }

        void OnDestroy()
        {
            mobileControls?.Dispose();
            overlay?.Dispose();
            waterSurface?.Destroy();
            if (fishUnderwaterMaterial != null)
            {
                Destroy(fishUnderwaterMaterial);
                fishUnderwaterMaterial = null;
            }
        }

        void StartLevelMusic()
        {
            if (hubMode) return;
            if (levelMusic == null) levelMusic = gameObject.AddComponent<SceneMusic>();
            var mix = AudioMixConfig.Current;
            levelMusic.Play("Audio/LevelMusic", mix != null ? mix.levelMusic : AudioMixConfig.DefaultLevelMusicVolume);
        }

        /// <summary>Bind the puzzle to the board that is already in the scene.</summary>
        void Load()
        {
            ClearRestartTutorial();
            ClearDeadEndState();
            CancelUndoHold();
            current = definition.ToLevel();
            index = definition.levelIndex;
            history.Clear();
            busy = won = false;
            position = Puzzle.Begin(current);
            inputLocked = false;
            if (hubMode && hubSpawnCell >= 0 && position != null)
            {
                int rider = Array.IndexOf(position.Water, hubSpawnCell);
                if (rider >= 0)
                    position = new Position(position.Water, rider, position.Boxes,
                        position.Turn, position.Gate, position.Pearl);
            }

            SetHeader();
            if (position == null)
            {
                Debug.LogError("WaterTurn: 关卡数据无效 —— " + definition.levelName);
                return;
            }

            geometry = boardView.room;
            cell = boardView.cell;
            waterSurface?.Destroy();
            waterSurface = new WaterSurface(current, cell, "Art/Water/WaterUI", StillWaterRoom);
            waterSurface.UpdateTransform(geometry);
            waters = boardView.water ?? new RectTransform[0];
            foams = boardView.foam ?? new RectTransform[0];
            waterMasks = new int[waters.Length];
            waterIsSpring = new bool[waters.Length];
            waterMergeStarts = new float[waters.Length];
            waterMergeAxes = new int[waters.Length];
            waterPaintScales = new float[waters.Length];
            waterPaintColors = new Color[waters.Length];
            for (int i = 0; i < waters.Length; i++)
            {
                waterMergeStarts[i] = -1f;
                waterPaintScales[i] = 1f;
                waterPaintColors[i] = WaterTint;
            }
            waterSliding = false;
            waterFlowUntil = 0f;
            activeTurn = 0;
            waterImages = new Image[waters.Length];
            waterScales = new Vector3[waters.Length];
            for (int i = 0; i < waters.Length; i++)
            {
                waterImages[i] = waters[i].GetComponent<Image>();
                waterImages[i].material = waterSurface.Material;
                // Settled tiles touch at their edges and do not blend over each other.
                var rect = waters[i].rect;
                waterScales[i] = new Vector3(cell / rect.width, cell / rect.height, waters[i].localScale.z);
            }
            foamImages = new Image[foams.Length];
            for (int i = 0; i < foams.Length; i++)
            {
                foamImages[i] = foams[i].GetComponent<Image>();
                // The old foam frame was a full 153px rounded square around
                // every single water cell, so adjacent cells showed a white
                // lattice and each splash overlapped its neighbours. The water
                // itself is a seamless tile; keep the surface clean and let the
                // animated water texture carry the motion.
                if (foams[i] != null) foams[i].gameObject.SetActive(false);
            }
            fish = boardView.player;
            fishImage = fish != null ? fish.GetComponent<Image>() : null;
            SetupFishUnderwaterVisuals();
            crates = ResolveCrates();
            crateScales = new Vector3[crates.Length];
            for (int i = 0; i < crates.Length; i++) crateScales[i] = crates[i].localScale;
            gate = boardView.gate;
            gateFrame = boardView.gateFrame;
            gateTargetOpen = position.Gate;
            sensorGateOpening = false;
            gateOpenAmount = position.Gate ? 1f : 0f;
            pearl = boardView.pearl;
            sensor = boardView.sensor;
            if (fishImage != null) fishImage.preserveAspect = true;
            BuildMechanismViews();

            waterFrame = foamFrame = -1;
            leaving = dying = respawning = false;
            fishFacing = FishFacing.Right;
            fishShown = (FishFacing)(-1);
            fishFrame = -1;
            fishIdleAnim = 0f;
            fishOnceActive = false;
            if (fish != null) fish.localScale = Vector3.one;
            if (fishImage != null)
            {
                var idle = FishArt.Idle(fishFacing);
                if (idle != null && idle.Length > 0) fishImage.sprite = idle[0];
            }
            Paint(position, position, position.Turn * 90f, 1);
            SetHudStatus(hubMode
                ? (WebRuntimeBridge.UseTouchControls ? "游到潮心旁，点「进入」共鸣。" : "游到潮心旁，按 E / Enter 共鸣。")
                : "把鱼送到黑色圆角出口。");
            lastActionTime = Time.unscaledTime;
            consecutiveUndos = 0;
            if (!hubMode && restartStreakLevel != index)
            {
                restartStreakLevel = index;
                restartStreakCount = 0;
            }
            Refresh();
            if (hubMode)
            {
                ApplyStillWaterHud();
                if (StillWaterRoom) ApplyStillWaterPanel();
                else ApplySidePanelShown();
            }
            else
            {
                if (IsTutorial)
                {
                    if (TutorialStep == 0)
                    {
                        if (tutorialSigns == null)
                            tutorialSigns = new LevelOneSigns(boardFrame, roundedSprite);
                        else tutorialSigns.Reset();
                    }
                    if (LevelHints.CollectMechanisms(current).Count == 0)
                    {
                        if (practiceSigns == null)
                            practiceSigns = new TutorialPracticeSigns(boardFrame, roundedSprite, current.Hint);
                        else practiceSigns.Reset();
                    }
                }
                ApplyMinimalLevelLayout();
                overlay?.OnLevelLoaded();
                if (restartStreakCount >= 2)
                    overlay?.TriggerGentleHintGlowOnce();
            }
            StartLevelMusic();
            NotifyHubFocus();
        }

        /// <summary>
        /// 场景里可能只摆了一个箱子；把箱子数组补齐到这一关需要的数量。
        /// 多出来的箱子是同一个预制体的副本，位置每帧由 <see cref="Paint"/> 摆。
        /// </summary>
        RectTransform[] ResolveCrates()
        {
            var list = new List<RectTransform>();
            if (boardView.crates != null)
                foreach (var view in boardView.crates)
                    if (view != null) list.Add(view);
            if (list.Count == 0 && boardView.crate != null) list.Add(boardView.crate);
            if (list.Count == 0) return new RectTransform[0];
            while (list.Count < position.Boxes.Length)
                list.Add(Instantiate(list[0], list[0].parent));
            return list.ToArray();
        }

        /// <summary>
        /// 机关都是 Room 的子物体，跟着房间旋转，与盘面格子对齐。
        /// </summary>
        void BuildMechanismViews()
        {
            if (mechanismLayer != null) Destroy(mechanismLayer.gameObject);
            if (surfaceMechanismLayer != null) Destroy(surfaceMechanismLayer.gameObject);
            portalImages.Clear();
            portalFlashes.Clear();
            plateImages.Clear();
            plateCells.Clear();
            platePressed.Clear();
            plateTransitionUntil.Clear();
            latchImages.Clear();
            latchCells.Clear();
            timedSensorButton = boardView.timedSensorButton;
            timedSensorTarget = timedSensorDepth = timedSensorVelocity = 0f;
            spongeImages.Clear();
            spongeScales.Clear();
            spongeCells.Clear();
            spongeSoaked.Clear();
            StopSpikeRoutines();
            spikeImages.Clear();
            spikeCells.Clear();
            spikeNextGlint.Clear();
            spikeGlintUntil.Clear();
            waterShownOverride = -1;
            valveArrows.Clear();
            valveDirs.Clear();
            valveSockets.Clear();
            reverseButton = null;
            reverseButtonFace = null;
            reverseButtonImage = null;
            reversePressed = false;
            reverseTransitionUntil = -1f;
            reverseCell = -1;
            if (geometry == null || current == null) return;
            int portalIndex = 0;
            for (int p = 0; p < current.Portal.Length && portalIndex < boardView.portals.Length; p++)
            {
                if (current.Portal[p] < 0) continue;
                var image = boardView.portals[portalIndex++];
                if (image != null) portalImages.Add(p, image);
            }

            var layer = new GameObject("Mechanisms", typeof(RectTransform));
            mechanismLayer = (RectTransform) layer.transform;
            mechanismLayer.SetParent(geometry, false);
            mechanismLayer.anchorMin = mechanismLayer.anchorMax = new Vector2(.5f, .5f);
            mechanismLayer.pivot = new Vector2(.5f, .5f);
            mechanismLayer.anchoredPosition = Vector2.zero;
            mechanismLayer.sizeDelta = Vector2.zero;
            // 水面盖住普通机关，重压板和泉眼标记在水面上方、箱子和鱼下方。
            if (gate != null) gate.rectTransform.SetAsLastSibling();
            CollectSpikeViews();
            if (gateFrame != null) gateFrame.rectTransform.SetAsLastSibling();
            if (timedSensorButton != null) timedSensorButton.rectTransform.SetAsLastSibling();
            foreach (var membrane in boardView.membranes)
                if (membrane != null) membrane.rectTransform.SetAsLastSibling();
            exitView = current.Exit >= 0 ? geometry.GetComponentInChildren<ExitWhirlpoolView>(true) : null;
            if (exitView != null) exitView.PlaceFloorInset(geometry, Point(current.Exit), cell);
            if (waterGlowLayer != null) Destroy(waterGlowLayer.gameObject);
            CreateWaterGlowLayer();
            foreach (var water in waters) water.SetAsLastSibling();
            bool denseSprings = StillWaterRoom;
            bool showSprings = current.HasSpring && !(hubMode && denseSprings);
            // 传送门与出口漩涡画在水面之上、会动的物件之下。
            foreach (var portal in portalImages.Values) portal.rectTransform.SetAsLastSibling();
            if (exitView != null) exitView.transform.SetAsLastSibling();
            surfaceMechanismLayer = current.Plates.Length > 0 || showSprings
                ? HubUi.NewRect(geometry, "Surface Mechanisms", Vector2.zero, Vector2.zero)
                : null;
            foreach (var crate in crates) crate.SetAsLastSibling();
            EnsureFishUnderwaterOrder();

            int membraneIndex = 0;
            for (int p = 0; p < current.Tiles.Length; p++)
            {

                char tile = current.Tiles[p];
                if (tile == 'X')
                {
                    float plateSize = cell * PressurePlateArt.Size;
                    var plate = Box("Plate " + p, surfaceMechanismLayer, plateSize, plateSize, Color.white);
                    plate.anchoredPosition = Point(p);
                    var plateImage = plate.GetComponent<Image>();
                    plateImage.sprite = PressurePlateArt.Released;
                    plateCells.Add(p);
                    plateImages.Add(plateImage);
                    platePressed.Add(false);
                    plateTransitionUntil.Add(-1f);
                }
                else if (tile == '^' || tile == 'v' || tile == '>' || tile == '<')
                {
                    // 单向阀：深色方槽 + 一支白箭头。箭头跟着房间转，
                    // 所以玩家能直接从画面上看出「这个朝向下水能不能过」。
                    int dir = tile == '^' ? 0 : tile == '>' ? 1 : tile == 'v' ? 2 : 3;
                    float socketSize = cell * ValveArt.SocketSize;
                    var socket = Box("Valve " + tile, mechanismLayer, socketSize, socketSize, ValveArt.SocketColor);
                    socket.anchoredPosition = Point(p);
                    var arrow = new GameObject("Arrow", typeof(RectTransform));
                    var shaft = (RectTransform)arrow.transform;
                    shaft.SetParent(socket, false);
                    shaft.anchorMin = shaft.anchorMax = new Vector2(.5f, .5f);
                    shaft.pivot = new Vector2(.5f, .5f);
                    shaft.sizeDelta = Vector2.zero;
                    shaft.localRotation = Quaternion.Euler(0, 0, dir == 0 ? 0 : dir == 1 ? -90 : dir == 2 ? 180 : 90);
                    Box("Stem", shaft, cell * ValveArt.StemSize.x, cell * ValveArt.StemSize.y, ValveArt.ArrowColor)
                        .anchoredPosition = ValveArt.StemCenter * cell;
                    var tip = Box("Tip", shaft, cell * ValveArt.TipSize.x, cell * ValveArt.TipSize.y, ValveArt.ArrowColor);
                    tip.anchoredPosition = ValveArt.TipCenter * cell;
                    tip.localRotation = Quaternion.Euler(0, 0, ValveArt.TipRotation);
                    // 反向按钮压住时整支箭头转 180°，所以在画的时候要记住基准朝向。
                    valveArrows.Add(shaft);
                    valveDirs.Add(dir);
                    valveSockets.Add(socket.GetComponent<Image>());
                }
                else if (tile == 'r')
                {
                    reverseCell = p;
                    if (ReverseButtonArt.Released != null)
                    {
                        float btnSize = cell * ReverseButtonArt.Size;
                        var button = Box("Reverse " + p, mechanismLayer, btnSize, btnSize, Color.white);
                        button.anchoredPosition = Point(p);
                        reverseButtonImage = button.GetComponent<Image>();
                        reverseButtonImage.sprite = ReverseButtonArt.Released;
                    }
                    else
                    {
                        // 反向按钮白模兜底：珊瑚色菱形底座 + 左右两个小三角。
                        var button = Box("Reverse " + p, mechanismLayer, cell * .70f, cell * .70f,
                            new Color32(236, 116, 92, 255));
                        button.anchoredPosition = Point(p);
                        button.localRotation = Quaternion.Euler(0, 0, 45);
                        reverseButton = button;
                        reverseButtonFace = Box("Face", button, cell * .46f, cell * .46f,
                            new Color32(30, 40, 50, 255)).GetComponent<Image>();
                        for (int side = -1; side <= 1; side += 2)
                        {
                            var chevron = Box(side < 0 ? "Chevron L" : "Chevron R", button,
                                cell * .15f, cell * .15f, new Color32(255, 214, 196, 255));
                            chevron.anchoredPosition = new Vector2(side * cell * .13f, 0);
                            chevron.localRotation = Quaternion.Euler(0, 0, 45);
                        }
                    }
                }
                else if (tile == 's')
                {
                    if (p == current.Latch && timedSensorButton != null) continue;
                    // 时效感应格：琥珀色菱形，压住时转青——和闸门同色系，暗示它直接驱动闸门。
                    var latch = Box("Latch " + p, mechanismLayer, cell * .58f, cell * .58f,
                        new Color32(255, 188, 112, 255));
                    latch.anchoredPosition = Point(p);
                    latch.localRotation = Quaternion.Euler(0, 0, 45);
                    Box("Core", latch, cell * .30f, cell * .30f, new Color32(26, 38, 48, 255));
                    latchCells.Add(p);
                    latchImages.Add(latch.GetComponent<Image>());
                }
                else if (tile == 'M')
                {
                    if (membraneIndex < boardView.membranes.Length && boardView.membranes[membraneIndex++] != null)
                        continue;
                    // 水桥：半透明的筛面。水进不来，鱼能直接穿过去，
                    // 所以它画得比墙"薄"——看得见后面的地板，才像能穿。
                    var film = Box("Membrane " + p, mechanismLayer, cell * .94f, cell * .94f,
                        new Color32(150, 240, 235, 38));
                    film.anchoredPosition = Point(p);
                    float rib = Mathf.Max(2f, cell * .05f);
                    for (int i = -1; i <= 1; i++)
                    {
                        Box("Rib V", film, rib, cell * .92f, new Color32(170, 246, 240, 120))
                            .anchoredPosition = new Vector2(i * cell * .29f, 0);
                        Box("Rib H", film, cell * .92f, rib, new Color32(170, 246, 240, 120))
                            .anchoredPosition = new Vector2(0, i * cell * .29f);
                    }
                }
                else if (tile == 'A')
                {
                    // 吸水海绵：项目里没有现成素材，用 SpongeArt 现场画的像素海绵。
                    var sponge = new GameObject("Sponge " + p,
                        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var rect = sponge.GetComponent<RectTransform>();
                    rect.SetParent(mechanismLayer, false);
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
                    rect.pivot = new Vector2(.5f, .5f);
                    rect.sizeDelta = new Vector2(cell * .84f, cell * .84f);
                    rect.anchoredPosition = Point(p);
                    var image = sponge.GetComponent<Image>();
                    image.sprite = SpongeArt.Dry;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    spongeImages.Add(image);
                    spongeScales.Add(rect.localScale);
                    spongeCells.Add(p);
                    spongeSoaked.Add(false);
                }
                else if (Level.IsSpringTile(tile) && showSprings)
                {
                    // 静水（固定泉眼）：去除原菱形泉眼图标，采用与大厅一致的石渠外沿镶边 + 青碧静水色调，
                    // 仅在不与相邻静水接壤的边绘制镶边，与可滑动的普通活水清晰区分。
                    Vector2 center = Point(p);
                    float thickness = Mathf.Max(2f, cell * .07f);
                    float span = cell * .94f;
                    var rim = new Color32(108, 218, 206, 175);
                    int x = p % current.Width;
                    int y = p / current.Width;
                    int[] dx = { 0, 0, -1, 1 };
                    int[] dy = { -1, 1, 0, 0 };
                    for (int side = 0; side < 4; side++)
                    {
                        int nx = x + dx[side];
                        int ny = y + dy[side];
                        if (nx >= 0 && nx < current.Width && ny >= 0 && ny < current.Height &&
                            Level.IsSpringTile(current.Tiles[ny * current.Width + nx]))
                            continue;
                        bool horizontal = side < 2;
                        var bar = Box("Canal Rim", surfaceMechanismLayer,
                            horizontal ? span : thickness, horizontal ? thickness : span, rim);
                        bar.anchoredPosition = center + new Vector2(
                            horizontal ? 0 : (side == 2 ? -1f : 1f) * cell * .455f,
                            horizontal ? (side == 0 ? 1f : -1f) * cell * .455f : 0);
                    }
                }
            }
        }

        RectTransform Box(string name, Transform parent, float width, float height, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(width, height);
            var image = go.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        static bool SameBoxes(Position a, Position b)
        {
            if (a.Boxes.Length != b.Boxes.Length) return false;
            for (int i = 0; i < a.Boxes.Length; i++)
                if (a.Boxes[i] != b.Boxes[i]) return false;
            return true;
        }

        /// <summary>The panel starts collapsed, so the level opens at full size.</summary>
        void ApplySidePanelHidden()
        {
            panelHidden = true;
            if (sidePanel == null) return;
            sidePanel.gameObject.SetActive(false);
            if (sideGroup != null)
            {
                sideGroup.alpha = 0f;
                sideGroup.interactable = false;
                sideGroup.blocksRaycasts = false;
            }
            boardFrame.sizeDelta = new Vector2(BoardFrameWidthExpanded, BoardFrameHeight);
            boardCenter.anchoredPosition =
                new Vector2(BoardFrameLeft + BoardFrameWidthExpanded * .5f, BoardCenterY);
            boardCenter.localScale = Vector3.one * ZoomScale();
            if (panelToggleLabel != null) LocalizedLabel.Set(panelToggleLabel, "显示面板 ◀");
        }

        void ApplySidePanelShown()
        {
            panelHidden = false;
            if (sidePanel == null) return;
            sidePanel.gameObject.SetActive(true);
            sidePanel.anchoredPosition = new Vector2(SidePanelShownX, SidePanelTop);
            if (sideGroup != null)
            {
                sideGroup.alpha = 1f;
                sideGroup.interactable = true;
                sideGroup.blocksRaycasts = true;
            }
            boardFrame.sizeDelta = new Vector2(BoardFrameWidth, BoardFrameHeight);
            boardCenter.anchoredPosition = new Vector2(BoardCenterShownX, BoardCenterY);
            boardCenter.localScale = Vector3.one;
            if (panelToggleLabel != null) LocalizedLabel.Set(panelToggleLabel, "隐藏面板 ▶");
        }

        /// <summary>
        /// 海绵吸水：载着鱼的那格水不是「消失」，是**被吸进海绵肚子里**。
        /// 所以演出分三拍，缺一拍玩家就读不懂因果：
        ///   1. 水格朝着那块海绵飞过去、一路缩小淡出（方向必须对着海绵，不能原地缩）；
        ///   2. 海绵被灌得先压扁再鼓起，换成「喝饱」的湿图，并且永久保持——干/湿两态是
        ///      「它喝过水」这件事唯一能留在盘面上的证据；
        ///   3. HUD 的水位当场掉一格，停一拍让玩家看清「那格水没了」，再进死亡演出。
        /// 旧版是「所有海绵一起鼓一下 + 0.26s 后直接炸」，吸水全被死亡炸屏盖掉了。
        /// </summary>
        IEnumerator SpongeSequence(int rider, int spongeCell, bool throughPortal)
        {
            if (dying || busy) yield break;
            busy = true;
            if (throughPortal) interactionAudio.PlayPortal();
            interactionAudio.PlaySponge();

            RectTransform body = rider >= 0 && rider < waters.Length ? waters[rider] : null;
            Image bodyImage = body != null ? body.GetComponent<Image>() : null;
            int spongeIndex = SpongeIndex(spongeCell);
            RectTransform sponge = spongeIndex >= 0 ? spongeImages[spongeIndex].rectTransform : null;
            Vector3 spongeBase = spongeIndex >= 0 ? spongeScales[spongeIndex] : Vector3.one;
            Vector2 from = body != null ? body.anchoredPosition : Vector2.zero;
            Vector2 to = spongeCell >= 0 ? Point(spongeCell) : from;

            if (hud.status != null) LocalizedLabel.Set(hud.status, "海绵把那格水吸了进去 —— 鱼没有水可乘。");
            HideWaterFoam(rider);

            // 第 1 拍：水被抽走。前 55% 一边飞一边缩，后 45% 淡出，海绵同步播吸水帧动画。
            const float absorb = .42f;
            Sprite[] absorbFrames = SpongeArt.AbsorbFrames;
            Image spongeImage = spongeIndex >= 0 ? spongeImages[spongeIndex] : null;
            for (float t = 0f; t < absorb; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(t / absorb);
                float ease = Mathf.SmoothStep(0f, 1f, k);
                if (body != null)
                {
                    body.anchoredPosition = Vector2.Lerp(from, to, ease * ease);
                    float shrink = Mathf.Lerp(1f, .16f, Mathf.Clamp01(ease * 1.15f));
                    body.localScale = waterScales[rider] * shrink;
                    if (bodyImage != null)
                    {
                        var tint = WaterTint;
                        tint.a *= 1f - Mathf.SmoothStep(.3f, 1f, k);
                        bodyImage.color = tint;
                    }
                }
                if (spongeImage != null && absorbFrames != null && absorbFrames.Length > 0)
                {
                    int frame = Mathf.Clamp((int)(k * absorbFrames.Length), 0, absorbFrames.Length - 1);
                    spongeImage.sprite = absorbFrames[frame];
                    if (sponge != null) sponge.localScale = spongeBase * Mathf.Lerp(1f, 1.05f, ease);
                }
                yield return null;
            }

            // 第 2 拍：水没了；海绵换成「喝饱」的湿图，从此比干的时候胖一点。
            if (body != null) body.gameObject.SetActive(false);
            if (spongeIndex >= 0)
            {
                spongeImages[spongeIndex].sprite = SpongeArt.Wet;
                spongeSoaked[spongeIndex] = true;
                if (sponge != null) sponge.localScale = spongeBase * 1.05f;
            }
            // 第 3 拍：水位掉一格，停一拍再进小鱼死亡动画，让「水少了」先落地。
            waterShownOverride = Mathf.Max(0, AliveWater(position) - 1);
            Refresh();
            for (float t = 0f; t < .30f; t += Time.unscaledDeltaTime) yield return null;

            busy = false;
            StartCoroutine(DeathSequence("海绵把那格水吸干了 —— 鱼跟着一起没了。"));
        }

        void HideWaterFoam(int index)
        {
            if (index < 0) return;
            if (index < foams.Length && foams[index] != null) foams[index].gameObject.SetActive(false);
            if (waterGlows != null && index < waterGlows.Length && waterGlows[index] != null)
                waterGlows[index].gameObject.SetActive(false);
            if (waterMasks != null && index < waterMasks.Length) waterMasks[index] = 0;
        }

        int SpongeIndex(int cell) => cell < 0 ? -1 : spongeCells.IndexOf(cell);

        SpongeEat[] BuildSpongeEats(Position source, Position result, int[] absorbedAt)
        {
            if (absorbedAt == null) return null;
            int count = absorbedAt.Length;
            var eats = new SpongeEat[count];
            var indices = new List<int>();
            for (int i = 0; i < count; i++)
            {
                eats[i].SpongeCell = -1;
                eats[i].SpongeIndex = -1;
                int spongeCell = absorbedAt[i];
                int spongeIdx = SpongeIndex(spongeCell);
                if (spongeCell < 0 || spongeIdx < 0) continue;
                eats[i].SpongeCell = spongeCell;
                eats[i].SpongeIndex = spongeIdx;
                indices.Add(i);
            }
            if (indices.Count == 0) return null;

            int direction = (6 - result.Turn) % 4;
            int width = current.Width;
            indices.Sort((a, b) =>
            {
                int ca = source.Water[a], cb = source.Water[b];
                int pa = Puzzle.Xs[direction] * (ca % width) + Puzzle.Ys[direction] * (ca / width);
                int pb = Puzzle.Xs[direction] * (cb % width) + Puzzle.Ys[direction] * (cb / width);
                return pb.CompareTo(pa);
            });

            var perSpongeCount = new Dictionary<int, int>();
            foreach (int i in indices)
            {
                int sIdx = eats[i].SpongeIndex;
                perSpongeCount.TryGetValue(sIdx, out int order);
                eats[i].Order = order;
                perSpongeCount[sIdx] = order + 1;
            }
            foreach (int i in indices)
                eats[i].GroupCount = perSpongeCount[eats[i].SpongeIndex];
            return eats;
        }

        static int MaxSpongeEatGroup(SpongeEat[] eats)
        {
            if (eats == null) return 0;
            int max = 0;
            for (int i = 0; i < eats.Length; i++)
                if (eats[i].SpongeCell >= 0 && eats[i].GroupCount > max)
                    max = eats[i].GroupCount;
            return max;
        }

        void TriggerSpongeGulp(int idx)
        {
            if (idx < 0 || idx >= spongeImages.Count || spongeImages[idx] == null) return;
            if (!spongeSoaked[idx])
            {
                spongeSoaked[idx] = true;
                StartCoroutine(PlaySpongeAbsorb(idx));
            }
            else
            {
                StartCoroutine(PlaySpongePulse(idx));
            }
        }

        IEnumerator PlaySpongePulse(int idx)
        {
            const float pulseDuration = .16f;
            for (float t = 0f; t < pulseDuration; t += Time.unscaledDeltaTime)
            {
                if (idx >= spongeSoaked.Count || !spongeSoaked[idx]
                    || idx >= spongeImages.Count || spongeImages[idx] == null)
                    yield break;
                float k = t / pulseDuration;
                float bulge = 1.05f + Mathf.Sin(k * Mathf.PI) * .12f;
                float squash = 1.05f - Mathf.Sin(k * Mathf.PI) * .08f;
                if (idx < spongeScales.Count)
                    spongeImages[idx].rectTransform.localScale = new Vector3(
                        spongeScales[idx].x * bulge,
                        spongeScales[idx].y * squash,
                        spongeScales[idx].z);
                yield return null;
            }
            if (idx < spongeSoaked.Count && spongeSoaked[idx] && idx < spongeImages.Count && spongeImages[idx] != null && idx < spongeScales.Count)
                spongeImages[idx].rectTransform.localScale = spongeScales[idx] * 1.05f;
        }

        /// <summary>撤销＝回到吸水之前：只复原在剩余历史中尚未被吸过水的海绵。</summary>
        void RestoreSpongeSoakFromHistory()
        {
            var stillWet = new HashSet<int>();
            foreach (var entry in history)
            {
                if (entry.SpongeEats == null) continue;
                foreach (var eat in entry.SpongeEats)
                    if (eat.SpongeIndex >= 0) stillWet.Add(eat.SpongeIndex);
            }
            for (int i = 0; i < spongeSoaked.Count && i < spongeImages.Count; i++)
            {
                bool wet = stillWet.Contains(i);
                spongeSoaked[i] = wet;
                spongeImages[i].sprite = wet ? SpongeArt.Wet : SpongeArt.Dry;
                if (i < spongeScales.Count)
                    spongeImages[i].rectTransform.localScale = spongeScales[i] * (wet ? 1.05f : 1f);
            }
        }

        IEnumerator PlaySpongeAbsorb(int idx)
        {
            Sprite[] absorbFrames = SpongeArt.AbsorbFrames;
            const float frameTime = .085f;
            if (absorbFrames != null)
            {
                for (int f = 0; f < absorbFrames.Length; f++)
                {
                    if (idx >= spongeSoaked.Count || !spongeSoaked[idx]
                        || idx >= spongeImages.Count || spongeImages[idx] == null)
                        yield break;
                    spongeImages[idx].sprite = absorbFrames[f];
                    if (idx < spongeScales.Count)
                        spongeImages[idx].rectTransform.localScale = spongeScales[idx] * Mathf.Lerp(1f, 1.05f, (f + 1f) / absorbFrames.Length);
                    for (float t = 0f; t < frameTime; t += Time.unscaledDeltaTime)
                    {
                        if (idx >= spongeSoaked.Count || !spongeSoaked[idx]) yield break;
                        yield return null;
                    }
                }
            }
            if (idx < spongeSoaked.Count && spongeSoaked[idx] && idx < spongeImages.Count && spongeImages[idx] != null)
            {
                spongeImages[idx].sprite = SpongeArt.Wet;
                if (idx < spongeScales.Count)
                    spongeImages[idx].rectTransform.localScale = spongeScales[idx] * 1.05f;
            }
        }

        /// <summary>撤销＝回到吸水之前：湿图、鼓起、水位覆盖全部复原。</summary>
        void ResetSpongeSoak()
        {
            for (int i = 0; i < spongeSoaked.Count && i < spongeImages.Count; i++)
            {
                if (!spongeSoaked[i]) continue;
                spongeSoaked[i] = false;
                spongeImages[i].sprite = SpongeArt.Dry;
                if (i < spongeScales.Count)
                    spongeImages[i].rectTransform.localScale = spongeScales[i];
            }
        }

        static int AliveWater(Position p)
        {
            if (p == null) return 0;
            int count = 0;
            foreach (int cell in p.Water)
                if (cell >= 0) count++;
            return count;
        }

        /// <summary>
        /// 收集棋盘上的尖刺（Grate）视图并播放开局伸出动画。
        /// </summary>
        void CollectSpikeViews()
        {
            if (geometry == null || current == null) return;
            for (int i = 0; i < geometry.childCount; i++)
            {
                var child = geometry.GetChild(i);
                if (!child.name.StartsWith("Grate")) continue;
                var img = child.GetComponent<Image>();
                if (img == null) continue;
                int cellIdx = -1;
                if (child.name.Length > 6 && int.TryParse(child.name.Substring(6), out int parsed))
                    cellIdx = parsed;
                int idx = spikeImages.Count;
                spikeImages.Add(img);
                spikeCells.Add(cellIdx);
                spikeNextGlint.Add(Time.unscaledTime + 2.4f + (idx % 5) * 0.7f);
                spikeGlintUntil.Add(-1f);
                if (SpikeArt.Retracted != null) img.sprite = SpikeArt.Retracted;
                spikeRoutines.Add(StartCoroutine(PlaySpikeExtend(idx, idx * 0.04f)));
            }
        }

        void StopSpikeRoutines()
        {
            for (int i = 0; i < spikeRoutines.Count; i++)
                if (spikeRoutines[i] != null) StopCoroutine(spikeRoutines[i]);
            spikeRoutines.Clear();
        }

        void AnimatePressurePlates()
        {
            if (plateImages.Count == 0 || PressurePlateArt.Released == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < plateImages.Count; i++)
            {
                var img = plateImages[i];
                if (img == null) continue;
                Sprite next;
                if (now < plateTransitionUntil[i] && PressurePlateArt.Pressing != null)
                    next = PressurePlateArt.Pressing;
                else if (platePressed[i])
                    next = PressurePlateArt.Pressed ?? PressurePlateArt.Released;
                else
                    next = PressurePlateArt.IdleSpriteAt(i, now);
                if (img.sprite != next) img.sprite = next;
            }
        }

        void AnimateReverseButton()
        {
            if (reverseButtonImage == null || ReverseButtonArt.Released == null) return;
            float now = Time.unscaledTime;
            Sprite next;
            if (now < reverseTransitionUntil && ReverseButtonArt.Pressing != null)
                next = ReverseButtonArt.Pressing;
            else if (reversePressed)
                next = ReverseButtonArt.Pressed ?? ReverseButtonArt.Released;
            else
                next = ReverseButtonArt.IdleSpriteAt(now);
            if (reverseButtonImage.sprite != next) reverseButtonImage.sprite = next;
        }

        void AnimateSpikes()
        {
            if (spikeImages.Count == 0 || SpikeArt.Idle == null || SpikeArt.Glint == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < spikeImages.Count; i++)
            {
                var img = spikeImages[i];
                if (img == null) continue;
                if (i < spikeRoutines.Count && spikeRoutines[i] != null) continue;
                if (spikeGlintUntil[i] > 0f)
                {
                    if (now >= spikeGlintUntil[i])
                    {
                        img.sprite = SpikeArt.Idle;
                        spikeGlintUntil[i] = -1f;
                        spikeNextGlint[i] = now + 3.0f + ((i * 13) % 7) * 0.45f;
                    }
                }
                else if (now >= spikeNextGlint[i])
                {
                    img.sprite = SpikeArt.Glint;
                    spikeGlintUntil[i] = now + 0.12f;
                }
            }
        }

        void TriggerSpikeSnap(int cell)
        {
            bool matched = false;
            for (int i = 0; i < spikeImages.Count; i++)
            {
                if (spikeCells[i] != cell) continue;
                matched = true;
                RestartSpikeSnap(i);
            }
            if (!matched)
            {
                for (int i = 0; i < spikeImages.Count; i++)
                    RestartSpikeSnap(i);
            }
        }

        void RestartSpikeSnap(int idx)
        {
            if (idx < 0 || idx >= spikeImages.Count || spikeImages[idx] == null) return;
            if (idx < spikeRoutines.Count && spikeRoutines[idx] != null)
                StopCoroutine(spikeRoutines[idx]);
            while (spikeRoutines.Count <= idx) spikeRoutines.Add(null);
            spikeGlintUntil[idx] = -1f;
            spikeRoutines[idx] = StartCoroutine(PlaySpikeSnap(idx));
        }

        IEnumerator PlaySpikeExtend(int idx, float delay)
        {
            if (delay > 0f)
                for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;

            var frames = SpikeArt.ExtendFrames;
            float step = 1f / SpikeArt.FrameRate;
            for (int f = 0; f < frames.Length; f++)
            {
                if (idx >= spikeImages.Count || spikeImages[idx] == null) yield break;
                if (frames[f] != null) spikeImages[idx].sprite = frames[f];
                for (float t = 0f; t < step; t += Time.unscaledDeltaTime) yield return null;
            }
            if (idx < spikeImages.Count && spikeImages[idx] != null && SpikeArt.Idle != null)
                spikeImages[idx].sprite = SpikeArt.Idle;
            if (idx < spikeRoutines.Count) spikeRoutines[idx] = null;
        }

        IEnumerator PlaySpikeSnap(int idx)
        {
            var retract = SpikeArt.RetractFrames;
            var extend = SpikeArt.ExtendFrames;
            float fastStep = 1f / 24f;
            for (int f = 0; f < 3 && f < retract.Length; f++)
            {
                if (idx >= spikeImages.Count || spikeImages[idx] == null) yield break;
                if (retract[f] != null) spikeImages[idx].sprite = retract[f];
                for (float t = 0f; t < fastStep; t += Time.unscaledDeltaTime) yield return null;
            }
            float extendStep = 1f / 18f;
            for (int f = 0; f < extend.Length; f++)
            {
                if (idx >= spikeImages.Count || spikeImages[idx] == null) yield break;
                if (extend[f] != null) spikeImages[idx].sprite = extend[f];
                for (float t = 0f; t < extendStep; t += Time.unscaledDeltaTime) yield return null;
            }
            if (idx < spikeImages.Count && spikeImages[idx] != null && SpikeArt.Idle != null)
                spikeImages[idx].sprite = SpikeArt.Idle;
            if (idx < spikeRoutines.Count) spikeRoutines[idx] = null;
        }

        /// <summary>
        /// Gates, grates and sponges all kill. Play the full 6-frame fish death
        /// animation first, then softly fade to black and reload the chamber.
        /// </summary>
        IEnumerator DeathSequence(string reason = "小鱼碰到了闸门 —— 冷光一闪。")
        {
            if (dying) yield break;
            dying = true;
            busy = true;
            interactionAudio.PlayDeath();
            if (hud.status != null) LocalizedLabel.Set(hud.status, reason);
            if (fish != null)
            {
                fish.localScale = new Vector3(fishFacing == FishFacing.Left ? -1f : 1f, 1f, 1f);
                EnsureFishUnderwaterOrder();
            }
            var reaction = StartCoroutine(PlayDeathAnimation());
            yield return new WaitForSecondsRealtime(.16f);
            yield return WaterFx.Instance.DeathTide(FishScreenPoint(), opening: false);
            yield return reaction;
            fishFacing = FishFacing.Right;
            fishShown = (FishFacing)(-1);
            Load();
            respawning = true;
            busy = true;
            yield return new WaitForSecondsRealtime(WaterFx.BlackHoldSeconds);
            yield return WaterFx.Instance.DeathTide(FishScreenPoint(), opening: true);
            respawning = false;
            busy = false;
        }

        Vector2 FishScreenPoint()
        {
            if (fish == null) return new Vector2(Screen.width, Screen.height) * .5f;
            var canvas = fish.GetComponentInParent<Canvas>();
            var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? canvas.worldCamera : null;
            return RectTransformUtility.WorldToScreenPoint(camera, fish.position);
        }

        IEnumerator PlayDeathAnimation()
        {
            var frames = FishArt.Death();
            if (frames == null || frames.Length == 0) yield break;
            for (int i = 0; i < frames.Length; i++)
            {
                if (fishImage == null || fish == null) yield break;
                fishImage.sprite = frames[i];
                float duration = i < FishArt.DeathSeconds.Length ? FishArt.DeathSeconds[i] : .15f;
                for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                    yield return null;
            }
        }

        /// <summary>Continue to the next room or return to the hall at the chapter end.</summary>
        IEnumerator ClearSequence()
        {
            if (leaving) yield break;
            leaving = true;
            levelMusic?.FadeOut();
            interactionAudio.PlayLevelClear();
            if (exitView != null)
                yield return exitView.Release();
            else
                yield return new WaitForSecondsRealtime(.35f);
            if (IsTutorial)
            {
                int nextStep = TutorialStep + 1;
                if (nextStep < GameSession.TutorialCount)
                {
                    WaterFx.GoToTutorial(nextStep);
                }
                else
                {
                    GameSession.CompleteTutorial();
                    HubGame.AcceptTutorialArrival();
                    WaterFx.GoToHub(-1);
                }
                yield break;
            }
            int advance = GameSession.NextLevelAfterClear(index);
            if (index >= 0 && index < Campaign.Levels.Length)
            {
                int hintsUsed = overlay != null ? overlay.HintUseCount : 0;
                var rating = LevelRating.Evaluate(index, current, history.Count, hintsUsed);
                bool isNewRecord = GameSession.RecordLevelRating(index, rating.Beads, rating.Moves,
                    out int bestBeads, out int bestMoves);
                string levelTag = index >= Campaign.VisibleLevels ? "EX" : (index + 1).ToString("00");
                string actionLabel = advance >= 0 ? "下一关" : "返回大厅";

                var outcome = ClearCardOutcome.Continue;
                yield return WaterFx.Instance.ShowClearCard(
                    levelTag, rating, bestBeads, bestMoves, isNewRecord, actionLabel,
                    chosen => outcome = chosen,
                    beadIndex => interactionAudio.PlayRatingBead(beadIndex));

                if (outcome == ClearCardOutcome.Replay)
                {
                    if (LevelManager.Instance == null)
                    {
                        WaterFx.Instance.HideClearCard();
                        leaving = false;
                        Load();
                    }
                    else WaterFx.RestartLevelWithIris();
                    yield break;
                }
            }
            if (advance >= 0)
            {
                WaterFx.GoToLevel(advance);
            }
            else
            {
                if (GameSession.InChapterRun)
                {
                    GameSession.ReturnChapter = GameSession.ChapterRunChapter;
                    GameSession.EndChapterRun();
                }
                WaterFx.GoToHub(index);
            }
        }

        void SetHudStatus(string message)
        {
            if (hud != null && hud.status != null) LocalizedLabel.Set(hud.status, message);
        }

        void SetHeader()
        {
            if (hubMode)
            {
                if (hud.headline != null) LocalizedLabel.Set(hud.headline, string.IsNullOrEmpty(hubHeadline) ? "潮汐大厅" : hubHeadline);
                if (hud.instructions != null) LocalizedLabel.Set(hud.instructions, hubHint);
                return;
            }
            if (hud.headline != null)
                LocalizedLabel.Set(hud.headline, IsStandalone ? current.Name : IsTutorial
                    ? $"{Mathf.Max(0, TutorialStep) + 1:00} / {GameSession.TutorialCount}  {current.Name}"
                    : index >= Campaign.VisibleLevels
                        ? "EX  " + current.Name
                        : (index + 1).ToString("00") + "  " + current.Name);
            if (hud.instructions != null) LocalizedLabel.Set(hud.instructions, current.Hint);
        }

        void Play(Move move, Key tutorialKey = Key.None)
        {
            if (won || busy || dying || position == null) return;
            if (!hubMode && overlay != null && overlay.IsPauseOpen) return;
            lastActionTime = Time.unscaledTime;
            // 静水大厅：转动没有意义（水一格都不会动），直接忽略，免得把地图转歪。
            if (StillWaterRoom && (move == Move.Turn || move == Move.TurnLeft)) return;
            var portalPaths = current.HasPortal ? new List<PortalTransit>[position.Water.Length] : null;
            var absorbedAt = current.HasSponge ? new int[position.Water.Length] : null;
            Position result = Puzzle.Apply(current, position, move, out Block block, portalPaths, out var boxTransit,
                out int absorbedRider, out bool crossedBridge, absorbedAt);
            var boxMotion = boxTransit.HasValue ? new BoxPortalMotion(boxTransit.Value) : null;
            if (result == null)
            {
                // 海绵：水被喝掉的这一手不再是「不允许」，而是一次真正的失败——
                // 鱼骑的那格水没了，鱼也就没了。
                if (block == Block.Sponge)
                {
                    StartCoroutine(SpongeFatalSequence(move, absorbedRider, absorbedAt, portalPaths, boxMotion));
                    return;
                }
                // Grates are lethal too: the move that would drag the fish into the
                // bars kills it instead of being politely refused. Crate pushes that
                // merely hit a grate are still just blocked (Block.Crate).
                if (block == Block.Grate)
                {
                    // Let the fatal move finish on the board first: the fish is
                    // dragged onto the bars, then the death sequence takes over.
                    // Sponge cells are collected here too — a turn can only reach the
                    // bars after a sponge drinks the water that was shielding them,
                    // and that gulp is exactly what the player needs to see.
                    Position lethal = Puzzle.ApplyLethal(current, position, move, out bool touched, absorbedAt);
                    if (lethal != null && touched)
                    {
                        StartCoroutine(Animate(move, lethal, true, boxMotion: boxMotion, absorbedAt: absorbedAt,
                            crossedBridge: crossedBridge));
                        return;
                    }
                }
                SetHudStatus(
                    block == Block.Crate ? "箱子前面没有可以推入的位置。" :
                    block == Block.Arrow ? "单向阀只放行顺着箭头的方向，鱼要沿箭头游进去。" :
                    current.HasMembrane ? "鱼只能进入相邻的水格——水桥能穿，但落点必须是水。" :
                    "鱼只能进入相邻的水格。");
                return;
            }
            // Rotating is always allowed, even when the turn would carry the fish
            // into a gate. The gate is what kills; the turn is just how the fish
            // got there — Animate's gate check handles it once the room settles.
            consecutiveUndos = 0;
            overlay?.OnBoardStateChanged();
            tutorialSigns?.AcceptRotation(tutorialKey);
            StartCoroutine(Animate(move, result, portalPaths: portalPaths, boxMotion: boxMotion, absorbedAt: absorbedAt,
                crossedBridge: crossedBridge));
        }

        IEnumerator SpongeFatalSequence(Move move, int rider, int[] absorbedAt,
            List<PortalTransit>[] portalPaths, BoxPortalMotion boxMotion)
        {
            Position source = position;
            var water = (int[])source.Water.Clone();
            bool earlierWater = false;
            for (int i = 0; i < water.Length; i++)
                if (i != rider && absorbedAt[i] >= 0) { water[i] = -1; earlierWater = true; }

            if (earlierWater)
            {
                busy = true;
                int turn = (source.Turn + (move == Move.Turn ? 1 : move == Move.TurnLeft ? 3 : 0)) % 4;
                var intermediate = new Position(water, source.Rider, source.Boxes, turn, source.Gate,
                    source.Pearl, false, source.PlateGate);
                float angle = source.Turn * 90f;
                if (move == Move.Turn || move == Move.TurnLeft)
                {
                    float delta = move == Move.Turn ? 90f : -90f;
                    yield return RotateBoard(source, angle, delta, .19f);
                    angle += delta;
                }
                int spongeCell = absorbedAt[rider];
                absorbedAt[rider] = -1;
                var eats = BuildSpongeEats(source, intermediate, absorbedAt);
                absorbedAt[rider] = spongeCell;
                yield return SlideBoard(source, intermediate, angle,
                    SlideDuration(CountLongestPortalPath(portalPaths), MaxSpongeEatGroup(eats)),
                    portalPaths, boxMotion: boxMotion, spongeEats: eats);
                position = intermediate;
                busy = false;
            }
            yield return SpongeSequence(rider, absorbedAt[rider], portalPaths?[rider]?.Count > 0);
        }

        IEnumerator Animate(Move move, Position result, bool fatal = false, List<PortalTransit>[] portalPaths = null,
            BoxPortalMotion boxMotion = null, int[] absorbedAt = null, bool crossedBridge = false)
        {
            busy = true;
            Position source = position;
            float angle = source.Turn * 90;
            if (crossedBridge) interactionAudio.PlayWaterBridge();
            if (move == Move.Turn || move == Move.TurnLeft)
            {
                float direction = move == Move.Turn ? 1f : -1f;
                yield return RotateBoard(source, angle, direction * 90f, .19f);
                angle += direction * 90;
            }
            int mostTransits = CountLongestPortalPath(portalPaths);
            if (mostTransits == 0) portalPaths = null;
            if (boxMotion != null) mostTransits = Mathf.Max(1, mostTransits);
            interactionAudio.PlayGateChanges(current, source, result);
            var spongeEats = BuildSpongeEats(source, result, absorbedAt);
            int maxEats = MaxSpongeEatGroup(spongeEats);
            float duration = SlideDuration(mostTransits, maxEats);
            yield return SlideBoard(source, result, angle, duration, portalPaths, boxMotion: boxMotion, spongeEats: spongeEats);
            history.Push((source, portalPaths, boxMotion, spongeEats));
            position = result;
            tutorialSigns?.Moved(move != Move.Turn && move != Move.TurnLeft);
            if (!hubMode && history.Count >= 2) overlay?.DismissMechanismToastSoon();
            if (hubMode)
            {
                busy = false;
                Paint(position, position, position.Turn * 90f, 1);
                Refresh();
                int doorIndex = Array.IndexOf(hubDoorCells, position.Fish);
                if (doorIndex >= 0)
                {
                    SetHudStatus(WebRuntimeBridge.UseTouchControls
                        ? "潮心就在旁边。点「进入」共鸣。"
                        : "潮心就在旁边。按 E / Enter 共鸣。");
                }
                else SetHudStatus("水已落定。");
                NotifyHubFocus();
                yield break;
            }
            won = Puzzle.Won(current, result);
            busy = false;
            if (won)
            {
                restartStreakCount = 0;
                overlay?.CloseHint();
                overlay?.ClosePause();
                if (IsStandalone)
                {
                    SetHudStatus("备选关卡完成。");
                    interactionAudio.PlayLevelClear();
                    overlay?.ShowStandaloneClear(history.Count);
                    Paint(result, result, result.Turn * 90f, 1);
                    Refresh();
                    yield break;
                }
                if (IsTutorial)
                {
                    GameSession.RecordTutorialStepClear(TutorialStep);
                    bool hasNext = TutorialStep + 1 < GameSession.TutorialCount;
                    if (!hasNext) GameSession.CompleteTutorial();
                    SetHudStatus(hasNext ? "教学过关，即将进入下一关。" : "教程完成，即将进入潮汐大厅。");
                    Paint(result, result, result.Turn * 90f, 1);
                    Refresh();
                    StartCoroutine(ClearSequence());
                    yield break;
                }
                GameSession.LastCompletedLevel = index;
                GameSession.RecordPalaceClear(index);
                if (index < Campaign.VisibleLevels && (index + 1) % Campaign.LevelsPerChapter == 0)
                    GameSession.MarkChapterCleared(Campaign.Chapter(index));
                if (index == 0)
                    PlayerPrefs.SetInt(GameSession.HubPearlKey, 1);
                if (index >= Campaign.VisibleLevels)
                    PlayerPrefs.SetInt(GameSession.HiddenClearedKey, 1);
                GameSession.RecordLevelClear(index);
                if (GameSession.AllMainLevelsCleared)
                    PlayerPrefs.SetInt(GameSession.HiddenUnlockedKey, 1);
                PlayerPrefs.Save();
                SetHudStatus(index >= Campaign.VisibleLevels
                    ? "隐藏关完成，即将返回大厅。"
                    : index == Campaign.VisibleLevels - 1
                        ? "通关！全部二十五关已完成。"
                        : GameSession.NextLevelAfterClear(index) >= 0 ? "到达出口，即将进入下一关。" : "本章完成，即将返回地图。");
                StartCoroutine(ClearSequence());
            }
            else if (Puzzle.OnGate(current, position) || fatal)
            {
                Paint(result, result, result.Turn * 90f, 1);
                Refresh();
                bool onGate = Puzzle.OnGate(current, position);
                if (!onGate && fatal) TriggerSpikeSnap(result.Fish);
                StartCoroutine(DeathSequence(onGate
                    ? "小鱼碰到了闸门 —— 冷光一闪。"
                    : "小鱼撞上了危险障碍。"));
                yield break;
            }
            else
                SetHudStatus(
                    AliveWater(result) < AliveWater(source) ? "海绵吸走了一格水 —— 它不会再回来了。" :
                    !source.Pearl && result.Pearl ? "已收集珍珠。现在可以交付了。" :
                    !source.Gate && result.Gate ? (current.Plates.Length > 0 && !SameBoxes(source, result)
                        ? "箱子压住重压格，闸门已打开。"
                        : "时效按钮进水，闸门已打开。") :
                    result.Fish == current.Exit ? "先收集珍珠，出口才会开启。" :
                    boxMotion != null ? "箱子已穿过传送门，留意另一端的水路。" :
                    !SameBoxes(source, result) ? "箱子已移位，留意新的水路。" : "水已落定。");
            Paint(result, result, result.Turn * 90f, 1);
            Refresh();
            QueueRestartTutorial();
            QueueDeadEndCheck();
        }

        void QueueRestartTutorial()
        {
            if (hubMode || IsStandalone || won || current.Exit < 0 ||
                (!IsTutorial && PlayerPrefs.GetInt(GameSession.RestartTutorialSeenKey) != 0))
                return;
            if (restartTutorialSearch != null) StopCoroutine(restartTutorialSearch);
            restartTutorialSearch = StartCoroutine(CheckRestartTutorial(position));
        }

        IEnumerator CheckRestartTutorial(Position snapshot)
        {
            yield return null;
            int expanded = 0;
            double sliceEnd = Time.realtimeSinceStartupAsDouble + 0.002;
            foreach (string route in Puzzle.SearchRoutes(current, current.Exit, snapshot, stopAtOtherExits: false))
            {
                if (position != snapshot || busy || dying || leaving || won || route != null)
                {
                    restartTutorialSearch = null;
                    yield break;
                }
                if (++expanded >= 24 || Time.realtimeSinceStartupAsDouble >= sliceEnd)
                {
                    yield return null;
                    expanded = 0;
                    sliceEnd = Time.realtimeSinceStartupAsDouble + 0.002;
                }
            }
            restartTutorialSearch = null;
            if (position != snapshot || busy || dying || leaving || won || restartTutorial != null) yield break;

            var plaque = HubUi.NewImage(hud.transform, "Restart Teaching Sign", Vector2.zero,
                new Vector2(456, 70), roundedSprite, new Color32(14, 33, 44, 240));
            plaque.type = Image.Type.Sliced;
            var border = plaque.gameObject.AddComponent<Outline>();
            border.effectColor = new Color32(126, 220, 226, 175);
            border.effectDistance = new Vector2(1.5f, 1.5f);
            restartTutorial = plaque.rectTransform;
            restartTutorial.anchorMin = restartTutorial.anchorMax = new Vector2(.5f, 1f);
            restartTutorial.pivot = new Vector2(.5f, 1f);
            restartTutorial.anchoredPosition = new Vector2(0, -18f);

            var title = HubUi.NewText(restartTutorial, "Title",
                WebRuntimeBridge.UseTouchControls ? "当前局面无解 · 可点「撤销」或「重开」" : "当前局面无解", 22,
                new Color32(252, 226, 156, 255), TextAnchor.MiddleCenter,
                WebRuntimeBridge.UseTouchControls ? Vector2.zero : new Vector2(-128, 0),
                WebRuntimeBridge.UseTouchControls ? new Vector2(430, 56) : new Vector2(144, 56));
            var titleOutline = title.gameObject.AddComponent<Outline>();
            titleOutline.effectColor = new Color32(3, 12, 18, 255);
            titleOutline.effectDistance = new Vector2(2, -2);

            if (!WebRuntimeBridge.UseTouchControls)
            {
                TutorialKeycaps.Create(restartTutorial, "Z", new Vector2(-20, 0), 50, 2, TutorialKeycaps.Texture);
                var undoCaption = HubUi.NewText(restartTutorial, "Undo Caption", "撤回", 22,
                    Color.white, TextAnchor.MiddleCenter, new Vector2(38, 0), new Vector2(56, 56));
                var undoOutline = undoCaption.gameObject.AddComponent<Outline>();
                undoOutline.effectColor = new Color32(3, 12, 18, 255);
                undoOutline.effectDistance = new Vector2(2, -2);

                TutorialKeycaps.Create(restartTutorial, "R", new Vector2(114, 0), 50, 7, TutorialKeycaps.Texture);
                var restartCaption = HubUi.NewText(restartTutorial, "Restart Caption", "重开", 22,
                    Color.white, TextAnchor.MiddleCenter, new Vector2(172, 0), new Vector2(56, 56));
                var restartOutline = restartCaption.gameObject.AddComponent<Outline>();
                restartOutline.effectColor = new Color32(3, 12, 18, 255);
                restartOutline.effectDistance = new Vector2(2, -2);
            }

            if (!IsTutorial)
            {
                PlayerPrefs.SetInt(GameSession.RestartTutorialSeenKey, 1);
                PlayerPrefs.Save();
            }
        }

        void ClearRestartTutorial()
        {
            if (restartTutorialSearch != null)
            {
                StopCoroutine(restartTutorialSearch);
                restartTutorialSearch = null;
            }
            if (restartTutorial != null)
            {
                Destroy(restartTutorial.gameObject);
                restartTutorial = null;
            }
        }

        void QueueDeadEndCheck()
        {
            if (hubMode || IsStandalone || IsTutorial || won || current == null || current.Exit < 0)
            {
                ClearDeadEndState();
                return;
            }
            if (deadEndCheckRoutine != null) StopCoroutine(deadEndCheckRoutine);
            deadEndCheckRoutine = StartCoroutine(CheckDeadEnd(position));
        }

        IEnumerator CheckDeadEnd(Position snapshot)
        {
            yield return null;
            int expanded = 0;
            double sliceEnd = Time.realtimeSinceStartupAsDouble + 0.002;
            foreach (string route in Puzzle.SearchRoutes(current, current.Exit, snapshot, stopAtOtherExits: false))
            {
                if (position != snapshot || busy || dying || leaving || won)
                {
                    deadEndCheckRoutine = null;
                    yield break;
                }
                if (route != null)
                {
                    deadEndCheckRoutine = null;
                    isCurrentPositionUnsolvable = false;
                    unsolvableElapsed = 0f;
                    overlay?.SetUnsolvableHintPulse(false);
                    yield break;
                }
                if (++expanded >= 24 || Time.realtimeSinceStartupAsDouble >= sliceEnd)
                {
                    yield return null;
                    expanded = 0;
                    sliceEnd = Time.realtimeSinceStartupAsDouble + 0.002;
                }
            }
            deadEndCheckRoutine = null;
            if (position != snapshot || busy || dying || leaving || won) yield break;
            isCurrentPositionUnsolvable = true;
        }

        void ClearDeadEndState()
        {
            if (deadEndCheckRoutine != null)
            {
                StopCoroutine(deadEndCheckRoutine);
                deadEndCheckRoutine = null;
            }
            isCurrentPositionUnsolvable = false;
            unsolvableElapsed = 0f;
            overlay?.SetUnsolvableHintPulse(false);
        }

        IEnumerator RotateBoard(Position state, float angle, float turn, float duration)
        {
            PlayRoomTurnAudio();
            int targetTurn = (state.Turn + (turn > 0f ? 1 : 3)) & 3;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float k = t / duration;
                Paint(state, state, angle + turn * Mathf.SmoothStep(0f, 1f, k), 0f);
                if (k >= .5f) activeTurn = targetTurn;
                yield return null;
            }
            activeTurn = targetTurn;
        }

        IEnumerator SlideBoard(Position source, Position target, float angle, float duration,
            List<PortalTransit>[] portalPaths, bool reversing = false, BoxPortalMotion boxMotion = null,
            SpongeEat[] spongeEats = null)
        {
            interactionAudio.PlayCrateMovement(source, target);
            var portalCues = InteractionAudio.PortalCueTimes(portalPaths, boxMotion != null);
            bool moved = false;
            for (int i = 0; i < source.Water.Length && i < target.Water.Length; i++)
                if (source.Water[i] != target.Water[i]) { moved = true; break; }
            waterSliding = !reversing && moved;
            if (waterSliding) waterFlowUntil = Time.unscaledTime + duration + .42f;
            bool[] mergeTriggered = new bool[waters.Length];
            bool[] eatTriggered = spongeEats != null ? new bool[waters.Length] : null;
            bool trackHudWater = !reversing && spongeEats != null;
            if (trackHudWater)
            {
                waterShownOverride = AliveWater(source);
                Refresh();
            }
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float progress = t / duration;
                interactionAudio.PlayPortalCues(portalCues, progress);
                Paint(source, target, angle, progress, portalPaths, reversing, boxMotion, spongeEats,
                    playSensorAudio: !reversing);
                if (trackHudWater)
                    TriggerSpongeEats(spongeEats, progress, eatTriggered);
                if (!reversing && progress >= .72f)
                    TriggerWaterMerges(source, target, mergeTriggered);
                yield return null;
            }
            UpdateSensorSound(SensorOccupied(target), !reversing);
            interactionAudio.PlayMechanismChanges(current, source, target);
            if (trackHudWater)
            {
                TriggerSpongeEats(spongeEats, 1f, eatTriggered);
                waterShownOverride = -1;
            }
            interactionAudio.PlayPortalCues(portalCues, 1f);
            if (!reversing) TriggerWaterMerges(source, target, mergeTriggered);
            waterSliding = false;
        }

        void TriggerSpongeEats(SpongeEat[] spongeEats, float progress, bool[] triggered)
        {
            if (spongeEats == null || triggered == null) return;
            bool playedSound = Array.IndexOf(triggered, true) >= 0;
            for (int i = 0; i < spongeEats.Length && i < triggered.Length; i++)
            {
                if (triggered[i] || spongeEats[i].SpongeCell < 0) continue;
                float endP = SpongeEatEnd(spongeEats[i]);
                if (progress < endP) continue;
                triggered[i] = true;
                if (!playedSound)
                {
                    interactionAudio.PlaySponge();
                    playedSound = true;
                }
                TriggerSpongeGulp(spongeEats[i].SpongeIndex);
                if (waterShownOverride > 0)
                {
                    waterShownOverride--;
                    Refresh();
                }
            }
        }

        static float SpongeEatEnd(SpongeEat eat)
        {
            if (eat.GroupCount <= 1) return 1f;
            return Mathf.Lerp(.42f, 1f, (float)eat.Order / (eat.GroupCount - 1));
        }

        void TriggerWaterMerges(Position source, Position target, bool[] triggered)
        {
            if (source == null || target == null || waterMergeStarts == null) return;
            for (int i = 0; i < waters.Length && i < source.Water.Length && i < target.Water.Length; i++)
            {
                if (triggered[i] || source.Water[i] < 0 || target.Water[i] < 0) continue;
                int sourceMask = WaterMask(source.Water[i], source.Water);
                int targetMask = WaterMask(target.Water[i], target.Water);
                int gained = sourceMask & ~targetMask;
                if (gained == 0) continue;
                int axis = 0;
                if ((gained & (4 | 8)) != 0) axis |= 1;
                if ((gained & (1 | 2)) != 0) axis |= 2;
                if (axis == 0) continue;
                triggered[i] = true;
                waterMergeStarts[i] = Time.unscaledTime;
                waterMergeAxes[i] = axis;
            }
        }

        void ApplyWaterMergeVisuals()
        {
            if (waters == null || waterMergeStarts == null) return;
            const float mergeDuration = .28f;
            var flashTint = new Color(.78f, .99f, .98f, 1f);
            float now = Time.unscaledTime;
            for (int i = 0; i < waters.Length; i++)
            {
                if (waters[i] == null || !waters[i].gameObject.activeSelf) continue;
                float start = waterMergeStarts[i];
                if (start < 0f) continue;

                float m = (now - start) / mergeDuration;
                float baseScale = i < waterPaintScales.Length ? waterPaintScales[i] : 1f;
                Color baseColor = i < waterPaintColors.Length ? waterPaintColors[i] : WaterTint;
                if (m >= 1f)
                {
                    waterMergeStarts[i] = -1f;
                    waters[i].localScale = waterScales[i] * baseScale;
                    if (waterImages[i] != null) waterImages[i].color = baseColor;
                    continue;
                }

                float pulse = Mathf.Sin(m * Mathf.PI) * (1f - m * .35f);
                int axis = waterMergeAxes[i];
                float sx = axis == 1 ? 1f + .16f * pulse : axis == 2 ? 1f - .12f * pulse : 1f + .14f * pulse;
                float sy = axis == 2 ? 1f + .16f * pulse : axis == 1 ? 1f - .12f * pulse : 1f + .14f * pulse;
                waters[i].localScale = new Vector3(
                    waterScales[i].x * baseScale * sx,
                    waterScales[i].y * baseScale * sy,
                    waterScales[i].z);
                if (waterImages[i] != null)
                {
                    var color = Color.Lerp(baseColor, flashTint, pulse * .55f);
                    color.a = baseColor.a;
                    waterImages[i].color = color;
                }
            }
        }

        static int CountLongestPortalPath(List<PortalTransit>[] portalPaths)
        {
            int longest = 0;
            if (portalPaths != null)
                foreach (var path in portalPaths)
                    if (path != null) longest = Mathf.Max(longest, path.Count);
            return longest;
        }

        static float SlideDuration(int transits, int maxSpongeEats = 0)
        {
            float baseDuration = transits == 0 ? .16f : Mathf.Min(2.8f, .55f + transits * .85f);
            if (maxSpongeEats <= 0) return baseDuration;
            return Mathf.Max(baseDuration, .24f + (maxSpongeEats - 1) * .11f);
        }

        void RecordPortalFlash(int cell, float progress)
        {
            int frame = Mathf.Clamp((int)(progress * PortalFlashFrameCount), 0, PortalFlashFrameCount - 1);
            if (!portalFlashes.TryGetValue(cell, out int previous) || frame > previous)
                portalFlashes[cell] = frame;
        }

        void PaintPortals()
        {
            if (portalImages.Count == 0) return;
            EnsurePortalFrames();
            var idle = PortalIdleFrame();
            foreach (var portal in portalImages)
            {
                var sprite = portalFlashes.TryGetValue(portal.Key, out int frame)
                    ? portalFrames[PortalIdleFrameCount + frame] ?? idle
                    : idle;
                if (portal.Value.sprite != sprite) portal.Value.sprite = sprite;
            }
        }

        Vector2 PortalPosition(int from, int to, IReadOnlyList<PortalTransit> path, float progress, out float scale,
            bool showFlash = false)
        {
            // A hop has an approach, a collapse at the entrance, and a reveal at the exit.
            // There is no interpolated position between the two mouths.
            float phase = progress * (path.Count * 3 + 1);
            scale = 1f;
            foreach (var transit in path)
            {
                if (phase < 1f)
                    return Vector2.Lerp(Point(from), Point(transit.Entrance), Mathf.SmoothStep(0f, 1f, phase));
                if (phase < 2f)
                {
                    if (showFlash) RecordPortalFlash(transit.Entrance, phase - 1f);
                    scale = 1f - Mathf.SmoothStep(0f, 1f, phase - 1f);
                    return Point(transit.Entrance);
                }
                if (phase < 3f)
                {
                    if (showFlash) RecordPortalFlash(transit.Exit, 3f - phase);
                    float reveal = Mathf.SmoothStep(0f, 1f, phase - 2f);
                    scale = reveal;
                    return transit.ExitLand >= 0 && transit.ExitLand != transit.Exit
                        ? Vector2.Lerp(Point(transit.Exit), Point(transit.ExitLand), reveal)
                        : Point(transit.Exit);
                }
                from = transit.ExitLand >= 0 ? transit.ExitLand : transit.Exit;
                phase -= 3f;
            }
            return Vector2.Lerp(Point(from), Point(to), Mathf.SmoothStep(0f, 1f, phase));
        }

        void AnimateTimedSensor()
        {
            if (timedSensorButton == null) return;
            float response = timedSensorTarget > timedSensorDepth ? .035f : .085f;
            timedSensorDepth = Mathf.SmoothDamp(timedSensorDepth, timedSensorTarget, ref timedSensorVelocity,
                response, Mathf.Infinity, Time.unscaledDeltaTime);
            var rect = timedSensorButton.rectTransform;
            rect.anchoredPosition = timedSensorCenter - timedSensorDown * (cell * .12f * (1f - timedSensorDepth));
            rect.localScale = Vector3.one * Mathf.Lerp(1f, .88f, timedSensorDepth);
            timedSensorButton.color = Color32.Lerp(
                new Color32(255, 188, 112, 255), new Color32(120, 239, 234, 255), timedSensorDepth);
        }

        bool SensorOccupied(Position state)
        {
            int button = current.Latch;
            return button >= 0 && Array.IndexOf(state.Water, button) >= 0;
        }

        void UpdateSensorSound(bool pressed, bool play)
        {
            if (play && pressed && !sensorSoundPressed)
                interactionAudio.PlaySensorPress();
            sensorSoundPressed = pressed;
        }

        void AnimateLinkedGate()
        {
            if (gate == null || gateFrame == null) return;
            bool opening = gateTargetOpen || sensorGateOpening;
            gateOpenAmount = Mathf.MoveTowards(gateOpenAmount, opening ? 1f : 0f,
                Time.unscaledDeltaTime / (opening ? .14f : .19f));
            if (gateOpenAmount >= 1f) sensorGateOpening = false;
            float open = Mathf.SmoothStep(0f, 1f, gateOpenAmount);
            var rect = gate.rectTransform;
            rect.anchoredPosition = gateFrame.rectTransform.anchoredPosition + Vector2.up * (rect.rect.height * .44f * open);
            rect.localScale = new Vector3(1f, Mathf.Lerp(1f, .12f, open), 1f);
            gate.color = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0f, 1f, (open - .75f) * 4f));
        }

        void Paint(Position source, Position target, float angle, float progress,
            List<PortalTransit>[] portalPaths = null, bool reversing = false, BoxPortalMotion boxMotion = null,
            SpongeEat[] spongeEats = null, bool playSensorAudio = false)
        {
            float fraction = Mathf.SmoothStep(0f, 1f, progress);
            activeTurn = target.Turn;
            if (geometry != null) geometry.localRotation = Quaternion.Euler(0, 0, -angle);
            portalFlashes.Clear();
            Vector2 exitCenter = current.Exit >= 0 ? Point(current.Exit) : Vector2.zero;
            int buttonCell = current.Latch;
            bool animateSensorPass = !hubMode && index >= 10 && index < 15 && current.HasLatch;
            bool paintTimedSensor = buttonCell >= 0 && (timedSensorButton != null || animateSensorPass);
            if (paintTimedSensor)
            {
                timedSensorCenter = Point(buttonCell);
                timedSensorDown = Quaternion.Euler(0f, 0f, angle) * Vector2.down;
                // Water pressure controls the button, even after its gate has latched open.
                timedSensorTarget = 0f;
            }
            for (int i = 0; i < waters.Length; i++)
            {
                int fromCell = source.Water[i];
                int toCell = target.Water[i];
                bool hasEat = spongeEats != null && i < spongeEats.Length && spongeEats[i].SpongeCell >= 0;
                if (toCell < 0)
                {
                    // 这格水正在被海绵吸干：按水流顺序滑向海绵格并在进入时缩小淡出。
                    float endP = hasEat ? SpongeEatEnd(spongeEats[i]) : 1f;
                    float startP = hasEat && spongeEats[i].Order > 0
                        ? Mathf.Lerp(.42f, 1f, (float)(spongeEats[i].Order - 1) / (spongeEats[i].GroupCount - 1))
                        : 0f;
                    float localP = Mathf.Clamp01((progress - startP) / Mathf.Max(.01f, endP - startP));
                    float localFrac = Mathf.SmoothStep(0f, 1f, localP);
                    Vector2 location = fromCell >= 0 ? Point(fromCell) : waters[i].anchoredPosition;
                    float portalScale = 1f;
                    if (hasEat && fromCell >= 0)
                    {
                        int spongeCell = spongeEats[i].SpongeCell;
                        var path = portalPaths?[i];
                        location = path == null
                            ? Vector2.Lerp(Point(fromCell), Point(spongeCell), localFrac)
                            : PortalPosition(fromCell, spongeCell, path, localP, out portalScale, showFlash: true);
                    }
                    float shrinkT = Mathf.Clamp01((localP - .55f) / .45f);
                    float shrink = Mathf.Lerp(1f, .16f, Mathf.SmoothStep(0f, 1f, shrinkT)) * portalScale;
                    float alpha = 1f - Mathf.SmoothStep(.60f, 1f, localP);
                    waters[i].anchoredPosition = location;
                    waters[i].localScale = waterScales[i] * shrink;
                    if (waterImages[i] != null)
                    {
                        var drained = WaterTint;
                        drained.a *= alpha;
                        waterImages[i].color = drained;
                    }
                    if (i < foams.Length && foams[i] != null) foams[i].gameObject.SetActive(false);
                    if (waterGlows != null && i < waterGlows.Length && waterGlows[i] != null)
                        waterGlows[i].gameObject.SetActive(false);
                    if (waterMasks != null && i < waterMasks.Length) waterMasks[i] = 0;
                    if (localP >= 1f || progress >= 1f) waters[i].gameObject.SetActive(false);
                    continue;
                }
                if (!waters[i].gameObject.activeSelf) waters[i].gameObject.SetActive(true);
                if (waterGlows != null && i < waterGlows.Length && waterGlows[i] != null &&
                    !waterGlows[i].gameObject.activeSelf)
                    waterGlows[i].gameObject.SetActive(true);
                float scale = 1f;
                var waterPath = portalPaths?[i];
                int effectiveFrom = fromCell < 0 && reversing && hasEat ? spongeEats[i].SpongeCell : fromCell;
                if (effectiveFrom < 0) effectiveFrom = toCell;
                var waterLocation = waterPath == null
                    ? Vector2.Lerp(Point(effectiveFrom), Point(toCell), fraction)
                    : PortalPosition(effectiveFrom, toCell, waterPath, progress, out scale, showFlash: true);
                float undoFade = 1f;
                if (fromCell < 0 && reversing)
                {
                    float emerge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / .45f));
                    scale *= Mathf.Lerp(.18f, 1f, emerge);
                    undoFade = emerge;
                }
                // A timed button also reacts to water that slides across the cell without stopping.
                if (paintTimedSensor)
                {
                    float distance = Vector2.Distance(waterLocation, timedSensorCenter);
                    float contact = 1f - Mathf.SmoothStep(0f, 1f, distance / (cell * .65f));
                    timedSensorTarget = Mathf.Max(timedSensorTarget, contact);
                }
                float exitBlend = current.Exit >= 0
                    ? 1f - Mathf.SmoothStep(0f, 1f, Vector2.Distance(waterLocation, exitCenter) / (cell * .6f))
                    : 0f;
                waters[i].anchoredPosition = waterLocation;
                if (waterPaintScales != null && i < waterPaintScales.Length) waterPaintScales[i] = scale;
                bool isSpringWater = current != null && toCell >= 0 && toCell < current.Tiles.Length && Level.IsSpringTile(current.Tiles[toCell]);
                if (waterIsSpring != null && i < waterIsSpring.Length)
                    waterIsSpring[i] = isSpringWater;
                var waterColor = isSpringWater ? StillWaterTint : WaterTint;
                waterColor.a *= undoFade;
                if (waterPaintColors != null && i < waterPaintColors.Length) waterPaintColors[i] = waterColor;
                if (waterMergeStarts == null || i >= waterMergeStarts.Length || waterMergeStarts[i] < 0f)
                {
                    waters[i].localScale = waterScales[i] * scale;
                    if (waterImages[i] != null) waterImages[i].color = waterColor;
                }
                if (waterMasks != null && i < waterMasks.Length)
                {
                    int targetMask = WaterMask(target.Water[i], target.Water);
                    if (!reversing && progress > 0f && progress < .72f && source.Water[i] >= 0 && source.Water[i] != target.Water[i])
                    {
                        int sourceMask = WaterMask(source.Water[i], source.Water);
                        waterMasks[i] = sourceMask | targetMask;
                    }
                    else
                    {
                        waterMasks[i] = targetMask;
                    }
                }
                if (i < foams.Length) foams[i].anchoredPosition = waterLocation;
                if (waterGlows != null && i < waterGlows.Length && waterGlows[i] != null)
                {
                    var glow = waterGlows[i].rectTransform;
                    glow.anchoredPosition = waterLocation;
                    glow.localScale = Vector3.one * scale;
                    var tint = WaterGlowTint;
                    tint.a *= (1f - exitBlend) * undoFade;
                    waterGlows[i].color = tint;
                }
            }
            for (int i = 0; i < crates.Length; i++)
            {
                int from = i < source.Boxes.Length ? source.Boxes[i] : -1;
                int to = i < target.Boxes.Length ? target.Boxes[i] : -1;
                if (to < 0) continue;
                float scale = 1f;
                if (boxMotion != null && from == boxMotion.Transit.From && to == boxMotion.Transit.To)
                {
                    crates[i].anchoredPosition = PortalPosition(from, to, boxMotion.Path, progress, out scale, showFlash: true);
                }
                else
                    crates[i].anchoredPosition = from >= 0
                        ? Vector2.Lerp(Point(from), Point(to), fraction)
                        : Point(to);
                crates[i].localScale = crateScales[i] * scale;
            }
            PaintPortals();
            for (int i = 0; i < plateImages.Count; i++)
            {
                bool pressed = target.HasBox(plateCells[i]);
                if (pressed != platePressed[i])
                {
                    platePressed[i] = pressed;
                    plateTransitionUntil[i] = Time.unscaledTime + 0.07f;
                }
                plateImages[i].sprite = Time.unscaledTime < plateTransitionUntil[i] && PressurePlateArt.Pressing != null
                    ? PressurePlateArt.Pressing
                    : pressed
                        ? PressurePlateArt.Pressed
                        : PressurePlateArt.IdleSpriteAt(i, Time.unscaledTime);
                plateImages[i].color = Color.white;
            }
            for (int i = 0; i < latchImages.Count; i++)
                latchImages[i].color = System.Array.IndexOf(target.Water, latchCells[i]) >= 0
                    ? new Color32(120, 239, 234, 255)
                    : new Color32(255, 188, 112, 255);
            // 反向按钮：水位就是开关。任意一格水停在 r 上，全场箭头整排转 180°；
            // 水一离开就转回去。状态直接用 target.Water 推导，不另存 bool，
            // 所以撤销、重放、提示都自动一致。
            bool reversed = current.HasReverse && System.Array.IndexOf(target.Water, current.Reverse) >= 0;
            for (int i = 0; i < valveArrows.Count; i++)
            {
                if (valveArrows[i] == null) continue;
                int dir = valveDirs[i];
                float baseAngle = dir == 0 ? 0f : dir == 1 ? -90f : dir == 2 ? 180f : 90f;
                valveArrows[i].localRotation = Quaternion.Euler(0, 0, baseAngle + (reversed ? 180f : 0f));
                if (i < valveSockets.Count && valveSockets[i] != null)
                    valveSockets[i].color = reversed
                        ? new Color32(58, 30, 26, 255)
                        : ValveArt.SocketColor;
            }
            if (reverseButtonImage != null)
            {
                if (reversed != reversePressed)
                {
                    reversePressed = reversed;
                    reverseTransitionUntil = Time.unscaledTime + 0.07f;
                }
                reverseButtonImage.sprite = Time.unscaledTime < reverseTransitionUntil && ReverseButtonArt.Pressing != null
                    ? ReverseButtonArt.Pressing
                    : reversed
                        ? (ReverseButtonArt.Pressed ?? ReverseButtonArt.Released)
                        : ReverseButtonArt.IdleSpriteAt(Time.unscaledTime);
                reverseButtonImage.color = Color.white;
            }
            else if (reverseButton != null)
            {
                reverseButton.localScale = Vector3.one * (reversed ? .84f : 1f);
                if (reverseButtonFace != null)
                    reverseButtonFace.color = reversed
                        ? new Color32(255, 198, 128, 255)
                        : new Color32(30, 40, 50, 255);
            }
            if (fish != null)
            {
                int fromCell = source.FishVisual;
                int toCell = target.FishVisual;
                Vector2 from = Point(fromCell), to = Point(toCell);
                float scale = 1f;
                var rawPath = portalPaths?[reversing ? source.Rider : target.Rider];
                IReadOnlyList<PortalTransit> path = rawPath;
                if (!reversing && (target.GateDeathCell >= 0 || target.ExitCell >= 0))
                {
                    int limitCount = target.GateDeathCell >= 0 ? target.GateDeathPortalCount : target.ExitPortalCount;
                    if (rawPath == null || limitCount <= 0) path = null;
                    else if (limitCount < rawPath.Count)
                        path = rawPath.GetRange(0, limitCount);
                }
                fish.anchoredPosition = path == null ? Vector2.Lerp(from, to, fraction)
                    : PortalPosition(fromCell, toCell, path, progress, out scale);
                fish.localScale = Vector3.one * scale;
                fish.localRotation = Quaternion.Euler(0, 0, angle);
                fishFacing = ScreenFacing(to - from, angle);
            }
            if (gateFrame != null)
            {
                gateTargetOpen = target.Gate || (source.Gate && progress < .8f);
                // A fast crossing still leaves enough time for the gate to open visibly.
                if (animateSensorPass && timedSensorTarget >= .2f)
                    sensorGateOpening = true;
            }
            else if (gate != null)
                gate.color = target.Gate ? new Color32(255, 193, 124, 53) : Amber;
            UpdateSensorSound(paintTimedSensor ? timedSensorTarget >= (sensorSoundPressed ? .12f : .20f)
                : SensorOccupied(progress >= 1f ? target : source), playSensorAudio);
            if (sensor != null)
                sensor.color = target.Gate ? Teal : new Color32(55, 120, 124, 255);
            if (pearl != null) pearl.enabled = !target.Pearl;
        }

        void Refresh()
        {
            if (!hubMode)
            {
                overlay?.RefreshUndoInteractable(history.Count > 0);
                return;
            }
            if (hud.readout != null) LocalizedLabel.Set(hud.readout, "步数 " + history.Count);
            if (hud.mechanism != null) LocalizedLabel.Set(hud.mechanism, hubMechanism);
            if (undo != null) undo.interactable = history.Count > 0;
            if (next != null) next.gameObject.SetActive(false);
            for (int i = 0; i < levels.Count; i++)
            {
                levels[i].interactable = false;
                levels[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Plan A: centers and enlarges the board cleanly inside the full viewport
        /// at any resolution (1920x1080, 1280x720, etc.) without clipping during rotation.
        /// </summary>
        void ApplyMinimalLevelLayout()
        {
            if (hud == null || boardCenter == null) return;
            var scaler = hud.GetComponent<CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280f, 800f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }

            Vector2 canvasSize = hudCanvasRect != null ? hudCanvasRect.rect.size : new Vector2(1422f, 800f);
            if (canvasSize.x < 100f || canvasSize.y < 100f)
            {
                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f;
                canvasSize = aspect >= 1.6f
                    ? new Vector2(800f * aspect, 800f)
                    : new Vector2(1280f, 1280f / Mathf.Max(0.5f, aspect));
            }
            lastCanvasSize = canvasSize;

            if (boardFrame != null)
            {
                boardFrame.anchorMin = boardFrame.anchorMax = new Vector2(.5f, .5f);
                boardFrame.pivot = new Vector2(.5f, .5f);
                boardFrame.anchoredPosition = Vector2.zero;
                boardFrame.sizeDelta = canvasSize;
            }

            float scale = ComputeCenteredBoardScale(canvasSize);
            boardCenter.anchorMin = boardCenter.anchorMax = new Vector2(.5f, .5f);
            boardCenter.pivot = new Vector2(.5f, .5f);
            boardCenter.anchoredPosition = Vector2.zero;
            boardCenter.localScale = Vector3.one * scale;

            if (IsTutorial && tutorialSigns != null && current != null)
            {
                float diagHalf = Mathf.Sqrt(current.Width * current.Width + current.Height * current.Height) * cell * scale * .5f;
                float ideal = diagHalf + 150f;
                float maxAllowed = canvasSize.x * .5f - 146f;
                tutorialSigns.SetHorizontalOffset(Mathf.Min(ideal, maxAllowed));
            }
        }

        float GetBoardRightCanvasX()
        {
            if (current == null || boardCenter == null || cell <= 0f) return 0f;
            float settledHalfW = current.Width * cell * boardCenter.localScale.x * 0.5f;
            return boardCenter.anchoredPosition.x + settledHalfW;
        }

        float ComputeCenteredBoardScale(Vector2 canvasSize)
        {
            if (current == null || cell <= 0f) return 1f;
            float w = current.Width * cell;
            float h = current.Height * cell;
            float settledMax = Mathf.Max(w, h);
            float diag = Mathf.Sqrt(w * w + h * h);
            if (settledMax <= 0f || diag <= 0f) return 1f;

            if (IsTutorial)
            {
                // Leave clean side margins for the [Q] and [E] teaching plaques throughout rotation.
                float availW = Mathf.Max(380f, canvasSize.x - 560f);
                float availH = canvasSize.y * .86f;
                float byDiag = Mathf.Min(availW, availH) / diag;
                float bySettled = Mathf.Min(availW * .95f, canvasSize.y * .80f) / settledMax;
                return Mathf.Clamp(Mathf.Min(byDiag, bySettled), 0.7f, 2.4f);
            }

            float maxSettled = Mathf.Min(canvasSize.x * .84f, canvasSize.y * .84f);
            float maxDiag = Mathf.Min(canvasSize.x * .94f, canvasSize.y * .94f);
            return Mathf.Clamp(Mathf.Min(maxSettled / settledMax, maxDiag / diag), 0.7f, 2.6f);
        }

        void ToggleSidePanel()
        {
            // 静水大厅是整屏地图，面板收起来了就不再让 Tab 把它拉回来。
            if (StillWaterRoom || IsTutorial) return;
            ShowSidePanel(panelHidden);
        }

        /// <summary>
        /// Slides the right-hand panel off-screen and lets the board frame grow
        /// into the freed width, zooming the whole level to fit the larger box.
        /// </summary>
        void ShowSidePanel(bool show)
        {
            if (sidePanel == null || boardFrame == null || boardCenter == null) return;
            if (panelRoutine == null && panelHidden == !show) return;
            panelHidden = !show;
            if (panelRoutine != null) StopCoroutine(panelRoutine);
            panelRoutine = StartCoroutine(AnimateSidePanel(show));
        }

        IEnumerator AnimateSidePanel(bool show)
        {
            // It may have been deactivated by a previous hide, so activate it for
            // either direction and animate from its current state.
            sidePanel.gameObject.SetActive(true);

            Vector2 frameFrom = boardFrame.sizeDelta;
            Vector2 frameTo = show
                ? new Vector2(BoardFrameWidth, BoardFrameHeight)
                : new Vector2(BoardFrameWidthExpanded, BoardFrameHeight);
            Vector2 centerFrom = boardCenter.anchoredPosition;
            Vector2 centerTo = show
                ? new Vector2(BoardCenterShownX, BoardCenterY)
                : new Vector2(BoardFrameLeft + BoardFrameWidthExpanded * .5f, BoardCenterY);
            float scaleFrom = boardCenter.localScale.x;
            float scaleTo = show ? 1f : ZoomScale();
            Vector2 panelFrom = sidePanel.anchoredPosition;
            Vector2 panelTo = show
                ? new Vector2(SidePanelShownX, SidePanelTop)
                : new Vector2(SidePanelHiddenX, SidePanelTop);
            float alphaFrom = sideGroup != null ? sideGroup.alpha : 1f;
            float alphaTo = show ? 1f : 0f;

            if (sideGroup != null)
            {
                sideGroup.interactable = show;
                sideGroup.blocksRaycasts = show;
            }

            for (float elapsed = 0f; elapsed < PanelSlideSeconds;)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / PanelSlideSeconds));
                boardFrame.sizeDelta = Vector2.Lerp(frameFrom, frameTo, t);
                boardCenter.anchoredPosition = Vector2.Lerp(centerFrom, centerTo, t);
                boardCenter.localScale = Vector3.one * Mathf.Lerp(scaleFrom, scaleTo, t);
                sidePanel.anchoredPosition = Vector2.Lerp(panelFrom, panelTo, t);
                if (sideGroup != null) sideGroup.alpha = Mathf.Lerp(alphaFrom, alphaTo, t);
                yield return null;
            }

            boardFrame.sizeDelta = frameTo;
            boardCenter.anchoredPosition = centerTo;
            boardCenter.localScale = Vector3.one * scaleTo;
            sidePanel.anchoredPosition = panelTo;
            if (sideGroup != null) sideGroup.alpha = alphaTo;
            if (!show) sidePanel.gameObject.SetActive(false);
            if (panelToggleLabel != null)
                LocalizedLabel.Set(panelToggleLabel, show ? "隐藏面板 ▶" : "显示面板 ◀");
            panelRoutine = null;
        }

        /// <summary>How far the board can grow once the panel is gone.</summary>
        float ZoomScale()
        {
            if (current == null) return 1f;
            float extent = Mathf.Max(current.Width, current.Height) * cell;
            if (extent <= 0f) return 1f;
            float room = Mathf.Min(BoardFrameWidthExpanded * .88f, BoardFrameHeight * .88f);
            // Reserve the side walls for the signs throughout a quarter-turn.
            return Mathf.Clamp(room / extent, 1f, IsTutorial ? 1.05f : 2.6f);
        }

        void Advance()
        {
            if (IsStandalone || !won || index + 1 >= Campaign.VisibleLevels) return;
            NavigateToLevel(index + 1);
        }

        void NavigateToLevel(int target)
        {
            if (leaving || (GameSession.InPalaceRun && target != index)) return;
            if (GameSession.HasChapterKnowledge(Campaign.Chapter(target)))
                WaterFx.GoToLevel(target);
            else
                WaterFx.GoToHub(index);
        }

        void Restart()
        {
            if (dying || respawning || leaving || WaterFx.Busy) return;
            ClearRestartTutorial();
            ClearDeadEndState();
            overlay?.CloseHint();
            overlay?.ClosePause();
            if (hubMode)
            {
                Load();
                return;
            }
            if (restartStreakLevel == index) restartStreakCount++;
            else { restartStreakLevel = index; restartStreakCount = 1; }
            if (LevelManager.Instance == null)
            {
                if (!busy) Load();
            }
            else WaterFx.RestartLevelWithIris();
        }

        void ReturnToHub()
        {
            if (dying || respawning || leaving || WaterFx.Busy) return;
            if (hubMode)
            {
                HubExitRequested?.Invoke();
                return;
            }
            WaterFx.GoToHub(index);
        }

        void ExitTutorial()
        {
            if (dying || leaving) return;
            leaving = true;
            levelMusic?.FadeOut();
            HubGame.AcceptTutorialArrival();
            WaterFx.GoToHub(-1);
        }

        void JumpToChapterStep(int step)
        {
            if (dying || respawning || leaving || WaterFx.Busy) return;
            if (IsTutorial)
            {
                if (step == TutorialStep || !GameSession.IsPalaceStepUnlocked(-1, step)) return;
                leaving = true;
                WaterFx.GoToTutorial(step);
                return;
            }
            if (IsStandalone || index >= Campaign.VisibleLevels) return;
            int chapter = Campaign.Chapter(index);
            int currentStep = index % Campaign.LevelsPerChapter;
            if (step == currentStep || !GameSession.IsPalaceStepUnlocked(chapter, step)) return;
            leaving = true;
            WaterFx.GoToLevel(chapter * Campaign.LevelsPerChapter + step);
        }

#if UNITY_EDITOR
        public void DebugPlayRoute(string route)
        {
            StartCoroutine(DebugRoute(route));
        }

        IEnumerator DebugRoute(string route)
        {
            foreach (char c in route)
            {
                Play((Move)(c - '0'));
                yield return new WaitForSeconds(.5f);
            }
        }
#endif

        bool CanUndo => !busy && !leaving && !dying && history.Count > 0 && (hubMode || overlay == null || !overlay.IsPauseOpen);

        void Undo()
        {
            if (!CanUndo) return;
            lastActionTime = Time.unscaledTime;
            consecutiveUndos++;
            overlay?.OnBoardStateChanged();
            StartCoroutine(AnimateUndo(quick: false));
            if (!hubMode && consecutiveUndos >= 3)
                overlay?.TriggerGentleHintGlowOnce();
        }

        IEnumerator AnimateUndo(bool quick)
        {
            ClearRestartTutorial();
            busy = true;
            if (undo != null) undo.interactable = false;
            waterShownOverride = -1;
            var source = position;
            var previous = history.Pop();
            RestoreSpongeSoakFromHistory();
            var target = previous.Position;
            var portalPaths = previous.PortalPaths;
            var boxMotion = previous.BoxMotion?.Reverse();
            var spongeEats = previous.SpongeEats;
            if (portalPaths != null)
            {
                // This history entry has been consumed, so its paths can be reversed in place.
                foreach (var path in portalPaths)
                {
                    if (path == null) continue;
                    path.Reverse();
                    for (int i = 0; i < path.Count; i++)
                        path[i] = new PortalTransit(path[i].Exit, path[i].Entrance);
                }
            }

            float angle = source.Turn * 90f;
            float turn = Mathf.DeltaAngle(angle, target.Turn * 90f);
            bool moved = source.Fish != target.Fish || !SameBoxes(source, target);
            for (int i = 0; i < source.Water.Length && !moved; i++)
                moved = source.Water[i] != target.Water[i];
            interactionAudio.PlayGateChanges(current, source, target);
            if (moved || portalPaths != null || boxMotion != null)
            {
                int mostTransits = CountLongestPortalPath(portalPaths);
                if (boxMotion != null) mostTransits = Mathf.Max(1, mostTransits);
                yield return SlideBoard(source, target, angle,
                    SlideDuration(mostTransits) * (quick ? .5f : 1f),
                    portalPaths, reversing: true, boxMotion: boxMotion, spongeEats: spongeEats);
            }
            if (turn != 0f)
                yield return RotateBoard(target, angle, turn, quick ? .18f : .24f);

            position = target;
            won = false;
            busy = false;
            tutorialSigns?.Undid();
            SetHudStatus("已恢复到上一步。");
            Paint(position, position, position.Turn * 90f, 1);
            Refresh();
            QueueRestartTutorial();
            QueueDeadEndCheck();
        }

        void Hint()
        {
            if (busy || won) return;
            if (!hubMode && overlay != null)
            {
                overlay.ToggleHint();
                return;
            }
            string route = Puzzle.Solve(current, position);
            SetHudStatus(route == null ? "这个局面走不到出口。撤销一步，试试另一条路线。" :
                "下一步可以" + new[] {"向上游。","向右游。","向下游。","向左游。","顺时针转动房间。","逆时针转动房间。"}[route[0] - '0']);
        }

        Vector2 Point(int p) => new Vector2((p % current.Width - (current.Width - 1) * .5f) * cell,
            ((current.Height - 1) * .5f - p / current.Width) * cell);

        static Sprite MakeWaterGlow()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + .5f) / size * 2f - 1f;
                    float ny = (y + .5f) / size * 2f - 1f;
                    float distance = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    colors[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(colors);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100f);
        }

        static Sprite MakeRounded()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var colors = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cornerX = Mathf.Max(0, Mathf.Abs(x - 31.5f) - 24);
                float cornerY = Mathf.Max(0, Mathf.Abs(y - 31.5f) - 24);
                if (cornerX * cornerX + cornerY * cornerY < 59) colors[y * size + x] = new Color32(255,255,255,255);
            }
            texture.SetPixels32(colors);
            texture.Apply();
            var border = new Vector4(9, 9, 9, 9);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, border);
        }
    }
}
