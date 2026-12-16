using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WaterTurn.Forge;

namespace WaterTurn
{
    public sealed class HubGame : MonoBehaviour
    {
        const float TurnTime = .19f;
        const float FlowTime = .16f;
        const float UndoTurnTime = .24f;
        const float UndoQuickTurnTime = .18f;
        const double UndoHoldDelay = .35;
        const double UndoRepeatInterval = .12;
        const float CameraSmoothTime = .10f;
        const float OverviewSmoothTime = .18f;
        const float SplashVolume = .55f;
        const float PalaceSealSize = 1.75f;
        const string WaterTempleSlicedFolder = "Art/Hub/Tiles/Sliced";
        static readonly string[] ChapterPortalFolders =
        {
            "Art/Hub/Portal/SeaweedPortal",
            "Art/Hub/Portal/AmethystRunePortal",
            "Art/Hub/Portal/TideShellPortal",
            "Art/Hub/Portal/CoralArchPortal",
            "Art/Hub/Portal/BronzeGearPortal",
        };
        const string HubRippleFxFolder = "Art/Hub/Fx/Ripple";
        const string HubOrbFxFolder = "Art/Hub/Fx/Orb";
        const string HubGuideArrowFolder = "Art/Hub/Fx/GuideArrow";
        const string HubGuideRingFolder = "Art/Hub/Fx/GuideRing";
        const string UnderwaterFantasyFolder = "Art/Hub/Background/underwater-fantasy-files/underwater-fantasy-files/Assets/PNG/layers";
        const string TheDrownedFolder = "Art/Hub/Background/the_drowned/the_drowned/1x";

        public enum HubBackdropTheme
        {
            UnderwaterFantasy,
            TheDrowned_Descent,
            TheDrowned_Tower,
            TheDrowned_CarillonField,
            TheDrowned_Silence,
        }

        public static readonly string[] HubMapRows =
        {
            "#########E###########", // 0  第 4 章宫殿 (9,0)
            "#########.~##########", // 1  第 4 章内室独立水
            "##########.##########", // 2  北侧水道
            "##########o##########", // 3  第 4 章固定泉眼
            "##########M##########", // 4  第 4 章水桥
            "##########o#######E##", // 5  第 4 章桥前静水 | 东侧第 3 章宫门 (18,5)
            "######o###o#######^##", // 6  00 教程门 o(6,6) | 北侧静水道 o(10,6) | 单向阀 ^(18,6)
            "##E.G.Poooo...##2..##", // 7  第 1 章 E(2,7) + 尖刺 G(4,7) + 起点 P(6,7) + 大厅静水道 | 传送门 2(16,7)
            "##ooooo..o....1######", // 8  第 1 章静水直通下道 o(2..6,8) + 中轴静水 | 传送门 1(14,8)
            "#######.~o....#######", // 9  第 2 章落水 + 大厅中轴静水 o(9,9) | 隐藏海草位 (10,9)
            "#######~~o~~.~#######", // 10 第 2 章左侧活水 + 落水 + 中轴静水 + 右侧活水
            "#######~so~~..OoX####", // 11 左侧活水 (7,11) + 时效格 s(8,11) + 静水 o(9,11) | 推箱轨 O(14,11) -> o(15,11) -> X(16,11)
            "########.###.########", // 12
            "########D###H########", // 13 第 2 章石闸 D(8,13) | 第 5 章独立重压石闸 H(12,13)
            "########o###.########", // 14 第 2 章门前静水停靠格 o(8,14)
            "########E###E########", // 15 第 2 章 E(8,15) | 第 5 章 E(12,15)
            "#####################", // 16
        };

        const int TutorialX = 6, TutorialDoorY = 6;
        const int HiddenX = 10, HiddenY = 9;
        const int HubLayoutRevision = 15;
        static int TutorialWaterCell => TutorialDoorY * HubMapRows[0].Length + TutorialX;
        static int HiddenCell => HiddenY * HubMapRows[0].Length + HiddenX;

        static bool IsHubFlooded => GameSession.HiddenUnlocked && GameSession.HiddenCleared;
        static int[] savedHiddenEntryWaterCells;

        static string[] CurrentHubMapRows(bool hiddenUnlocked, bool flooded)
        {
            if (flooded)
            {
                var rows = (string[])HubMapRows.Clone();
                for (int y = 0; y < rows.Length; y++)
                {
                    var chars = rows[y].ToCharArray();
                    for (int x = 0; x < chars.Length; x++)
                    {
                        // Open the 2-tile east wall so Chapter 3 is directly connected by water.
                        if (y == 7 && (x == 14 || x == 15))
                        {
                            chars[x] = 'o';
                            continue;
                        }
                        if (chars[x] == '#' || chars[x] == 'P') continue;
                        chars[x] = 'o';
                    }
                    rows[y] = new string(chars);
                }
                return rows;
            }
            if (!hiddenUnlocked) return HubMapRows;
            var unlockedRows = (string[])HubMapRows.Clone();
            var unlockedChars = unlockedRows[HiddenY].ToCharArray();
            unlockedChars[HiddenX] = 'o';
            unlockedRows[HiddenY] = new string(unlockedChars);
            return unlockedRows;
        }

        static bool WasPreFloodWaterCell(int cell)
        {
            if (cell == HiddenCell) return true;
            int w = HubMapRows[0].Length;
            int x = cell % w;
            int y = cell / w;
            if (y < 0 || y >= HubMapRows.Length || x < 0 || x >= w) return false;
            char tile = HubMapRows[y][x];
            return tile == 'P' || tile == '~' || tile == 'o' || tile == 'O' || tile == 'B' || tile == 'b';
        }

        public readonly struct PalaceSpec
        {
            public readonly int Chapter;
            public readonly int X, Y;
            public readonly int DoorstepX, DoorstepY;
            public readonly string ShortName;
            public readonly string Guide;

            public PalaceSpec(int chapter, int x, int y, int doorstepX, int doorstepY, string shortName, string guide)
            {
                Chapter = chapter;
                X = x;
                Y = y;
                DoorstepX = doorstepX;
                DoorstepY = doorstepY;
                ShortName = shortName;
                Guide = guide;
            }
        }

        public static readonly PalaceSpec[] Palaces =
        {
            new PalaceSpec(0, 2, 7, 2, 8, "一·引水", "可沿下侧静水道直接游到门前进入 01；也可旋转绕过尖刺 G 进入。"),
            new PalaceSpec(1, 8, 15, 8, 14, "二·开关", "沿大厅静水游进西南竖井，按 E 顺时针转一次让左侧的水压住时效格 s 开闸 D，再游到门前静水格进入 02。"),
            new PalaceSpec(2, 18, 5, 18, 5, "三·通行", "沿大厅静水游至东侧：经传送门 1→2 穿门后向上顺单向阀 ↑ 进入 03。"),
            new PalaceSpec(3, 9, 0, 9, 0, "四·换乘", "沿北侧静水直抵水桥 M：穿过 M 站上泉眼 o，转室召来内室水换乘进 04。"),
            new PalaceSpec(4, 12, 15, 12, 15, "五·沉箱", "沿大厅静水游至东南侧：把湿箱 B 推过泉眼 o 压上重压板 X，永久开闸 H 进 05。"),
        };

        static readonly Color[] PalaceStone =
        {
            new Color32(128, 194, 154, 255),
            new Color32(176, 146, 214, 255),
            new Color32(118, 174, 224, 255),
            new Color32(212, 134, 152, 255),
            new Color32(218, 178, 108, 255),
        };

        const int WaterSortingOrder = 8;
        const int CrateSortingOrder = 10;
        const int FishSortingOrder = 11;

        static readonly Color Ink = new Color32(12, 23, 37, 245);
        static readonly Color Glass = new Color32(10, 24, 32, 178);
        static readonly Color Control = new Color32(32, 55, 73, 255);
        static readonly Color ControlActive = new Color32(46, 106, 118, 255);
        static readonly Color Paper = new Color32(235, 244, 248, 255);
        static readonly Color Muted = new Color32(161, 185, 201, 255);
        static readonly Color Aqua = new Color32(103, 225, 203, 255);
        static readonly Color Warning = new Color32(255, 185, 133, 255);
        static readonly Color Bronze = new Color32(230, 172, 92, 255);
        static readonly Color CaveFloor = new Color32(152, 167, 154, 255);

        [Serializable]
        public struct BakedValve
        {
            public Transform arrow;
            public int baseDir;
        }

        sealed class Chamber
        {
            public readonly Level Level;
            public readonly Transform Root;
            public readonly Stack<(Position State, List<PortalTransit>[] PortalPaths, BoxTransit? BoxTransit)> History =
                new Stack<(Position, List<PortalTransit>[], BoxTransit?)>();
            public readonly List<int> PortalCells = new List<int>();
            public readonly SpriteRenderer[] Water, Boxes, Mechanisms;
            public readonly SpriteRenderer[] GateFrames;
            public readonly List<(Transform Arrow, int BaseDir)> ValveArrows = new List<(Transform, int)>();
            public readonly SpriteRenderer Fish;
            public Position State;
            public Position Initial;
            public bool Dead;

            public Chamber(Level level, Transform root, SpriteRenderer[] water, SpriteRenderer[] boxes,
                SpriteRenderer[] mechanisms, SpriteRenderer[] gateFrames, SpriteRenderer fish)
            {
                Level = level;
                Root = root;
                Water = water;
                Boxes = boxes;
                Mechanisms = mechanisms;
                GateFrames = gateFrames;
                Fish = fish;
                State = Puzzle.Begin(level);
            }

            public Vector2 Cell(int index) => new Vector2(index % Level.Width - (Level.Width - 1) * .5f,
                (Level.Height - 1) * .5f - index / Level.Width);
        }

        [Header("Visual Theme")]
        [SerializeField] HubBackdropTheme backdropTheme = HubBackdropTheme.UnderwaterFantasy;

        [Header("Baked Scene References")]
        [SerializeField] Transform bakedWorld;
        [SerializeField] int bakedLayoutRevision;
        [SerializeField] Transform bakedRoom;
        [SerializeField] SpriteRenderer bakedFish;
        [SerializeField] SpriteRenderer[] bakedWater = Array.Empty<SpriteRenderer>();
        [SerializeField] SpriteRenderer[] bakedBoxes = Array.Empty<SpriteRenderer>();
        [SerializeField] SpriteRenderer[] bakedPalaceSeals = Array.Empty<SpriteRenderer>();
        [SerializeField] SpriteRenderer[] bakedMechanisms = Array.Empty<SpriteRenderer>();
        [SerializeField] SpriteRenderer[] bakedGateFrames = Array.Empty<SpriteRenderer>();
        [SerializeField] int[] bakedPortalCells = Array.Empty<int>();
        [SerializeField] BakedValve[] bakedValves = Array.Empty<BakedValve>();
        [SerializeField] SpriteRenderer bakedGuideRing;

        Chamber Room;
        readonly SpriteRenderer[] palaceSeals = new SpriteRenderer[Palaces.Length];
        readonly Button[] targetButtons = new Button[Palaces.Length];
        Camera view;
        Sprite water, crate, fish, pearl, gate, gateDoor, grate, sensor, membrane;
        Sprite[] waterFrames, waterFlowFrames;
        Sprite[][][] waterVariants, waterFlowVariants;
        WaterSurface waterSurface;
        int[] hubWaterMasks;
        bool[] hubWaterIsSpring;
        float[] hubWaterMergeStarts;
        int[] hubWaterMergeAxes;
        bool hubWaterSliding;
        float hubWaterFlowUntil;
        int hubActiveTurn;
        readonly Sprite[] wtWalls = new Sprite[3];
        Sprite wtWallDark, wtFloor0, wtFloor1, wtFloorSpring, wtPillar, wtStairs, wtArchDoor, wtLamp;
        readonly Sprite[][] chapterPortalIdle = new Sprite[5][];
        readonly Sprite[][] chapterPortalCleared = new Sprite[5][];
        Sprite[] tutorialPortalIdle;
        Sprite[] hiddenSeaweedDormantFrames;
        Sprite[] hiddenSeaweedAwakeFrames;
        SpriteRenderer tutorialSeal;
        SpriteRenderer hiddenSeaweed;
        SpriteRenderer hiddenSeaweedGlow;
        float hiddenSeaweedAlphaScale = 1f;
        Sprite softGlowSprite;
        readonly List<SpriteRenderer> spikeRenderers = new List<SpriteRenderer>();
        readonly List<int> spikeCells = new List<int>();
        readonly List<float> spikeNextGlint = new List<float>();
        readonly List<float> spikeGlintUntil = new List<float>();
        readonly List<Coroutine> spikeRoutines = new List<Coroutine>();
        Sprite[] hubRippleFrames;
        Sprite[] hubOrbFrames;
        Sprite[] hubGuideArrowFrames;
        Sprite[] hubGuideRingFrames;
        readonly Sprite[][] fishSwim = new Sprite[4][];
        readonly Sprite[][] fishIdle = new Sprite[4][];
        Sprite[] fishBubbleR, fishBubbleL, fishDozeUp, fishDozeDown;
        float fishAnim, fishIdleAnim, fishOnceClock, fishOnceWait;
        bool fishIsIdle, fishOnceActive;
        FishFacing fishFacing = FishFacing.Right;
        Material fishUnderwaterMaterial;
        SpriteRenderer fishShadowRenderer;
        readonly HubFishRipple[] hubFishRipples = new HubFishRipple[6];
        float fishSubmerge = 1f;
        float fishBounceHeight;
        float hubIdleRippleTimer = 1.4f;
        float hubSwimRippleCooldown;
        Vector2 lastHubFishRippleLocalPos;
        bool hasLastHubFishRipplePos;

        struct HubFishRipple
        {
            public SpriteRenderer Renderer;
            public float Age;
            public float Duration;
            public float StartSize;
            public float EndSize;
            public Color BaseColor;
            public bool Active;
        }

        Transform world;
        [SerializeField, HideInInspector] SpriteRenderer backdrop;
        [SerializeField, HideInInspector] Transform backdropRoot;
        readonly List<Material> seaweedMaterials = new List<Material>();
        SpriteRenderer[] backdropLayers = Array.Empty<SpriteRenderer>();
        float[] backdropParallax = Array.Empty<float>();
        [SerializeField, HideInInspector] Transform generated;
        [SerializeField, HideInInspector] Sprite runtimeSolid;
        Sprite solid;
        AudioSource splashSource;
        InteractionAudio interactionAudio;
        AudioClip[] splashClips;
        int lastSplash = -1;
        Button overviewButton;
        Text title, goal, status, sceneTitle;
        SpriteRenderer guideRing;
        MaskableGraphic tutorialMoveKey;
        MaskableGraphic hubRotateKey;
        MaskableGraphic hubCratePushKey;
        Coroutine rotatePromptRoutine;
        int hubRotateKeyIndex = -1;
        Key hubRotateKeyCode = Key.None;
        float hubRotateKeyFade;
        const float RotatePromptDelaySeconds = 0.8f;
        const float RotatePromptFadeSeconds = 0.25f;
        RectTransform palaceEnterPrompt, palaceLevelPicker;
        MaskableGraphic palaceEnterKey;
        readonly Button[] palaceLevelButtons = new Button[Mathf.Max(Campaign.LevelsPerChapter, GameSession.TutorialCount)];
        readonly Image[] palaceBeadCores = new Image[Mathf.Max(Campaign.LevelsPerChapter, GameSession.TutorialCount)];
        Image palaceBeadActiveGlow, palaceBeadActiveRing;
        Image palacePickerRipple;
        float palacePickerOpenedAt;
        float palaceStepTurnedAt = float.NegativeInfinity;
        const int TutorialPalace = -1;
        const int HiddenPalace = 5;
        const int NoPalace = -2;
        int entryPalace = NoPalace;
        int selectedPalaceStep;
        SpriteRenderer palaceGuideArrow;
        RectTransform edgeGuideRoot;
        Image edgeGuideArrow;
        Text edgeGuideLabel;
        int targetChapter;
        bool spatialGuideActive;
        int worldTurn;
        int unlitPalaceOverride = -1;
        bool fishBouncing;
        bool fishWakingUp;
        bool hasTurnedInHub;
        bool introActive;
        CanvasGroup hudGroup;
        Image upperMatte, lowerMatte;
        float cinematic;
        double keyboardUndoAt = double.PositiveInfinity;
        double nextUndoRepeatAt;
        const double MoveHoldDelay = .18;
        double moveHoldReadyAt = double.PositiveInfinity;
        Move heldMoveDir = (Move)(-1);
        readonly Dictionary<int, float> portalFlashes = new Dictionary<int, float>();
        Coroutine moveRoutine;
        Coroutine rippleRouteRoutine;
        bool busy, dying, respawning, overview;
        Vector2? passageFocus, rotationFocus;
        Vector2 cameraVelocity;
        static bool startMenuAccepted;
        static bool tutorialArrival;
        bool startMenuOpen, startMenuDismissing, startMenuOverview, openingCueActive;
        int startMenuClosedFrame = -1;
        Transform hudCanvas;
        CanvasGroup startMenu;
        CanvasGroup startGameButtonGroup;
        Text titleSubtitle, titlePrompt;
        RectTransform languageButton;
        Image startWaterBaseImage;
        StartTitleWaterView startTitleWater;
        SceneMusic titleMusic;
        PausePanel pausePanel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStartMenu() => startMenuAccepted = tutorialArrival = false;

        internal static void AcceptTutorialArrival() => startMenuAccepted = tutorialArrival = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name == GameSession.HubScene &&
                FindFirstObjectByType<HubGame>() == null)
                new GameObject("WaterTurn Map").AddComponent<HubGame>();
        }

        public static Sprite LoadSolidSprite()
        {
            var asset = Resources.Load<Sprite>("Art/Hub/hub_white");
            if (asset != null) return asset;
            return Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), Vector2.one * .5f, 1);
        }

        void OnEnable()
        {
            if (Room != null) return;
            if (generated != null)
            {
                generated.gameObject.SetActive(false);
                Destroy(generated.gameObject);
            }
            if (backdrop != null)
            {
                backdrop.enabled = false;
                Destroy(backdrop.gameObject);
            }
            if (backdropRoot != null)
            {
                backdropRoot.gameObject.SetActive(false);
                Destroy(backdropRoot.gameObject);
            }
            if (runtimeSolid != null) Destroy(runtimeSolid);
            generated = new GameObject("Tidal cave runtime").transform;
            generated.SetParent(transform, false);

            int returned = GameSession.ReturnLevel;
            int lastCompleted = GameSession.LastCompletedLevel;
            int returnedChapter = GameSession.ConsumeReturnChapter();
            GameSession.ReturnLevel = -1;
            GameSession.LastCompletedLevel = -1;
            int firstUncleared = FirstUnclearedChapter();
            if (firstUncleared >= 0)
            {
                targetChapter = firstUncleared;
                spatialGuideActive = true;
            }
            else
            {
                targetChapter = returnedChapter >= 0 ? Mathf.Clamp(returnedChapter, 0, Palaces.Length - 1) : 0;
                spatialGuideActive = false;
            }

            LoadArt(null);
            LoadSplashAudio();
            interactionAudio = new InteractionAudio(gameObject, splashSource);
            BuildWorld();
            BuildTutorialPorch(Room);
            BuildHiddenSeaweed(Room);
            if (tutorialArrival)
            {
                var start = Room.State;
                int rider = Array.IndexOf(start.Water, TutorialWaterCell);
                if (rider >= 0)
                {
                    Room.State = new Position(start.Water, rider, start.Boxes, start.Turn,
                        start.Gate, start.Pearl, plateGate: start.PlateGate);
                    DrawState(Room, Room.State);
                }
            }
            else if (returned >= Campaign.VisibleLevels && GameSession.HiddenUnlocked)
            {
                var start = Room.State;
                int rider = Array.IndexOf(start.Water, HiddenCell);
                if (rider >= 0)
                {
                    Room.State = new Position(start.Water, rider, start.Boxes, start.Turn,
                        start.Gate, start.Pearl, plateGate: start.PlateGate);
                    DrawState(Room, Room.State);
                }
            }
            else if (returned >= 0 && returned < Campaign.VisibleLevels)
            {
                int ch = Campaign.Chapter(returned);
                if (ch >= 0 && ch < Palaces.Length)
                {
                    var start = Room.State;
                    // 第 2 章门前停靠格 (8,14) 位于时效石闸 D(8,13) 内侧；从第 2 章返回时
                    // 放到闸门外侧相邻的主静水格 (9,11)，避免去其他章节途中被石闸阻挡或杀死。
                    int spawnCell = ch == 1 ? 11 * Room.Level.Width + 9 : PalaceDoorstepCell(ch);
                    int rider = Array.IndexOf(start.Water, spawnCell);
                    if (rider >= 0)
                    {
                        Room.State = new Position(start.Water, rider, start.Boxes, start.Turn,
                            start.Gate, start.Pearl, plateGate: start.PlateGate);
                        DrawState(Room, Room.State);
                    }
                }
            }
            waterSurface = new WaterSurface(Room.Level, 1f, "Art/Water/WaterSprite", Room.Level.SpringCount > 8);
            waterSurface.UpdateTransform(Room.Root);
            foreach (var drop in Room.Water) drop.sharedMaterial = waterSurface.Material;
            SetupHubFishUnderwaterVisuals();
            BuildHud();
            SelectTarget(targetChapter, userInitiated: false);
            RefreshGuideBeacon();

            bool chapterJustCleared = lastCompleted >= 0 && lastCompleted < Campaign.VisibleLevels &&
                (lastCompleted + 1) % Campaign.LevelsPerChapter == 0;
            int clearedChapter = chapterJustCleared ? Campaign.Chapter(lastCompleted) : -1;
            bool showTitle = clearedChapter < 0 && returned < 0 && returnedChapter < 0 && !startMenuAccepted;
            if (!showTitle) PlayHubMusic();

            if (clearedChapter >= 0 && clearedChapter < Palaces.Length)
            {
                StartCoroutine(ChapterClearCutsceneRoutine(clearedChapter));
            }
            else if (returned >= 0)
            {
                FocusCamera(CameraTarget());
                if (returned >= Campaign.VisibleLevels)
                {
                    if (lastCompleted >= Campaign.VisibleLevels)
                    {
                        StartCoroutine(HiddenClearFinaleRoutine());
                    }
                    else
                    {
                        LocalizedLabel.Set(status, GameSession.HiddenCleared
                            ? "静水仍在中央微微发亮。"
                            : "已从隐藏关返回潮汐大厅。");
                    }
                }
                else
                {
                    int ch = Campaign.Chapter(returned);
                    if (ch >= 0 && ch < Palaces.Length)
                        LocalizedLabel.Set(status, GameSession.IsChapterCleared(ch)
                            ? $"已通关第 {ch + 1} 章。可继续旋转大厅探索其余宫殿。"
                            : $"已从第 {ch + 1} 章返回潮汐大厅。");
                }
            }
            else if (showTitle)
            {
                BuildStartMenu();
            }
            else
            {
                FocusCamera(CameraTarget());
                if (tutorialArrival)
                {
                    tutorialArrival = false;
                    RefreshGuideBeacon();
                    if (GameSession.NeedsTutorialReturnCue)
                    {
                        GameSession.MarkTutorialReturnCueSeen();
                        StartCoroutine(ShowTutorialReturnSubtitle());
                    }
                }
            }
        }

        void LoadArt(Sprite overrideWhite)
        {
            solid = overrideWhite != null ? overrideWhite : LoadSolidSprite();
            if (overrideWhite == null && solid != Resources.Load<Sprite>("Art/Hub/hub_white"))
                runtimeSolid = solid;
            water = ForgeBoard.BrushSprite('~');
            var waterIdle = new List<Sprite>();
            for (int i = 0; i < 8; i++)
            {
                var frame = Resources.Load<Sprite>("Art/Water/water_" + i);
                if (frame != null) waterIdle.Add(frame);
            }
            waterFrames = waterIdle.ToArray();
            var waterFlow = new List<Sprite>();
            for (int i = 0; i < 4; i++)
            {
                var frame = Resources.Load<Sprite>("Art/Water/water_flow_" + i);
                if (frame != null) waterFlow.Add(frame);
            }
            waterFlowFrames = waterFlow.ToArray();
            waterVariants = WaterGame.BuildWaterVariantSet(waterFrames, rotateSource: true);
            waterFlowVariants = WaterGame.BuildWaterVariantSet(waterFlowFrames, rotateSource: true);
            crate = ForgeBoard.BrushSprite('B');
            fish = ForgeBoard.BrushSprite('P');
            gate = Resources.Load<Sprite>("Art/Ground/sensor_gate_frame");
            sensor = Resources.Load<Sprite>("Art/Ground/timed_sensor_button");
            pearl = Resources.Load<Sprite>("Art/Ground/pearl_pixel");
            membrane = Resources.Load<Sprite>("Art/Ground/membrane_bridge");
            foreach (var sprite in Resources.LoadAll<Sprite>(DungeonSkinPreview.AtlasPath))
            {
                if (sprite.name == "T17_17") gateDoor = sprite;
                else if (sprite.name == "T19_7") grate = sprite;
            }
            wtWalls[0] = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_wall_0");
            wtWalls[1] = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_wall_1");
            wtWalls[2] = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_wall_2");
            wtWallDark = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_wall_dark");
            wtFloor0 = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_floor_0");
            wtFloor1 = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_floor_1");
            wtFloorSpring = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_floor_spring");
            wtPillar = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_pillar");
            wtStairs = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_stairs");
            wtArchDoor = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_arch_door");
            wtLamp = Resources.Load<Sprite>(WaterTempleSlicedFolder + "/wt_lamp");
            for (int i = 0; i < ChapterPortalFolders.Length; i++)
            {
                chapterPortalIdle[i] = LoadSortedSprites(ChapterPortalFolders[i] + "/idle");
                chapterPortalCleared[i] = LoadSortedSprites(ChapterPortalFolders[i] + "/cleared");
            }
            tutorialPortalIdle = LoadSortedSprites("Art/Hub/Portal/PearlPortal");
            hiddenSeaweedDormantFrames = LoadSortedSprites("Art/Hub/HiddenSeaweed/dormant");
            hiddenSeaweedAwakeFrames = LoadSortedSprites("Art/Hub/HiddenSeaweed/awake");
            hubRippleFrames = LoadSortedSprites(HubRippleFxFolder);
            hubOrbFrames = LoadSortedSprites(HubOrbFxFolder);
            hubGuideArrowFrames = LoadSortedSprites(HubGuideArrowFolder);
            hubGuideRingFrames = LoadSortedSprites(HubGuideRingFolder);
            for (int i = 0; i < 4; i++)
            {
                var facing = (FishFacing)i;
                fishSwim[i] = FishArt.Swim(facing);
                fishIdle[i] = FishArt.Idle(facing);
            }
            fishBubbleR = FishArt.Bubble(FishFacing.Right);
            fishBubbleL = FishArt.Bubble(FishFacing.Left);
            fishDozeUp = FishArt.Doze(FishFacing.Up);
            fishDozeDown = FishArt.Doze(FishFacing.Down);
            FishArt.Death();
            FishArt.Bounce();
            FishArt.WakeUp();
        }

        static Sprite[] LoadSortedSprites(string folder)
        {
            var sprites = Resources.LoadAll<Sprite>(folder);
            if (sprites == null || sprites.Length == 0) return null;
            Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
            return sprites;
        }

        Sprite[] PortalFramesFor(int chapter, bool cleared)
        {
            int idx = Mathf.Clamp(chapter, 0, ChapterPortalFolders.Length - 1);
            if (cleared && chapterPortalCleared[idx] != null && chapterPortalCleared[idx].Length > 0)
                return chapterPortalCleared[idx];
            if (chapterPortalIdle[idx] != null && chapterPortalIdle[idx].Length > 0)
                return chapterPortalIdle[idx];
            return chapterPortalIdle[0];
        }

        void LoadSplashAudio()
        {
            var clips = new List<AudioClip>();
            for (int i = 1; i <= 2; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/splash" + i);
                if (clip != null) clips.Add(clip);
            }
            if (clips.Count == 0) return;
            splashClips = clips.ToArray();
            splashSource = gameObject.AddComponent<AudioSource>();
            splashSource.playOnAwake = false;
            splashSource.loop = false;
            splashSource.spatialBlend = 0f;
            splashSource.volume = 1f;
        }

        void PlaySplash(bool stopPrevious = true)
        {
            if (splashSource == null || splashClips == null || splashClips.Length == 0) return;
            int pick = splashClips.Length == 1
                ? 0
                : (lastSplash + 1 + UnityEngine.Random.Range(0, splashClips.Length - 1)) % splashClips.Length;
            lastSplash = pick;
            if (stopPrevious)
            {
                splashSource.Stop();
                splashSource.pitch = UnityEngine.Random.Range(.94f, 1.06f);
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

        void OnDestroy()
        {
            mobileControls?.Dispose();
            waterSurface?.Destroy();
            if (fishUnderwaterMaterial != null)
            {
                Destroy(fishUnderwaterMaterial);
                fishUnderwaterMaterial = null;
            }
            if (backdrop != null) Destroy(backdrop.gameObject);
            if (backdropRoot != null) Destroy(backdropRoot.gameObject);
            foreach (var material in seaweedMaterials) Destroy(material);
            if (runtimeSolid != null) Destroy(runtimeSolid);
        }

        void AddSeaweedCurrent(SpriteRenderer layer, Shader shader, Vector4 plantColumns, Vector4 current)
        {
            if (shader == null || !shader.isSupported) return;
            var material = new Material(shader);
            material.SetVector("_PlantColumns", plantColumns);
            material.SetVector("_Current", current);
            layer.sharedMaterial = material;
            seaweedMaterials.Add(material);
        }

        void BuildBackdrop()
        {
            var layers = new List<SpriteRenderer>();
            var parallax = new List<float>();

            if (backdropTheme == HubBackdropTheme.UnderwaterFantasy)
            {
                var far = Resources.Load<Sprite>(UnderwaterFantasyFolder + "/far");
                var sand = Resources.Load<Sprite>(UnderwaterFantasyFolder + "/sand");
                var fg1 = Resources.Load<Sprite>(UnderwaterFantasyFolder + "/foreground-1");
                var fg2 = Resources.Load<Sprite>(UnderwaterFantasyFolder + "/foreground-2");
                if (far != null || sand != null || fg1 != null || fg2 != null)
                {
                    var seaweedShader = Resources.Load<Shader>("Art/Hub/SeaweedCurrent");
                    backdropRoot = new GameObject("Underwater Backdrop").transform;
                    backdropRoot.SetParent(view.transform, false);
                    backdropRoot.localPosition = new Vector3(0, 0, 24);
                    if (far != null)
                    {
                        layers.Add(SpriteAt(backdropRoot, "Far", far, Vector2.zero, 1, new Color32(142, 186, 198, 255), -100));
                        parallax.Add(0.03f);
                    }
                    if (sand != null)
                    {
                        layers.Add(SpriteAt(backdropRoot, "Sand", sand, Vector2.zero, 1, new Color32(124, 166, 178, 225), -99));
                        parallax.Add(0.06f);
                    }
                    if (fg1 != null)
                    {
                        var layer = SpriteAt(backdropRoot, "Foreground1", fg1, Vector2.zero, 1, new Color32(92, 134, 148, 175), -98);
                        AddSeaweedCurrent(layer, seaweedShader,
                            new Vector4(.07f, .26f, .67f, .87f), new Vector4(.18f, 2.4f, 1.15f, .2f));
                        layers.Add(layer);
                        parallax.Add(0.10f);
                    }
                    if (fg2 != null)
                    {
                        var layer = SpriteAt(backdropRoot, "Foreground2", fg2, Vector2.zero, 1, new Color32(66, 106, 122, 145), -97);
                        AddSeaweedCurrent(layer, seaweedShader,
                            new Vector4(.28f, .38f, 0f, 0f), new Vector4(.19f, 3.2f, 1.32f, 1.7f));
                        layers.Add(layer);
                        parallax.Add(0.14f);
                    }
                    backdropLayers = layers.ToArray();
                    backdropParallax = parallax.ToArray();
                    return;
                }
            }
            else
            {
                string file = backdropTheme == HubBackdropTheme.TheDrowned_Descent ? "01_the_descent"
                    : backdropTheme == HubBackdropTheme.TheDrowned_Tower ? "02_the_tower"
                    : backdropTheme == HubBackdropTheme.TheDrowned_CarillonField ? "03_the_carillon_field"
                    : "04_the_silence";
                var drowned = Resources.Load<Sprite>(TheDrownedFolder + "/" + file);
                if (drowned != null)
                {
                    backdropRoot = new GameObject("TheDrowned Backdrop").transform;
                    backdropRoot.SetParent(view.transform, false);
                    backdropRoot.localPosition = new Vector3(0, 0, 24);
                    layers.Add(SpriteAt(backdropRoot, file, drowned, Vector2.zero, 1, new Color32(170, 200, 212, 255), -100));
                    parallax.Add(0.04f);
                    backdropLayers = layers.ToArray();
                    backdropParallax = parallax.ToArray();
                    return;
                }
            }

            backdropLayers = Array.Empty<SpriteRenderer>();
            backdropParallax = Array.Empty<float>();
            Sprite bg = Resources.Load<Sprite>("Art/Background/bg_board");
            if (bg != null) backdrop = SpriteAt(view.transform, "Cave backdrop", bg, Vector2.zero, 1,
                new Color32(84, 112, 123, 255), -98);
        }

        void BuildWorld()
        {
            view = Camera.main;
            if (view == null) view = new GameObject("Map Camera").AddComponent<Camera>();
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Ink;
            view.transform.rotation = Quaternion.identity;
            BuildBackdrop();

            var level = new Level("潮汐大厅", "旋转大厅并顺水游向五座宫殿入口。",
                CurrentHubMapRows(GameSession.HiddenUnlocked, IsHubFlooded), allowNoExit: IsHubFlooded);
            if (HasValidBakedScene(level))
            {
                bakedWorld.gameObject.SetActive(true);
                world = bakedWorld;
                world.localPosition = Vector3.zero;
                world.localRotation = Quaternion.identity;
                Room = new Chamber(level, bakedRoom, bakedWater, bakedBoxes, bakedMechanisms, bakedGateFrames, bakedFish);
                Room.Initial = Room.State;
                Room.PortalCells.AddRange(bakedPortalCells);
                foreach (var drop in bakedWater) drop.sortingOrder = WaterSortingOrder;
                foreach (var box in bakedBoxes) box.sortingOrder = CrateSortingOrder;
                bakedFish.sortingOrder = FishSortingOrder;
                if (bakedValves != null)
                    foreach (var v in bakedValves)
                        Room.ValveArrows.Add((v.arrow, v.baseDir));
                for (int i = 0; i < Palaces.Length && i < bakedPalaceSeals.Length; i++)
                {
                    palaceSeals[i] = bakedPalaceSeals[i];
                    RefreshBakedPalace(i, palaceSeals[i]);
                }
                guideRing = bakedGuideRing;
                DrawState(Room, Room.State);
                InitHubSpikes(Room);
                BuildSpringMarkers(Room);
                return;
            }

            if (bakedWorld != null) bakedWorld.gameObject.SetActive(false);
            world = new GameObject("Rotating palace map").transform;
            world.SetParent(generated, false);
            Room = BuildBoardHierarchy(world, level, false);
            InitHubSpikes(Room);
            BuildSpringMarkers(Room);
        }

        bool HasValidBakedScene(Level level)
        {
            return bakedLayoutRevision == HubLayoutRevision &&
                   bakedWorld != null && bakedRoom != null && bakedFish != null &&
                   bakedWater != null && bakedWater.Length == level.Start.Water.Length &&
                   bakedBoxes != null && bakedBoxes.Length == level.Start.Boxes.Length &&
                   bakedMechanisms != null && bakedMechanisms.Length == level.Tiles.Length &&
                   bakedGateFrames != null && bakedGateFrames.Length == level.Tiles.Length &&
                   bakedPalaceSeals != null && bakedPalaceSeals.Length == Palaces.Length;
        }

        void RefreshBakedPalace(int chapter, SpriteRenderer seal)
        {
            if (seal == null) return;
            bool cleared = GameSession.IsChapterCleared(chapter);
            var frames = PortalFramesFor(chapter, cleared);
            bool hasFrames = frames != null && frames.Length > 0;
            Color sealColor = hasFrames
                ? Color.white
                : (cleared ? new Color32(255, 224, 138, 255) : Aqua);
            seal.color = sealColor;
            seal.sortingOrder = WaterSortingOrder + 2;
            if (hasFrames)
            {
                seal.sprite = frames[(chapter * 2) % frames.Length];
                Size(seal, PalaceSealSize);
            }
            var facade = seal.transform.parent;
            if (facade == null) return;
            foreach (var tm in facade.GetComponentsInChildren<TextMesh>(true))
            {
                if (tm.gameObject.name.StartsWith("0"))
                {
                    tm.text = (chapter + 1).ToString("00") + (cleared ? " ✓" : "");
                    tm.color = cleared ? new Color32(255, 224, 138, 255) : new Color32(166, 255, 244, 255);
                    tm.characterSize = .135f;
                    tm.transform.localPosition = new Vector3(0, .96f, 0);
                    var mr = tm.GetComponent<MeshRenderer>();
                    if (mr != null) mr.sortingOrder = FishSortingOrder + 1;
                    tm.gameObject.SetActive(true);
                }
                else
                {
                    tm.gameObject.SetActive(false);
                }
            }
        }

#if UNITY_EDITOR
        public void BakeHierarchyInEditor(Sprite whiteSprite)
        {
            var old = transform.Find("HubWorld");
            if (old != null) DestroyImmediate(old.gameObject);

            LoadArt(whiteSprite);
            var hubRoot = new GameObject("HubWorld").transform;
            hubRoot.SetParent(transform, false);
            var level = new Level("潮汐大厅", "旋转大厅并顺水游向五座宫殿入口。", HubMapRows);
            var built = BuildBoardHierarchy(hubRoot, level, true);

            bakedWorld = hubRoot;
            bakedLayoutRevision = HubLayoutRevision;
            bakedRoom = built.Root;
            bakedFish = built.Fish;
            bakedWater = built.Water;
            bakedBoxes = built.Boxes;
            bakedPalaceSeals = (SpriteRenderer[])palaceSeals.Clone();
            bakedMechanisms = built.Mechanisms;
            bakedGateFrames = built.GateFrames;
            bakedPortalCells = built.PortalCells.ToArray();
            bakedValves = new BakedValve[built.ValveArrows.Count];
            for (int i = 0; i < built.ValveArrows.Count; i++)
                bakedValves[i] = new BakedValve
                {
                    arrow = built.ValveArrows[i].Arrow,
                    baseDir = built.ValveArrows[i].BaseDir
                };
            bakedGuideRing = guideRing;
        }
#endif

        Chamber BuildBoardHierarchy(Transform worldRoot, Level level, bool baking)
        {
            var root = new GameObject("Board").transform;
            root.SetParent(worldRoot, false);
            root.localPosition = Vector2.zero;

            var terrainRoot = new GameObject("Terrain").transform;
            terrainRoot.SetParent(root, false);
            var mechRoot = new GameObject("Mechanisms").transform;
            mechRoot.SetParent(root, false);
            var palaceRoot = new GameObject("Palaces").transform;
            palaceRoot.SetParent(root, false);
            var dynamicRoot = new GameObject("Dynamic").transform;
            dynamicRoot.SetParent(root, false);
            var guideRoot = new GameObject("Guide").transform;
            guideRoot.SetParent(root, false);

            var mechanisms = new SpriteRenderer[level.Tiles.Length];
            var gateFrames = new SpriteRenderer[level.Tiles.Length];
            var drops = new SpriteRenderer[level.Start.Water.Length];
            var boxes = new SpriteRenderer[level.Start.Boxes.Length];
            var fishSprite = fishSwim[0] != null && fishSwim[0].Length > 0 ? fishSwim[0][0] : fish;
            var room = new Chamber(level, root, drops, boxes, mechanisms, gateFrames,
                SpriteAt(dynamicRoot, "Fish", fishSprite, Vector2.zero, .83f, Paper, FishSortingOrder));
            room.Initial = room.State;

            string[] rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++)
                rows[y] = level.Tiles.Substring(y * level.Width, level.Width);

            // Close the skyline above 05. Outside the board is already blocked by puzzle bounds.
            for (int x = 8; x <= 10; x++)
            {
                var roof = ResolveTileSprite(rows, '#', x, 0, out Color stone);
                SpriteAt(terrainRoot, $"NorthRoof_{x}", roof, room.Cell(x) + Vector2.up, 1.015f, stone, 0);
            }

            for (int i = 0; i < level.Tiles.Length; i++)
            {
                char type = level.Tiles[i];
                Vector2 at = room.Cell(i);
                int x = i % level.Width, y = i / level.Width;
                if (x == 8 && y >= 3 && y <= 5) continue;
                bool northCornerStone = x == 8 && y == 2;
                if (type == '#' && !northCornerStone && !HasOpenNeighbor(rows, x, y))
                    continue;
                Sprite ground = ResolveTileSprite(rows, type, x, y, out Color stone);
                SpriteAt(terrainRoot, $"Tile_{x}_{y}", ground, at, 1.015f, stone, 0);

                switch (type)
                {
                    case '1':
                    case '2':
                    case '3':
                    case '4':
                        string portalLabel = i > level.Portal[i] ? "1" : "2";
                        mechanisms[i] = SpriteAt(mechRoot, "Portal " + portalLabel, WaterGame.PortalSprite, at, .9f, Color.white, 5);
                        room.PortalCells.Add(i);
                        Mark(mechRoot, at + new Vector2(0, .36f), portalLabel, Aqua, 6);
                        break;
                    case 'D':
                    case 'H':
                        Color frameTint = type == 'H' ? Bronze : new Color(1f, .757f, .486f, 1f);
                        mechanisms[i] = SpriteAt(mechRoot, "Gate " + type, gateDoor != null ? gateDoor : gate,
                            at, .82f, Paper, WaterSortingOrder + 1);
                        gateFrames[i] = SpriteAt(mechRoot, "GateFrame " + type, gate, at, .98f, frameTint, WaterSortingOrder + 2);
                        break;
                    case 's':
                        mechanisms[i] = SpriteAt(mechRoot, "TimedSensor", sensor, at, .76f, Warning, 2);
                        break;
                    case 'X':
                        if (WaterGame.PressurePlateArt.Released != null)
                        {
                            mechanisms[i] = SpriteAt(mechRoot, "Plate", WaterGame.PressurePlateArt.Released,
                                at, .76f, Color.white, 2);
                        }
                        else
                        {
                            mechanisms[i] = SpriteAt(mechRoot, "Plate", solid, at, .76f, new Color32(134, 152, 166, 255), 2);
                            SpriteAt(mechanisms[i].transform, "Inset", solid, Vector2.zero, .72f,
                                new Color32(24, 38, 48, 255), 2);
                            Mark(mechRoot, at, "X", Paper, 4);
                        }
                        break;
                    case 'r':
                        if (WaterGame.ReverseButtonArt.Released != null)
                        {
                            mechanisms[i] = SpriteAt(mechRoot, "Reverse", WaterGame.ReverseButtonArt.Released,
                                at, .78f, Color.white, 5);
                        }
                        else
                        {
                            mechanisms[i] = SpriteAt(mechRoot, "Reverse", sensor, at, .74f,
                                new Color32(236, 116, 92, 255), 5);
                            Mark(mechRoot, at, "⇄", Paper, 6);
                        }
                        break;
                    case 'M':
                        var bridge = SpriteAt(mechRoot, "Membrane", membrane, at, .92f, Paper, 4);
                        bridge.transform.localRotation = Quaternion.Euler(0, 0, 90);
                        break;
                    case 'o':
                        SpriteAt(terrainRoot, "SpringRing", solid, at, .88f, new Color32(142, 240, 232, 110), 1);
                        break;
                    case 'G':
                        if (grate != null) mechanisms[i] = SpriteAt(mechRoot, "Grate", grate, at, .96f, Paper, 4);
                        else Mark(mechRoot, at, "▲▲", Warning, 5);
                        break;
                    case '^':
                    case '>':
                    case 'v':
                    case '<':
                        int dir = type == '^' ? 0 : type == '>' ? 1 : type == 'v' ? 2 : 3;
                        var socket = SpriteAt(mechRoot, "ValveSocket", solid, at,
                            WaterGame.ValveArt.SocketSize, WaterGame.ValveArt.SocketColor, 5);
                        var arrowGo = new GameObject("Arrow");
                        arrowGo.transform.SetParent(socket.transform, false);
                        arrowGo.transform.localRotation = Quaternion.Euler(0, 0,
                            dir == 0 ? 0 : dir == 1 ? -90 : dir == 2 ? 180 : 90);
                        BuildValveArrow(arrowGo.transform, solid);
                        room.ValveArrows.Add((arrowGo.transform, dir));
                        break;
                }
            }

            for (int i = 0; i < drops.Length; i++)
            {
                bool isSpring = Level.IsSpringTile(level.Tiles[level.Start.Water[i]]);
                drops[i] = SpriteAt(dynamicRoot, isSpring ? $"SpringWater_{i}" : $"Water_{i}", water, Vector2.zero,
                    1f, isSpring ? new Color32(118, 224, 218, 220) : Color.white, WaterSortingOrder);
            }
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = SpriteAt(dynamicRoot, $"Crate_{i}", crate, Vector2.zero, .84f, Color.white, CrateSortingOrder);

            for (int i = 0; i < Palaces.Length; i++)
            {
                var p = Palaces[i];
                int cell = p.Y * level.Width + p.X;
                palaceSeals[i] = BuildPalaceGate(palaceRoot, i, room.Cell(cell), !baking);
            }

            Sprite beaconSprite = pearl != null ? pearl : solid;
            guideRing = SpriteAt(guideRoot, "GuideBeacon", beaconSprite, room.Cell(8 * level.Width + 6),
                .92f, new Color(Aqua.r, Aqua.g, Aqua.b, .75f), 4);
            if (baking) guideRing.gameObject.SetActive(false);

            DrawState(room, room.State);
            return room;
        }

        Sprite ResolveTileSprite(string[] rows, char type, int x, int y, out Color tint)
        {
            if (type == '#')
            {
                if (wtWalls[0] != null)
                {
                    int idx = (x * 3 + y * 5) % wtWalls.Length;
                    Sprite chosen = wtWalls[idx] != null ? wtWalls[idx] : wtWalls[0];
                    tint = new Color32(238, 246, 252, 255);
                    return chosen;
                }
                tint = new Color32(84, 117, 119, 255);
                return ForgeTerrain.Wall(rows, x, y);
            }

            bool originalSpring = y >= 0 && y < HubMapRows.Length && x >= 0 && x < HubMapRows[y].Length &&
                Level.IsSpringTile(HubMapRows[y][x]);
            if (originalSpring)
            {
                if (wtFloorSpring != null)
                {
                    tint = new Color32(226, 250, 255, 255);
                    return wtFloorSpring;
                }
                tint = new Color32(72, 132, 134, 255);
                return ForgeTerrain.Floor;
            }

            if (wtFloor0 != null)
            {
                bool alt = ((x + y) & 3) == 0 && wtFloor1 != null;
                tint = new Color32(188, 208, 224, 255);
                return alt ? wtFloor1 : wtFloor0;
            }

            tint = CaveFloor;
            return ForgeTerrain.Floor;
        }

        static bool HasOpenNeighbor(string[] rows, int x, int y)
        {
            int h = rows.Length, w = rows[0].Length;
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && nx < w && ny >= 0 && ny < h && rows[ny][nx] != '#')
                    return true;
            }
            return false;
        }

        void BuildTutorialPorch(Chamber room)
        {
            if (room.Root.Find("Palace_00_Porch") != null) return;
            var porch = new GameObject("Palace_00_Porch").transform;
            porch.SetParent(room.Root, false);
            porch.localPosition = room.Cell(TutorialWaterCell);
            var pearlLight = new Color32(219, 233, 240, 255);
            var slab = wtStairs != null ? wtStairs : (wtFloor0 != null ? wtFloor0 : ForgeTerrain.Floor);
            GateStone(porch, "Threshold", slab, new Vector2(0, -.45f), new Vector2(.94f, .27f), Color.white, 2);
            if (tutorialPortalIdle == null && wtArchDoor != null)
                GateStone(porch, "Stone Arch", wtArchDoor, new Vector2(0, .03f), new Vector2(1.05f, 1.44f),
                    new Color32(188, 203, 212, 255), WaterSortingOrder + 2);
            var seal = tutorialPortalIdle?[0] ?? WaterGame.PortalSprite;
            tutorialSeal = SpriteAt(porch, "Tutorial Seal", seal, new Vector2(0, .06f), PalaceSealSize,
                Color.white, WaterSortingOrder + 2);
            Mark(porch, new Vector2(0, .96f), "00", pearlLight, FishSortingOrder + 1, .135f);
        }

        void BuildHiddenSeaweed(Chamber room)
        {
            if (room.Root.Find("Hidden_Golden_Seaweed") != null) return;
            bool unlocked = GameSession.HiddenUnlocked;
            var shrine = new GameObject("Hidden_Golden_Seaweed").transform;
            shrine.SetParent(room.Root, false);
            shrine.localPosition = room.Cell(HiddenCell);

            var customFrames = unlocked ? hiddenSeaweedAwakeFrames : hiddenSeaweedDormantFrames;
            bool hasCustomArt = customFrames != null && customFrames.Length > 0;
            var frames = hasCustomArt ? customFrames : (PortalFramesFor(0, unlocked) ?? PortalFramesFor(0, false));
            Sprite seaweedSprite = frames != null && frames.Length > 0 ? frames[0] : WaterGame.PortalSprite;
            Color tint = hasCustomArt
                ? (unlocked ? Color.white : new Color32(230, 224, 210, 215))
                : (unlocked ? new Color32(255, 224, 132, 255) : new Color32(138, 128, 102, 178));
            float size = hasCustomArt
                ? (unlocked ? 1.18f : .96f)
                : (unlocked ? 1.42f : 1.12f);
            int order = FishSortingOrder + 1;
            hiddenSeaweed = SpriteAt(shrine, "Golden Seaweed", seaweedSprite, new Vector2(0, .04f), size, tint, order);
            hiddenSeaweedAlphaScale = 1f;

            if (unlocked)
            {
                Sprite glowSprite = hubGuideRingFrames != null && hubGuideRingFrames.Length > 0
                    ? hubGuideRingFrames[0]
                    : (hubOrbFrames != null && hubOrbFrames.Length > 0 ? hubOrbFrames[0] : solid);
                hiddenSeaweedGlow = SpriteAt(shrine, "Golden Seaweed Glow", glowSprite, Vector2.zero, 1.32f,
                    new Color32(255, 218, 120, 120), WaterSortingOrder + 1);
            }
            else
            {
                hiddenSeaweedGlow = null;
            }
        }

        SpriteRenderer BuildPalaceGate(Transform parent, int chapter, Vector2 at, bool checkCleared)
        {
            var facade = new GameObject($"Palace_{chapter + 1:00}_{Palaces[chapter].ShortName}").transform;
            facade.SetParent(parent, false);
            facade.localPosition = at;
            facade.localScale = Vector3.one;
            Color stone = PalaceStone[chapter];
            Color templeTint = Color.Lerp(Color.white, stone, .22f);
            Color pillarTint = Color.Lerp(new Color32(220, 234, 246, 255), stone, .25f);
            bool cleared = checkCleared && GameSession.IsChapterCleared(chapter);
            var frames = PortalFramesFor(chapter, cleared);
            bool hasTide = frames != null && frames.Length > 0;
            Color sealColor = hasTide
                ? Color.white
                : (cleared ? new Color32(255, 224, 138, 255) : Aqua);
            Color tagColor = cleared ? new Color32(255, 224, 138, 255) : Aqua;

            Sprite bridgeSprite = wtStairs != null ? wtStairs : (wtFloor0 != null ? wtFloor0 : ForgeTerrain.Floor);
            GateStone(facade, "Temple stairs", bridgeSprite, new Vector2(0, -.56f), new Vector2(.92f, .44f), pillarTint, WaterSortingOrder + 1);

            if (!hasTide && wtArchDoor != null)
            {
                // Fallback: Water Temple arched stone doorway + carved side pillars & lamps
                GateStone(facade, "Temple arch", wtArchDoor, new Vector2(0, .14f), new Vector2(1.06f, 1.48f), templeTint, WaterSortingOrder + 2);
                Sprite pillarSprite = wtPillar != null ? wtPillar : (wtWalls[0] != null ? wtWalls[0] : ForgeTerrain.WallPreview);
                Sprite lampSprite = wtLamp != null ? wtLamp : pearl;
                for (int side = -1; side <= 1; side += 2)
                {
                    GateStone(facade, side < 0 ? "Left pillar" : "Right pillar", pillarSprite,
                        new Vector2(side * .64f, .04f), new Vector2(.34f, 1.04f), pillarTint, WaterSortingOrder + 2);
                    GateStone(facade, side < 0 ? "Left lamp" : "Right lamp", lampSprite,
                        new Vector2(side * .64f, -.36f), new Vector2(.38f, .38f),
                        Color.Lerp(Color.white, tagColor, .45f), WaterSortingOrder + 2);
                }
            }
            else if (!hasTide)
            {
                Color shadow = Color.Lerp(stone, Ink, .68f);
                Sprite block = wtWalls[0] != null ? wtWalls[0] : ForgeTerrain.WallPreview;
                GateStone(facade, "Recess", solid, new Vector2(0, -.04f), new Vector2(.84f, .96f), Ink, WaterSortingOrder + 1);
                GateStone(facade, "Weathered lintel", block, new Vector2(0, .54f), new Vector2(1.42f, .26f), stone, WaterSortingOrder + 2);
                for (int side = -1; side <= 1; side += 2)
                    GateStone(facade, "Stone column", block, new Vector2(side * .54f, -.04f), new Vector2(.30f, .88f), shadow, WaterSortingOrder + 2);
            }

            Sprite sealSprite = hasTide ? frames[(chapter * 2) % frames.Length] : WaterGame.PortalSprite;
            var seal = SpriteAt(facade, "Tidal seal", sealSprite,
                new Vector2(0, hasTide ? .06f : .02f), hasTide ? PalaceSealSize : .56f, sealColor, WaterSortingOrder + 2);
            string tag = (chapter + 1).ToString("00") + (cleared ? " ✓" : "");
            Color numberColor = cleared ? new Color32(255, 224, 138, 255) : new Color32(166, 255, 244, 255);
            Mark(facade, new Vector2(0, .96f), tag, numberColor, FishSortingOrder + 1, .135f);
            return seal;
        }

        void BuildSpringMarkers(Chamber room)
        {
            foreach (var renderer in room.Root.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.name == "SpringRing") renderer.enabled = false;
            if (IsHubFlooded) return;
            int width = room.Level.Width;
            int height = room.Level.Height;
            var canalRim = new Color32(108, 218, 206, 175);
            int[] dx = { 0, 0, -1, 1 };
            int[] dy = { -1, 1, 0, 0 };
            for (int cell = 0; cell < room.Level.Tiles.Length; cell++)
            {
                if (!Level.IsSpringTile(room.Level.Tiles[cell])) continue;
                if (cell == TutorialWaterCell || cell == HiddenCell) continue;
                Vector2 center = room.Cell(cell);

                // 静水渠道外沿镶边：仅在不与相邻静水接壤的边绘制石渠边线，与可滑动的普通活水形成清晰视觉区分
                int x = cell % width;
                int y = cell / width;
                for (int side = 0; side < 4; side++)
                {
                    int nx = x + dx[side];
                    int ny = y + dy[side];
                    if (nx >= 0 && nx < width && ny >= 0 && ny < height &&
                        Level.IsSpringTile(room.Level.Tiles[ny * width + nx]))
                        continue;
                    bool horizontal = side < 2;
                    Vector2 offset = horizontal ? new Vector2(0, (side == 0 ? 1 : -1) * .455f)
                        : new Vector2((side == 2 ? -1 : 1) * .455f, 0);
                    GateStone(room.Root, "Canal Rim", solid, center + offset,
                        horizontal ? new Vector2(.94f, .07f) : new Vector2(.07f, .94f), canalRim, WaterSortingOrder + 1);
                }
            }
        }
        void BuildValveArrow(Transform arrow, Sprite sprite)
        {
            // The socket sprite is scaled to tile size. Keep its arrow dimensions in tile units.
            float socketScale = arrow.parent.localScale.x;
            arrow.localScale = new Vector3(1f / socketScale, 1f / socketScale, 1f);
            GateStone(arrow, "Stem", sprite, WaterGame.ValveArt.StemCenter,
                WaterGame.ValveArt.StemSize, WaterGame.ValveArt.ArrowColor, 6);
            var tip = GateStone(arrow, "Tip", sprite, WaterGame.ValveArt.TipCenter,
                WaterGame.ValveArt.TipSize, WaterGame.ValveArt.ArrowColor, 6);
            tip.localRotation = Quaternion.Euler(0, 0, WaterGame.ValveArt.TipRotation);
        }

        Transform GateStone(Transform facade, string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order)
        {
            var piece = SpriteAt(facade, name, sprite, position, 1, color, order);
            Vector2 bounds = piece.sprite.bounds.size;
            piece.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1);
            return piece.transform;
        }

        SpriteRenderer SpriteAt(Transform parent, string label, Sprite sprite, Vector2 at, float size,
            Color color, int order)
        {
            var go = new GameObject(label, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite != null ? sprite : solid;
            renderer.sortingOrder = order;
            renderer.color = color;
            Size(renderer, size);
            return renderer;
        }

        static void Size(SpriteRenderer renderer, float size)
        {
            if (renderer == null || renderer.sprite == null) return;
            Vector2 bounds = renderer.sprite.bounds.size;
            float scale = size / Mathf.Max(bounds.x, bounds.y);
            renderer.transform.localScale = new Vector3(scale, scale, 1);
        }

        static void Mark(Transform parent, Vector2 at, string symbol, Color color, int order = 5, float charSize = .105f)
        {
            var marker = new GameObject(symbol);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = at;
            var mesh = marker.AddComponent<TextMesh>();
            mesh.font = ForgeUi.UiFont;
            mesh.fontSize = 48;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = charSize;
            mesh.color = color;
            mesh.text = symbol;
            var renderer = marker.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.sortingOrder = order;
        }

        internal static Button HubKeyButton(Transform parent, string key, string label, int x, int width, Action click)
        {
            const int height = 36;
            bool touch = WebRuntimeBridge.UseTouchControls;
            var button = ForgeUi.Button(parent, label, touch ? 18 : 16, new Color32(19, 37, 58, 222), Paper, x, 0, width, height, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var trim = ForgeUi.Box(button.transform, "Top Edge", new Color32(115, 151, 182, 145), 0, 0, width, 2);
            trim.raycastTarget = false;
            if (touch)
            {
                var labelText = ForgeUi.TextOf(button);
                ForgeUi.Place(labelText.rectTransform, 4, 0, width - 8, height);
                labelText.fontStyle = FontStyle.Bold;
                return button;
            }
            ForgeUi.Place(ForgeUi.TextOf(button).rectTransform, 43, 0, width - 50, height);
            var cap = ForgeUi.Box(button.transform, "Keycap", new Color32(195, 214, 225, 255), 7, 6, 36, 24);
            cap.sprite = Resources.Load<Sprite>("Art/Tutorial/WideKeycap");
            if (cap.sprite == null) cap.color = new Color32(51, 57, 65, 255);
            cap.raycastTarget = false;
            ForgeUi.Label(cap.transform, key, 13, Color.white, TextAnchor.MiddleCenter, 0, 0, 36, 19, false);
            return button;
        }

        static Image BuildMatte(Transform parent, bool upper)
        {
            float edge = upper ? 1f : 0f;
            var matte = ForgeUi.Box(parent, "Cinematic matte", new Color32(4, 8, 11, 255), 0, 0, 0, 0);
            var rect = matte.rectTransform;
            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(.5f, edge);
            return matte;
        }

        void FocusCamera(Vector2 point) => view.transform.position = new Vector3(point.x, point.y, -12);

        void FaceFish(Chamber room, Vector2 at, float scale)
        {
            var tr = room.Fish.transform;
            tr.localPosition = at;
            tr.localRotation = Quaternion.Euler(0, 0, world != null ? -world.localEulerAngles.z : 0f);
            if (!dying) room.Fish.flipX = false;
            Size(room.Fish, scale);
        }

        void ResetHallFishOnce()
        {
            bool vertical = fishFacing == FishFacing.Up || fishFacing == FishFacing.Down;
            fishOnceWait = UnityEngine.Random.Range(vertical ? 6f : 3f, vertical ? 10f : 5f);
        }

        MobileControls mobileControls;
        RectTransform hubControlsSafeArea;

        void BuildHud()
        {
            var canvas = new GameObject("Route HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(generated, false);
            hudCanvas = canvas.transform;
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (WebRuntimeBridge.UseTouchControls || TutorialKeycaps.Texture != null)
            {
                var keyTexture = TutorialKeycaps.Texture;
                tutorialMoveKey = TutorialKeycaps.CreateAdaptive((RectTransform)hudCanvas, "Tutorial W",
                    Vector2.zero, 42, 3, keyTexture);
                tutorialMoveKey.gameObject.SetActive(false);

                hubRotateKey = TutorialKeycaps.CreateAdaptive((RectTransform)hudCanvas, "Hub Rotate Key",
                    Vector2.zero, 42, 0, keyTexture);
                hubRotateKey.gameObject.SetActive(false);

                hubCratePushKey = TutorialKeycaps.CreateAdaptive((RectTransform)hudCanvas, "Hub Push Crate Key",
                    Vector2.zero, 42, 6, keyTexture);
                hubCratePushKey.gameObject.SetActive(false);
            }
            if (EventSystem.current == null)
                new GameObject("Map Input", typeof(EventSystem), typeof(InputSystemUIInputModule))
                    .transform.SetParent(generated, false);

            var hud = ForgeUi.Node(canvas.transform, "HUD");
            hud.anchorMin = hud.anchorMax = hud.pivot = new Vector2(.5f, .5f);
            hud.anchoredPosition = Vector2.zero;
            hud.sizeDelta = scaler.referenceResolution;
            hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            BuildPalaceEntryUi(hud);
            if (WebRuntimeBridge.UseTouchControls)
            {
                hubControlsSafeArea = ForgeUi.Fill(ForgeUi.Node(canvas.transform, "Hub Safe Controls"));
                var controls = ForgeUi.Place(ForgeUi.Node(hubControlsSafeArea, "Hub Controls"), 20, 20, 388, 36);
                overviewButton = HubKeyButton(controls, "Tab", "潮汐图", 0, 102, ToggleOverview);
                HubKeyButton(controls, "Esc", "暂停", 110, 86, OpenPause);
                HubKeyButton(controls, "R", "重置", 204, 86, () => { if (!overview) ResetRoom(); });
                HubKeyButton(controls, "H", "提示", 298, 86, Hint);
                controls.localScale = Vector3.one * 1.4f;
                palaceLevelPicker.localScale = Vector3.one * 1.8f;
                MobileControls.FitSafeArea(hubControlsSafeArea);
                hubControlsSafeArea.gameObject.SetActive(false);
                mobileControls = new MobileControls(canvas.transform, true);
            }
            else
            {
                var controls = ForgeUi.Place(ForgeUi.Node(hud, "Hub Controls"), 32, 28, 216, 36);
                overviewButton = HubKeyButton(controls, "Tab", "潮汐图", 0, 118, ToggleOverview);
                HubKeyButton(controls, "Esc", "暂停", 125, 91, OpenPause);
            }

            var objective = ForgeUi.Box(hud, "Objective", Glass, 25, 88, 326, 186);
            title = ForgeUi.Label(objective.transform, "", 22, Paper, TextAnchor.MiddleLeft, 16, 6, 294, 34);
            goal = ForgeUi.Label(objective.transform, "", 15, Muted, TextAnchor.UpperLeft, 16, 44, 294, 52);
            status = ForgeUi.Label(objective.transform, "", 15, Aqua, TextAnchor.MiddleLeft, 16, 98, 294, 28);

            var tutorialTag = ForgeUi.Box(objective.transform, "Tutorial Chapter", Control, 16, 134, 44, 34);
            ForgeUi.Label(tutorialTag.transform, "00", 15, new Color32(246, 204, 128, 255),
                TextAnchor.MiddleCenter, 0, 0, 44, 34);
            for (int i = 0; i < Palaces.Length; i++)
            {
                int ch = i;
                string mark = GameSession.IsChapterCleared(ch) ? $"{ch + 1:00}·" : $"{ch + 1:00}";
                var btn = ForgeUi.Button(objective.transform, mark, 15, Control, Paper, 66 + i * 49, 134, 44, 34, () => SelectTarget(ch, userInitiated: true));
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                targetButtons[i] = btn;
            }
            objective.gameObject.SetActive(false);


            BuildSpatialGuideVisuals(hud);

            upperMatte = BuildMatte(canvas.transform, true);
            lowerMatte = BuildMatte(canvas.transform, false);
            var titleFrame = ForgeUi.Node(canvas.transform, "Cinematic title");
            titleFrame.anchorMin = titleFrame.anchorMax = titleFrame.pivot = new Vector2(.5f, .5f);
            titleFrame.anchoredPosition = Vector2.zero;
            titleFrame.sizeDelta = scaler.referenceResolution;
            sceneTitle = ForgeUi.Label(titleFrame, "", 29, Paper, TextAnchor.MiddleCenter, 320, 543, 640, 50);
            sceneTitle.enabled = false;
            interactionAudio.BindButtons(hudCanvas);
        }

        static int FirstUnclearedChapter()
        {
            for (int i = 0; i < Palaces.Length; i++)
                if (!GameSession.IsChapterCleared(i)) return i;
            return -1;
        }

        void BuildSpatialGuideVisuals(RectTransform hud)
        {
            if (hubGuideArrowFrames != null && hubGuideArrowFrames.Length > 0)
            {
                palaceGuideArrow = SpawnFxSprite("PalaceGuideArrow", Vector2.zero, hubGuideArrowFrames[0], .92f, 15);
                palaceGuideArrow.gameObject.SetActive(false);
            }

            edgeGuideRoot = ForgeUi.Node(hud, "EdgeGuideIndicator");
            edgeGuideRoot.anchorMin = edgeGuideRoot.anchorMax = edgeGuideRoot.pivot = new Vector2(.5f, .5f);
            edgeGuideRoot.sizeDelta = new Vector2(68f, 68f);

            var badgeGo = new GameObject("Badge", typeof(RectTransform), typeof(Image));
            badgeGo.transform.SetParent(edgeGuideRoot, false);
            var badgeRect = badgeGo.GetComponent<RectTransform>();
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = new Vector2(.5f, .5f);
            badgeRect.sizeDelta = new Vector2(36f, 24f);
            badgeRect.anchoredPosition = new Vector2(0f, -24f);
            var badgeBg = badgeGo.GetComponent<Image>();
            badgeBg.color = new Color32(10, 26, 36, 215);
            badgeBg.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.transform.SetParent(badgeRect, false);
            var labelRect = labelGo.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            edgeGuideLabel = labelGo.GetComponent<Text>();
            edgeGuideLabel.font = ForgeUi.UiFont;
            edgeGuideLabel.fontSize = 15;
            edgeGuideLabel.fontStyle = FontStyle.Bold;
            edgeGuideLabel.alignment = TextAnchor.MiddleCenter;
            edgeGuideLabel.color = new Color32(166, 255, 244, 255);
            edgeGuideLabel.raycastTarget = false;

            var arrowGo = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrowGo.transform.SetParent(edgeGuideRoot, false);
            var arrowRect = arrowGo.GetComponent<RectTransform>();
            arrowRect.anchorMin = arrowRect.anchorMax = arrowRect.pivot = new Vector2(.5f, .5f);
            arrowRect.sizeDelta = new Vector2(44f, 44f);
            arrowRect.anchoredPosition = new Vector2(0f, 8f);
            edgeGuideArrow = arrowGo.GetComponent<Image>();
            edgeGuideArrow.sprite = hubGuideArrowFrames != null && hubGuideArrowFrames.Length > 0 ? hubGuideArrowFrames[0] : solid;
            edgeGuideArrow.preserveAspect = true;
            edgeGuideArrow.color = Color.white;
            edgeGuideArrow.raycastTarget = false;

            edgeGuideRoot.gameObject.SetActive(false);
        }

        void SelectTarget(int chapter, bool userInitiated = false)
        {
            targetChapter = Mathf.Clamp(chapter, 0, Palaces.Length - 1);
            if (userInitiated) spatialGuideActive = true;
            for (int i = 0; i < targetButtons.Length; i++)
            {
                if (targetButtons[i] == null) continue;
                var img = targetButtons[i].GetComponent<Image>();
                if (img != null) img.color = i == targetChapter && !GameSession.NeedsTutorial ? ControlActive : Control;
            }
            RefreshGuidance();
        }

        void AnimateHallFish(float dt)
        {
            if (dying || fishBouncing || fishWakingUp) return;
            var visible = Room.Fish;
            if (visible == null) return;

            bool idle = (!busy || respawning) && !WaterFx.Busy && passageFocus == null && !introActive;
            if (idle && !fishIsIdle)
            {
                fishIdleAnim = 0f;
                fishOnceActive = false;
                fishOnceClock = 0f;
                ResetHallFishOnce();
            }
            else if (!idle && fishIsIdle)
            {
                fishOnceActive = false;
                fishOnceClock = 0f;
            }
            fishIsIdle = idle;

            int frame;
            Sprite[] set;
            if (idle)
            {
                if (fishOnceActive)
                {
                    fishOnceClock += dt;
                    bool vertical = fishFacing == FishFacing.Up || fishFacing == FishFacing.Down;
                    set = fishFacing == FishFacing.Left ? fishBubbleL :
                        fishFacing == FishFacing.Right ? fishBubbleR :
                        fishFacing == FishFacing.Up ? fishDozeUp : fishDozeDown;
                    var timings = vertical ? FishArt.DozeSeconds : FishArt.BubbleSeconds;
                    float total = vertical ? FishArt.DozeTotalSeconds : FishArt.BubbleTotalSeconds;
                    frame = FishArt.OnceFrameAt(fishOnceClock, timings);
                    if (fishOnceClock >= total || set == null)
                    {
                        fishIdleAnim = FishArt.IdleFrameStart(vertical ? FishArt.DozeReturnIdleFrame : FishArt.BubbleReturnIdleFrame);
                        fishOnceActive = false;
                        ResetHallFishOnce();
                    }
                }
                else
                {
                    fishIdleAnim += dt;
                    frame = FishArt.IdleFrameAt(fishIdleAnim);
                    set = fishIdle[(int)fishFacing];
                    fishOnceWait -= dt;
                    if (fishOnceWait <= 0f && FishArt.IdleFrameAt(fishIdleAnim) == 0)
                    {
                        fishOnceActive = true;
                        fishOnceClock = 0f;
                    }
                }
            }
            else
            {
                fishAnim += dt;
                frame = FishArt.FrameAt(fishAnim);
                set = fishSwim[(int)fishFacing];
            }

            if (set == null || set.Length == 0) return;
            var sprite = set[Mathf.Clamp(frame, 0, set.Length - 1)];
            if (Room != null && Room.Fish != null && sprite != null) Room.Fish.sprite = sprite;
        }

        void SetupHubFishUnderwaterVisuals()
        {
            if (Room == null || Room.Fish == null || Room.Root == null) return;
            if (fishUnderwaterMaterial == null)
                fishUnderwaterMaterial = FishUnderwaterFx.CreateSpriteMaterial();
            if (fishUnderwaterMaterial != null)
                Room.Fish.sharedMaterial = fishUnderwaterMaterial;

            fishSubmerge = IsHubFishInWater() ? 1f : 0f;
            fishBounceHeight = 0f;
            hubIdleRippleTimer = UnityEngine.Random.Range(0.9f, 1.6f);
            hubSwimRippleCooldown = 0f;
            hasLastHubFishRipplePos = false;

            if (fishShadowRenderer != null) Destroy(fishShadowRenderer.gameObject);
            var shadowGo = new GameObject("FishUnderwaterShadow");
            shadowGo.transform.SetParent(Room.Root, false);
            fishShadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            fishShadowRenderer.sortingOrder = FishSortingOrder - 1;
            fishShadowRenderer.color = FishUnderwaterFx.ShadowColor;
            fishShadowRenderer.sprite = Room.Fish.sprite;

            for (int i = 0; i < hubFishRipples.Length; i++)
            {
                if (hubFishRipples[i].Renderer != null) Destroy(hubFishRipples[i].Renderer.gameObject);
                var rGo = new GameObject("HubFishRipple_" + i);
                rGo.transform.SetParent(Room.Root, false);
                var sr = rGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = FishSortingOrder + 1;
                sr.enabled = false;
                hubFishRipples[i] = new HubFishRipple { Renderer = sr };
            }
        }

        bool IsHubFishInWater()
        {
            if (Room == null || Room.State == null) return true;
            if (dying)
                return Array.IndexOf(Room.State.Water, Room.State.FishVisual) >= 0;
            return Room.State.Rider >= 0
                && Room.State.Rider < Room.State.Water.Length
                && Room.State.Water[Room.State.Rider] >= 0;
        }

        void SpawnHubFishRipple(Vector3 worldPos, Color color, float duration, float startSize, float endSize)
        {
            var frames = hubRippleFrames != null && hubRippleFrames.Length > 0
                ? hubRippleFrames
                : FishUnderwaterFx.RippleFrames();
            if (frames.Length == 0 || Room == null || Room.Root == null) return;
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < hubFishRipples.Length; i++)
            {
                if (hubFishRipples[i].Renderer == null) continue;
                if (!hubFishRipples[i].Active) { slot = i; break; }
                if (hubFishRipples[i].Age > oldest) { oldest = hubFishRipples[i].Age; slot = i; }
            }
            if (slot < 0) return;
            var r = hubFishRipples[slot];
            r.Active = true;
            r.Age = 0f;
            r.Duration = duration;
            r.StartSize = startSize;
            r.EndSize = endSize;
            r.BaseColor = color;
            r.Renderer.transform.position = worldPos;
            r.Renderer.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            r.Renderer.sprite = frames[0];
            r.Renderer.color = color;
            r.Renderer.enabled = true;
            Size(r.Renderer, startSize);
            hubFishRipples[slot] = r;
        }

        void UpdateHubFishUnderwaterVisuals()
        {
            if (Room == null || Room.Fish == null) return;
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            float baseSubmerge = IsHubFishInWater() ? 1f : 0f;
            float targetSubmerge = fishBouncing ? Mathf.Clamp01(baseSubmerge * (1f - fishBounceHeight * 1.15f)) : baseSubmerge;
            fishSubmerge = Mathf.MoveTowards(fishSubmerge, targetSubmerge, dt * (fishBouncing ? 14f : 6f));
            FishUnderwaterFx.UpdateMaterial(fishUnderwaterMaterial, fishSubmerge, now);

            // Synchronized underwater floor silhouette shadow (screen-down in world space).
            if (fishShadowRenderer != null)
            {
                bool showShadow = Room.Fish.enabled && Room.Fish.gameObject.activeInHierarchy
                    && Room.Fish.sprite != null && (fishSubmerge > 0.05f || fishBouncing);
                fishShadowRenderer.enabled = showShadow;
                if (showShadow)
                {
                    float bob = !busy && !dying && !fishBouncing ? FishUnderwaterFx.IdleBob(now) : 0.35f;
                    float leap = fishBouncing ? fishBounceHeight : 0f;
                    Vector3 worldOffset = new Vector3(0.045f, -(0.105f + 0.032f * bob + leap * 0.22f), 0f);
                    fishShadowRenderer.transform.position = Room.Fish.transform.position + worldOffset;
                    fishShadowRenderer.transform.rotation = Room.Fish.transform.rotation;
                    fishShadowRenderer.transform.localScale = Room.Fish.transform.localScale * (0.95f - 0.03f * bob - leap * 0.12f);
                    fishShadowRenderer.flipX = Room.Fish.flipX;
                    fishShadowRenderer.sprite = Room.Fish.sprite;
                    Color sc = FishUnderwaterFx.ShadowColor;
                    float vis = fishBouncing ? Mathf.Lerp(1f, 0.55f, leap) : fishSubmerge;
                    sc.a *= vis * (1f - 0.14f * bob);
                    fishShadowRenderer.color = sc;
                }
            }

            // Surface ripples above fish: wake when swimming/flowing, gentle breathing ring while idling.
            if (hubSwimRippleCooldown > 0f) hubSwimRippleCooldown -= dt;
            Vector2 localPos = Room.Fish.transform.localPosition;
            if (!hasLastHubFishRipplePos)
            {
                lastHubFishRippleLocalPos = localPos;
                hasLastHubFishRipplePos = true;
            }
            else if (fishSubmerge > 0.5f && !dying && !fishBouncing && !overview)
            {
                float moved = Vector2.Distance(localPos, lastHubFishRippleLocalPos);
                if (moved >= 0.42f && hubSwimRippleCooldown <= 0f)
                {
                    Vector2 trailLocal = Vector2.Lerp(lastHubFishRippleLocalPos, localPos, 0.35f);
                    Vector3 trailWorld = Room.Fish.transform.parent != null
                        ? Room.Fish.transform.parent.TransformPoint(trailLocal)
                        : Room.Fish.transform.position;
                    SpawnHubFishRipple(trailWorld, FishUnderwaterFx.SwimRippleColor, 0.62f, 0.78f, 1.28f);
                    lastHubFishRippleLocalPos = localPos;
                    hubSwimRippleCooldown = FishUnderwaterFx.SwimRippleCooldown;
                    hubIdleRippleTimer = UnityEngine.Random.Range(FishUnderwaterFx.IdleRippleMinInterval, FishUnderwaterFx.IdleRippleMaxInterval);
                }
                else if (!busy && !introActive)
                {
                    lastHubFishRippleLocalPos = localPos;
                    hubIdleRippleTimer -= dt;
                    if (hubIdleRippleTimer <= 0f)
                    {
                        SpawnHubFishRipple(Room.Fish.transform.position, FishUnderwaterFx.IdleRippleColor, 0.96f, 0.84f, 1.32f);
                        hubIdleRippleTimer = UnityEngine.Random.Range(FishUnderwaterFx.IdleRippleMinInterval, FishUnderwaterFx.IdleRippleMaxInterval);
                    }
                }
            }
            else
            {
                lastHubFishRippleLocalPos = localPos;
            }

            var frames = hubRippleFrames != null && hubRippleFrames.Length > 0
                ? hubRippleFrames
                : FishUnderwaterFx.RippleFrames();
            for (int i = 0; i < hubFishRipples.Length; i++)
            {
                var r = hubFishRipples[i];
                if (!r.Active || r.Renderer == null) continue;
                r.Age += dt;
                float k = r.Duration > 0f ? r.Age / r.Duration : 1f;
                if (k >= 1f || frames.Length == 0)
                {
                    r.Active = false;
                    r.Renderer.enabled = false;
                    hubFishRipples[i] = r;
                    continue;
                }
                int f = Mathf.Clamp(Mathf.FloorToInt(k * frames.Length), 0, frames.Length - 1);
                r.Renderer.sprite = frames[f];
                float size = Mathf.Lerp(r.StartSize, r.EndSize, Mathf.SmoothStep(0f, 1f, k));
                Size(r.Renderer, size);
                Color c = r.BaseColor;
                float fadeIn = Mathf.Clamp01(k / 0.16f);
                float fadeOut = 1f - Mathf.SmoothStep(0.32f, 1f, k);
                c.a *= fadeIn * fadeOut;
                r.Renderer.color = c;
                hubFishRipples[i] = r;
            }
        }

        static int PalaceCell(int chapter)
        {
            var p = Palaces[chapter];
            return p.Y * HubMapRows[0].Length + p.X;
        }

        public static int PalaceDoorstepCell(int chapter)
        {
            var p = Palaces[chapter];
            return p.DoorstepY * HubMapRows[0].Length + p.DoorstepX;
        }

        static int PalaceAt(int cell)
        {
            if (cell < 0) return -1;
            int width = HubMapRows[0].Length;
            int x = cell % width;
            int y = cell / width;
            for (int i = 0; i < Palaces.Length; i++)
            {
                var p = Palaces[i];
                if (PalaceCell(i) == cell || PalaceDoorstepCell(i) == cell ||
                    Mathf.Abs(x - p.X) + Mathf.Abs(y - p.Y) == 1)
                    return i;
            }
            return -1;
        }

        void Play(Move move)
        {
            if (busy || dying || overview || introActive || WaterFx.Busy) return;
            if (Room.Dead) return;
            ClearHubRotatePrompt();
            if (GameSession.NeedsTutorial && (move == Move.TurnLeft || move == Move.Turn))
            {
                LocalizedLabel.Set(status, "完成 00 教程后解锁大厅旋转。");
                return;
            }
            var room = Room;
            var paths = room.Level.HasPortal ? new List<PortalTransit>[room.State.Water.Length] : null;
            Position next = Puzzle.Apply(room.Level, room.State, move, out Block block, paths, out var boxTransit,
                out _, out bool crossedBridge);
            bool fatal = false;
            if (next == null && block == Block.Grate)
            {
                next = Puzzle.ApplyLethal(room.Level, room.State, move, out fatal);
                paths = null;
            }
            if (next == null)
            {
                LocalizedLabel.Set(status, block == Block.Arrow ? "只能沿箭头穿过单向阀。" :
                    block == Block.Crate ? "箱子前方没有可以推入的格子。" : "小鱼只能游向有水的格子。");
                return;
            }

            if (move == Move.Up) fishFacing = FishFacing.Up;
            else if (move == Move.Right) fishFacing = FishFacing.Right;
            else if (move == Move.Down) fishFacing = FishFacing.Down;
            else if (move == Move.Left) fishFacing = FishFacing.Left;
            else hasTurnedInHub = true;

            Room.History.Push((room.State, paths, boxTransit));
            moveRoutine = StartCoroutine(AnimateMove(room, move, next, fatal, paths, boxTransit, crossedBridge));
        }

        static int CountLongestPortalPath(List<PortalTransit>[] portalPaths)
        {
            int longest = 0;
            if (portalPaths != null)
                foreach (var path in portalPaths)
                    if (path != null) longest = Mathf.Max(longest, path.Count);
            return longest;
        }

        static int MaxSlideCells(Level level, Position start, Position next)
        {
            if (level == null || start == null || next == null) return 0;
            int w = level.Width;
            int maxDist = Mathf.Abs(start.Fish % w - next.Fish % w) + Mathf.Abs(start.Fish / w - next.Fish / w);
            for (int i = 0; i < start.Water.Length && i < next.Water.Length; i++)
            {
                int a = start.Water[i], b = next.Water[i];
                if (a < 0 || b < 0 || a == b) continue;
                int dist = Mathf.Abs(a % w - b % w) + Mathf.Abs(a / w - b / w);
                if (dist > maxDist) maxDist = dist;
            }
            return maxDist;
        }

        static float SlideDuration(Level level, Position start, Position next, int transits)
        {
            int cells = MaxSlideCells(level, start, next);
            float baseTime = Mathf.Clamp(FlowTime + Mathf.Max(0, cells - 2) * .045f, FlowTime, .60f);
            return transits == 0 ? baseTime : Mathf.Max(baseTime, Mathf.Min(2.8f, .55f + transits * .85f));
        }

        void RecordPortalFlash(int cell, float progress)
        {
            if (!portalFlashes.TryGetValue(cell, out float previous) || progress > previous)
                portalFlashes[cell] = progress;
        }

        IEnumerator SlideChamber(Chamber room, Position start, Position next,
            List<PortalTransit>[] paths, BoxTransit? boxTransit, float duration, bool reversing)
        {
            interactionAudio.PlayCrateMovement(start, next);
            var portalCues = InteractionAudio.PortalCueTimes(paths, boxTransit.HasValue);
            bool waterMoved = false;
            for (int i = 0; i < room.Water.Length && i < start.Water.Length && i < next.Water.Length; i++)
                if (start.Water[i] != next.Water[i]) { waterMoved = true; break; }
            hubWaterSliding = !reversing && waterMoved;
            if (hubWaterSliding) hubWaterFlowUntil = Time.unscaledTime + duration + .42f;
            bool[] mergeTriggered = new bool[room.Water.Length];
            int movingBox = -1;
            BoxTransit[] singleBoxPath = null;
            PortalTransit[] boxPortalPath = null;
            if (boxTransit.HasValue)
            {
                movingBox = Array.IndexOf(start.Boxes, boxTransit.Value.From);
                singleBoxPath = new[] { boxTransit.Value };
                boxPortalPath = new[] { boxTransit.Value.Portal };
            }

            int fishFromCell = start.FishVisual;
            int fishToCell = next.FishVisual;
            if (fishToCell != fishFromCell)
            {
                Vector2 delta = world.TransformVector(room.Cell(fishToCell) - room.Cell(fishFromCell));
                fishFacing = FishArt.FacingOf(delta * 100f, fishFacing);
            }

            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.Clamp01(elapsed / duration);
                interactionAudio.PlayPortalCues(portalCues, progress);
                float t = Mathf.SmoothStep(0f, 1f, progress);
                portalFlashes.Clear();

                for (int i = 0; i < room.Water.Length; i++)
                {
                    if (hubWaterMasks != null && i < hubWaterMasks.Length && i < start.Water.Length && i < next.Water.Length)
                    {
                        int targetMask = WaterGame.ComputeWaterMask(room.Level, next.Water[i], next.Water);
                        if (!reversing && progress < .72f && start.Water[i] != next.Water[i])
                            hubWaterMasks[i] = WaterGame.ComputeWaterMask(room.Level, start.Water[i], start.Water) | targetMask;
                        else
                            hubWaterMasks[i] = targetMask;
                    }
                    if (start.Water[i] == next.Water[i]) continue;
                    var path = paths?[i];
                    Vector2 at = FlowPosition(room, start.Water[i], next.Water[i], path, progress, out float size, showFlash: true);
                    room.Water[i].transform.localPosition = at;
                    Size(room.Water[i], size);
                }

                var rawFishPath = paths?[reversing ? start.Rider : next.Rider];
                IReadOnlyList<PortalTransit> fishPath = rawFishPath;
                if (!reversing && next.GateDeathCell >= 0)
                {
                    if (rawFishPath == null || next.GateDeathPortalCount <= 0) fishPath = null;
                    else if (next.GateDeathPortalCount < rawFishPath.Count)
                        fishPath = rawFishPath.GetRange(0, next.GateDeathPortalCount);
                }
                Vector2 fishAt = FlowPosition(room, fishFromCell, fishToCell, fishPath, progress, out float fishSize, showFlash: false);
                FaceFish(room, fishAt, .83f * fishSize);

                if (!reversing && progress >= .72f)
                    TriggerHubWaterMerges(room.Level, start, next, mergeTriggered);

                for (int i = 0; i < room.Boxes.Length; i++)
                {
                    int from = start.Boxes[i];
                    int to = next.HasBox(from) ? from : Array.Find(next.Boxes, cell => !start.HasBox(cell));
                    if (i == movingBox && singleBoxPath != null)
                    {
                        var transit = singleBoxPath[0];
                        room.Boxes[i].transform.localPosition = FlowPosition(room, from, transit.To,
                            boxPortalPath, progress, out float size, showFlash: true);
                        Size(room.Boxes[i], .84f * size);
                    }
                    else
                    {
                        room.Boxes[i].transform.localPosition = Vector2.Lerp(room.Cell(from), room.Cell(to), t);
                    }
                }
                yield return null;
            }

            portalFlashes.Clear();
            if (!reversing) TriggerHubWaterMerges(room.Level, start, next, mergeTriggered);
            interactionAudio.PlayPortalCues(portalCues, 1f);
            interactionAudio.PlayMechanismChanges(room.Level, start, next);
            hubWaterSliding = false;
        }

        IEnumerator AnimateMove(Chamber room, Move move, Position next, bool fatal,
            List<PortalTransit>[] paths, BoxTransit? boxTransit, bool crossedBridge)
        {
            busy = true;
            Position start = room.State;
            if (crossedBridge) interactionAudio.PlayWaterBridge();
            if (move == Move.Turn || move == Move.TurnLeft)
                yield return RotateWorld(move);

            int mostTransits = CountLongestPortalPath(paths);
            if (mostTransits == 0) paths = null;
            if (boxTransit.HasValue) mostTransits = Mathf.Max(1, mostTransits);
            yield return SlideChamber(room, start, next, paths, boxTransit,
                SlideDuration(room.Level, start, next, mostTransits), reversing: false);

            int sensorCell = room.Level.Latch;
            if (sensorCell >= 0 && Array.IndexOf(start.Water, sensorCell) < 0 &&
                Array.IndexOf(next.Water, sensorCell) >= 0)
                interactionAudio.PlaySensorPress();
            interactionAudio.PlayGateChanges(room.Level, start, next);
            room.State = next;
            room.Dead = fatal || Puzzle.OnGate(room.Level, next);
            DrawState(room, next);
            RefreshGuideBeacon();
            busy = false;
            ScheduleHubRotatePrompt();
            moveRoutine = null;
            if (room.Dead)
            {
                if (fatal) TriggerHubSpikeSnap(next.Fish);
                StartCoroutine(DeathSequence(fatal
                    ? "小鱼撞上了尖刺 —— 冷光一闪。"
                    : "小鱼碰到了闭合石闸 —— 冷光一闪。"));
                yield break;
            }

            if (!start.PlateGate && next.PlateGate)
                LocalizedLabel.Set(status, "木箱压住重压板，第 5 章石闸 H 已永久打开！");
            else if (start.Gate != next.Gate)
                LocalizedLabel.Set(status, next.Gate ? "时效感应格被压住，第 3 章石闸 D 已打开。" : "感应格失去压力，石闸 D 关闭。");
            else if (Puzzle.Reversed(room.Level, start) != Puzzle.Reversed(room.Level, next))
                LocalizedLabel.Set(status, Puzzle.Reversed(room.Level, next) ? "反向按钮已按下，单向阀翻转 180°。" : "反向按钮松开，单向阀恢复。");
            else if (!GameSession.HiddenUnlocked && FishTouchedCell(room.Level, start.Fish, next.Fish, HiddenCell))
                LocalizedLabel.Set(status, "这里的水不动。");
            else if (GameSession.HiddenUnlocked && next.Fish == HiddenCell)
                LocalizedLabel.Set(status, "金色海草在静水中微微发亮。");
            else
                LocalizedLabel.Set(status, "");
            RefreshGuidance();
        }

        static bool FishTouchedCell(Level level, int fromCell, int toCell, int targetCell)
        {
            if (toCell == targetCell || fromCell == targetCell) return true;
            if (level == null || fromCell < 0 || toCell < 0 || targetCell < 0) return false;
            int w = level.Width;
            int fx = fromCell % w, fy = fromCell / w;
            int tx = toCell % w, ty = toCell / w;
            int gx = targetCell % w, gy = targetCell / w;
            if (fx == tx && gx == fx)
                return gy >= Mathf.Min(fy, ty) && gy <= Mathf.Max(fy, ty);
            if (fy == ty && gy == fy)
                return gx >= Mathf.Min(fx, tx) && gx <= Mathf.Max(fx, tx);
            return false;
        }

        IEnumerator DeathSequence(string reason)
        {
            if (dying) yield break;
            CancelUndoHold();
            dying = true;
            busy = true;
            interactionAudio.PlayDeath();
            LocalizedLabel.Set(status, reason);
            if (Room.Fish != null)
            {
                Room.Fish.color = Paper;
                Room.Fish.flipX = fishFacing == FishFacing.Left;
            }
            var reaction = StartCoroutine(PlayDeathAnimation());
            yield return new WaitForSecondsRealtime(.16f);
            yield return WaterFx.Instance.DeathTide(FishScreenPoint(), opening: false);
            yield return reaction;
            ResetStateImmediate();
            FocusCamera(CameraTarget());
            dying = false;
            respawning = true;
            busy = true;
            yield return new WaitForSecondsRealtime(WaterFx.BlackHoldSeconds);
            yield return WaterFx.Instance.DeathTide(FishScreenPoint(), opening: true);
            respawning = false;
            busy = false;
            LocalizedLabel.Set(status, "已回到潮汐大厅起点。");
        }

        Vector2 FishScreenPoint() => view.WorldToScreenPoint(
            Room != null && Room.Fish != null ? (Vector2)Room.Fish.transform.position : CameraTarget());

        IEnumerator PlayDeathAnimation()
        {
            var frames = FishArt.Death();
            if (frames == null || frames.Length == 0) yield break;
            for (int i = 0; i < frames.Length; i++)
            {
                if (Room == null || Room.Fish == null) yield break;
                Room.Fish.sprite = frames[i];
                float duration = i < FishArt.DeathSeconds.Length ? FishArt.DeathSeconds[i] : .15f;
                for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                    yield return null;
            }
        }

        Vector2 FlowPosition(Chamber room, int from, int to, IReadOnlyList<PortalTransit> path, float progress,
            out float scale, bool showFlash = false)
        {
            scale = 1f;
            if (path == null || path.Count == 0)
                return Vector2.Lerp(room.Cell(from), room.Cell(to), Mathf.SmoothStep(0f, 1f, progress));
            float phase = progress * (path.Count * 3 + 1);
            foreach (var transit in path)
            {
                if (phase < 1f)
                    return Vector2.Lerp(room.Cell(from), room.Cell(transit.Entrance), Mathf.SmoothStep(0f, 1f, phase));
                if (phase < 2f)
                {
                    if (showFlash) RecordPortalFlash(transit.Entrance, phase - 1f);
                    scale = 1f - Mathf.SmoothStep(0f, 1f, phase - 1f);
                    return room.Cell(transit.Entrance);
                }
                if (phase < 3f)
                {
                    if (showFlash) RecordPortalFlash(transit.Exit, 3f - phase);
                    scale = Mathf.SmoothStep(0f, 1f, phase - 2f);
                    return room.Cell(transit.Exit);
                }
                from = transit.Exit;
                phase -= 3f;
            }
            return Vector2.Lerp(room.Cell(from), room.Cell(to), Mathf.SmoothStep(0f, 1f, phase));
        }

        void DrawState(Chamber room, Position state)
        {
            hubActiveTurn = state.Turn;
            if (hubWaterMasks == null || hubWaterMasks.Length != room.Water.Length)
            {
                hubWaterMasks = new int[room.Water.Length];
                hubWaterIsSpring = new bool[room.Water.Length];
                hubWaterMergeStarts = new float[room.Water.Length];
                hubWaterMergeAxes = new int[room.Water.Length];
                for (int i = 0; i < hubWaterMergeStarts.Length; i++) hubWaterMergeStarts[i] = -1f;
            }
            for (int i = 0; i < room.Water.Length; i++)
            {
                bool isSpring = Level.IsSpringTile(room.Level.Tiles[state.Water[i]]);
                hubWaterIsSpring[i] = isSpring;
                hubWaterMasks[i] = WaterGame.ComputeWaterMask(room.Level, state.Water[i], state.Water);
                room.Water[i].transform.localPosition = room.Cell(state.Water[i]);
                room.Water[i].color = HubWaterTint(isSpring);
                Size(room.Water[i], 1f);
            }
            for (int i = 0; i < room.Boxes.Length; i++)
            {
                room.Boxes[i].transform.localPosition = room.Cell(state.Boxes[i]);
                Size(room.Boxes[i], .84f);
            }
            room.Fish.color = Paper;
            FaceFish(room, room.Cell(state.FishVisual), .83f);

            bool reversed = Puzzle.Reversed(room.Level, state);
            foreach (var (arrow, baseDir) in room.ValveArrows)
            {
                if (arrow == null) continue;
                float baseAngle = baseDir == 0 ? 0f : baseDir == 1 ? -90f : baseDir == 2 ? 180f : 90f;
                arrow.localRotation = Quaternion.Euler(0, 0, baseAngle + (reversed ? 180f : 0f));
            }

            for (int i = 0; i < room.Mechanisms.Length; i++)
            {
                var token = room.Mechanisms[i];
                if (token == null) continue;
                switch (room.Level.Tiles[i])
                {
                    case 'D':
                        token.sortingOrder = WaterSortingOrder + 1;
                        token.color = state.Gate ? new Color32(140, 210, 200, 60) : Paper;
                        if (room.GateFrames[i] != null)
                        {
                            room.GateFrames[i].sortingOrder = WaterSortingOrder + 2;
                            room.GateFrames[i].color = state.Gate ? Aqua : new Color(1f, .757f, .486f, 1f);
                        }
                        break;
                    case 'H':
                        token.sortingOrder = WaterSortingOrder + 1;
                        token.color = state.PlateGate ? new Color32(140, 210, 200, 60) : Paper;
                        if (room.GateFrames[i] != null)
                        {
                            room.GateFrames[i].sortingOrder = WaterSortingOrder + 2;
                            room.GateFrames[i].color = state.PlateGate ? Aqua : Bronze;
                        }
                        break;
                    case 's':
                        token.color = Array.IndexOf(state.Water, i) >= 0 ? Aqua : Warning;
                        break;
                    case 'X':
                        bool pressed = state.HasBox(i);
                        if (WaterGame.PressurePlateArt.Released != null && WaterGame.PressurePlateArt.Pressed != null)
                        {
                            token.sprite = pressed ? WaterGame.PressurePlateArt.Pressed : WaterGame.PressurePlateArt.Released;
                            token.color = Color.white;
                            Size(token, .76f);
                        }
                        else
                        {
                            token.color = pressed ? Aqua : new Color32(134, 152, 166, 255);
                        }
                        break;
                    case 'r':
                        if (WaterGame.ReverseButtonArt.Released != null && WaterGame.ReverseButtonArt.Pressed != null)
                        {
                            token.sprite = reversed ? WaterGame.ReverseButtonArt.Pressed : WaterGame.ReverseButtonArt.Released;
                            token.color = Color.white;
                            Size(token, .78f);
                        }
                        else
                        {
                            token.color = reversed ? Aqua : new Color32(236, 116, 92, 255);
                        }
                        break;
                }
            }
        }

        IEnumerator PlayPalaceEntry(int level, int palace)
        {
            if (busy || WaterFx.Busy) yield break;
            if (palace == HiddenPalace)
            {
                yield return PlayHiddenSeaweedEntry(level);
                yield break;
            }
            CancelUndoHold();
            busy = true;
            overview = false;
            hudGroup.interactable = false;
            var room = Room;
            int riderIndex = room.State.Rider;
            var riderWater = room.Water[riderIndex];
            if (hubWaterMergeStarts != null && riderIndex >= 0 && riderIndex < hubWaterMergeStarts.Length)
                hubWaterMergeStarts[riderIndex] = -1f;
            Vector2 from = CameraTarget();
            Vector2 fishAt = room.Fish.transform.position;
            Vector2 waterAt = riderWater.transform.position;
            bool tutorial = palace == TutorialPalace;
            bool hidden = palace == HiddenPalace;
            int doorCell = tutorial ? TutorialWaterCell : hidden ? HiddenCell : PalaceCell(palace);
            Vector2 exitAt = room.Root.TransformPoint(room.Cell(doorCell));
            Color fishColor = room.Fish.color;
            Color waterColor = riderWater.color;
            sceneTitle.enabled = true;
            LocalizedLabel.Set(sceneTitle, tutorial
                ? "基础教程"
                : hidden
                    ? "EX · 回声"
                    : ChapterThemeTitle(level >= Campaign.VisibleLevels ? Campaign.Chapter(level) : palace));
            var seal = tutorial ? tutorialSeal : hidden ? hiddenSeaweed : palaceSeals[palace];
            var frames = tutorial
                ? tutorialPortalIdle
                : hidden
                    ? (hiddenSeaweedAwakeFrames != null && hiddenSeaweedAwakeFrames.Length > 0
                        ? hiddenSeaweedAwakeFrames
                        : (PortalFramesFor(0, true) ?? PortalFramesFor(0, false)))
                    : PortalFramesFor(palace, GameSession.IsChapterCleared(palace));
            const float entrySeconds = .96f;
            if (tutorial || hidden) StartCoroutine(PlaySoftRipple(exitAt, hidden ? 1.85f : 1.55f, .86f));
            for (float t = 0; t < entrySeconds; t += Time.unscaledDeltaTime)
            {
                cinematic = Mathf.SmoothStep(0f, 1f, t / entrySeconds);
                passageFocus = Vector2.Lerp(from, Vector2.Lerp(fishAt, exitAt, .38f), cinematic);
                upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0, 110 * cinematic);
                hudGroup.alpha = 1f - Mathf.Clamp01(t * 4f);
                sceneTitle.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.Clamp01(t * 3f - .5f));
                float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.31f, .92f, t));
                if (pull > .05f && hubWaterMasks != null && riderIndex >= 0 && riderIndex < hubWaterMasks.Length)
                    hubWaterMasks[riderIndex] = 0;
                room.Fish.transform.position = Vector2.Lerp(fishAt, exitAt, pull);
                riderWater.transform.position = Vector2.Lerp(waterAt, exitAt, pull);
                Size(room.Fish, Mathf.Lerp(.83f, 0f, pull));
                Size(riderWater, Mathf.Lerp(1f, 0f, pull));
                room.Fish.color = new Color(fishColor.r, fishColor.g, fishColor.b, fishColor.a * (1f - pull));
                riderWater.color = new Color(waterColor.r, waterColor.g, waterColor.b, waterColor.a * (1f - pull));
                if (seal != null)
                {
                    if (frames != null && frames.Length > 0)
                    {
                        int frameIdx = Mathf.FloorToInt(t * 16f) % frames.Length;
                        seal.sprite = frames[frameIdx];
                        Size(seal, Mathf.Lerp(PalaceSealSize, PalaceSealSize * 1.24f, cinematic));
                    }
                    else
                    {
                        seal.sprite = WaterGame.PortalFlashFrame(cinematic);
                    }
                    if (tutorial)
                        seal.color = Color.Lerp(Color.white, new Color32(150, 244, 235, 255), Mathf.Sin(Mathf.PI * cinematic));
                    else if (hidden)
                        seal.color = Color.Lerp(new Color32(255, 224, 132, 255), new Color32(255, 248, 214, 255), Mathf.Sin(Mathf.PI * cinematic));
                }
                yield return null;
            }
            room.Fish.enabled = false;
            riderWater.enabled = false;
            if (tutorial)
                WaterFx.GoToTutorial(level, fade: true);
            else
                WaterFx.GoToLevel(level, fade: true);
        }

        Sprite GetSoftGlowSprite()
        {
            if (softGlowSprite != null) return softGlowSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "SoftWarmGlow"
            };
            float half = (size - 1) * .5f;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - r);
                    float a = falloff * falloff * (3f - 2f * falloff);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            softGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f, size);
            return softGlowSprite;
        }

        IEnumerator PlayHiddenSeaweedEntry(int level)
        {
            CancelUndoHold();
            busy = true;
            overview = false;
            hudGroup.interactable = false;

            var room = Room;
            savedHiddenEntryWaterCells = room.State?.Water != null ? (int[])room.State.Water.Clone() : null;
            int riderIndex = room.State.Rider;
            var riderWater = room.Water[riderIndex];
            if (hubWaterMergeStarts != null && riderIndex >= 0 && riderIndex < hubWaterMergeStarts.Length)
                hubWaterMergeStarts[riderIndex] = -1f;

            Vector2 from = CameraTarget();
            Vector2 exitAt = room.Root.TransformPoint(room.Cell(HiddenCell));
            Vector2 fishAt = room.Fish.transform.position;
            Vector2 orbOrigin = exitAt + new Vector2(0f, .02f);
            Vector2 orbFloatPos = exitAt + new Vector2(0f, .24f);
            Color fishColor = room.Fish.color;
            Color waterColor = riderWater.color;

            var seaweedFrames = hiddenSeaweedAwakeFrames != null && hiddenSeaweedAwakeFrames.Length > 0
                ? hiddenSeaweedAwakeFrames
                : (PortalFramesFor(0, true) ?? PortalFramesFor(0, false));
            bool hasCustomSeaweed = hiddenSeaweedAwakeFrames != null && hiddenSeaweedAwakeFrames.Length > 0;

            sceneTitle.enabled = true;
            LocalizedLabel.Set(sceneTitle, "EX · 回声");
            Color titleWarm = new Color32(252, 242, 210, 255);

            Sprite glow = GetSoftGlowSprite();
            var outerHalo = SpawnFxSprite("HiddenEntryHalo", orbOrigin, glow, .35f, FishSortingOrder + 3);
            var innerCore = SpawnFxSprite("HiddenEntryCore", orbOrigin, glow, .16f, FishSortingOrder + 4);
            outerHalo.color = new Color(1f, .86f, .46f, 0f);
            innerCore.color = new Color(1f, .98f, .86f, 0f);

            Image darkVeil = null;
            if (hudCanvas != null)
            {
                var overlayRoot = new GameObject("HiddenEntryOverlay", typeof(RectTransform)).transform as RectTransform;
                overlayRoot.SetParent(hudCanvas.transform, false);
                overlayRoot.anchorMin = Vector2.zero;
                overlayRoot.anchorMax = Vector2.one;
                overlayRoot.offsetMin = Vector2.zero;
                overlayRoot.offsetMax = Vector2.zero;
                overlayRoot.SetAsLastSibling();

                darkVeil = HubUi.NewImage(overlayRoot, "DarkVeil", Vector2.zero, Vector2.zero, null,
                    new Color32(5, 8, 12, 0));
                darkVeil.rectTransform.anchorMin = Vector2.zero;
                darkVeil.rectTransform.anchorMax = Vector2.one;
                darkVeil.rectTransform.offsetMin = Vector2.zero;
                darkVeil.rectTransform.offsetMax = Vector2.zero;
            }

            const float beat1End = .50f;
            const float beat2End = 1.10f;
            const float totalSeconds = 1.60f;
            bool rippleTriggered = false;

            for (float t = 0f; t < totalSeconds; t += Time.unscaledDeltaTime)
            {
                float u = Mathf.Clamp01(t / totalSeconds);
                float b1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / beat1End));
                float b2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beat1End, beat2End, t));
                float b3 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beat2End, totalSeconds, t));

                cinematic = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / beat2End));
                passageFocus = Vector2.Lerp(from, exitAt, cinematic * .72f);
                upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0, 96f * cinematic);
                hudGroup.alpha = 1f - Mathf.Clamp01(t * 3.2f);

                float titleIn = Mathf.Clamp01(Mathf.InverseLerp(.15f, .55f, t));
                float titleOut = 1f - Mathf.Clamp01(Mathf.InverseLerp(beat2End + .05f, totalSeconds - .08f, t));
                sceneTitle.color = new Color(titleWarm.r, titleWarm.g, titleWarm.b, titleIn * titleOut);

                // Keep golden seaweed at its natural size with calm underwater sway and soft warm brightening.
                if (hiddenSeaweed != null)
                {
                    if (seaweedFrames != null && seaweedFrames.Length > 0)
                        hiddenSeaweed.sprite = seaweedFrames[Mathf.FloorToInt(t * 5f) % seaweedFrames.Length];
                    Color swBase = hasCustomSeaweed ? Color.white : (Color)new Color32(255, 224, 132, 255);
                    Color swWarm = Color.Lerp(swBase, new Color32(255, 248, 218, 255), .35f * b1 + .35f * b2);
                    swWarm.a = Mathf.Lerp(.75f, 1f, b1) * (1f - b3 * .65f);
                    hiddenSeaweed.color = swWarm;
                }
                if (hiddenSeaweedGlow != null)
                {
                    float glowAlpha = Mathf.Lerp(.35f, .68f, b1) * (1f - b3 * .8f);
                    hiddenSeaweedGlow.color = new Color(1f, .88f, .50f, glowAlpha);
                }

                // Single warm golden light rises from the heart of the seaweed and pulses gently.
                float pulse = 1f + .08f * Mathf.Sin(t * 8.5f);
                Vector2 orbPos = Vector2.Lerp(orbOrigin, orbFloatPos, b1);
                outerHalo.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                innerCore.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);

                float haloSize = (Mathf.Lerp(.35f, 1.15f, b1) + Mathf.Lerp(0f, .85f, b2)) * (1f - .25f * b3) * pulse;
                float coreSize = (Mathf.Lerp(.14f, .42f, b1) + Mathf.Lerp(0f, .18f, b2)) * (1f - .40f * b3) * pulse;
                Size(outerHalo, haloSize);
                Size(innerCore, coreSize);

                float haloAlpha = (Mathf.Lerp(0f, .62f, b1) + Mathf.Lerp(0f, .18f, b2)) * (1f - b3);
                float coreAlpha = Mathf.Lerp(0f, .95f, b1) * (1f - b3);
                outerHalo.color = new Color(1f, .86f, .46f, Mathf.Clamp01(haloAlpha));
                innerCore.color = new Color(1f, .98f, .86f, Mathf.Clamp01(coreAlpha));

                // Beat 2: Fish glides into the warm light and gently dissolves into it.
                if (t >= beat1End && !rippleTriggered)
                {
                    rippleTriggered = true;
                    StartCoroutine(PlaySoftRipple(exitAt, 1.65f, .78f));
                }
                if (b2 > 0f)
                {
                    if (hubWaterMasks != null && riderIndex >= 0 && riderIndex < hubWaterMasks.Length)
                        hubWaterMasks[riderIndex] = 0;
                    room.Fish.transform.position = Vector2.Lerp(fishAt, orbPos, b2);
                    Size(room.Fish, Mathf.Lerp(.83f, .72f, b2));
                    Color dissolvedFish = Color.Lerp(fishColor, new Color32(255, 246, 214, 255), Mathf.Clamp01(b2 * 1.4f));
                    dissolvedFish.a = fishColor.a * (1f - b2);
                    room.Fish.color = dissolvedFish;
                    riderWater.color = new Color(waterColor.r, waterColor.g, waterColor.b, waterColor.a * (1f - b2));
                }

                // Beat 3: Settle smoothly into quiet dark.
                if (darkVeil != null)
                {
                    darkVeil.color = new Color(5f / 255f, 8f / 255f, 12f / 255f, b3);
                }

                yield return null;
            }

            room.Fish.enabled = false;
            riderWater.enabled = false;
            if (darkVeil != null) darkVeil.color = new Color32(5, 8, 12, 255);
            WaterFx.GoToLevel(level, fade: true);
        }

        SpriteRenderer SpawnFxSprite(string name, Vector2 worldPos, Sprite sprite, float size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(generated, false);
            go.transform.position = new Vector3(worldPos.x, worldPos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            sr.color = Color.white;
            Size(sr, size);
            return sr;
        }

        IEnumerator PlaySoftRipple(Vector2 worldPos, float size, float duration = .52f)
        {
            if (hubRippleFrames == null || hubRippleFrames.Length == 0) yield break;
            var sr = SpawnFxSprite("SoftRippleFx", worldPos, hubRippleFrames[0], size, 14);
            for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
            {
                if (sr == null) yield break;
                int frame = Mathf.Clamp(Mathf.FloorToInt((t / duration) * hubRippleFrames.Length), 0, hubRippleFrames.Length - 1);
                sr.sprite = hubRippleFrames[frame];
                Size(sr, size * Mathf.Lerp(.92f, 1.08f, t / duration));
                yield return null;
            }
            if (sr != null) Destroy(sr.gameObject);
        }

        IEnumerator ChapterClearCutsceneRoutine(int chapter)
        {
            introActive = true;
            unlitPalaceOverride = chapter;
            CancelUndoHold();
            if (hudGroup != null)
            {
                hudGroup.alpha = 0f;
                hudGroup.interactable = false;
                hudGroup.blocksRaycasts = false;
            }

            Vector2 palacePos = Room.Root.TransformPoint(Room.Cell(PalaceCell(chapter)));
            Vector2 fishPos = Room.Fish != null ? (Vector2)Room.Fish.transform.position : Vector2.zero;
            float playZoom = Mathf.Max(6.5f, 9.2f / Mathf.Max(.5f, view.aspect));
            float focusZoom = playZoom * .88f;
            var seal = chapter >= 0 && chapter < palaceSeals.Length ? palaceSeals[chapter] : null;
            Color sealBaseColor = seal != null ? seal.color : Color.white;

            FocusCamera(palacePos);
            view.orthographicSize = focusZoom;

            SpriteRenderer orb = null;
            SpriteRenderer palaceRipple = null;
            SpriteRenderer fishRipple = null;
            bool skipped = false;
            bool SkipPressed() => MobileControls.Tapped || Keyboard.current?.anyKey.wasPressedThisFrame == true;

            // Beat 1: Brief arrival on the unlit palace portal while iris opens.
            for (float t = 0f; t < .25f; t += Time.unscaledDeltaTime)
            {
                if (SkipPressed()) { skipped = true; break; }
                yield return null;
            }

            // Beat 2: Palace portal ignites into cleared state + Aseprite soft ripple + bounce.
            if (!skipped)
            {
                unlitPalaceOverride = -1;
                interactionAudio.PlayPalaceLit();
                if (hubRippleFrames != null && hubRippleFrames.Length > 0)
                    palaceRipple = SpawnFxSprite("PalaceIgniteRipple", palacePos, hubRippleFrames[0], 2.55f, 14);

                const float igniteDuration = .48f;
                for (float t = 0f; t < igniteDuration; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float k = Mathf.Clamp01(t / igniteDuration);
                    if (seal != null)
                    {
                        float bounce = 1f + .24f * Mathf.Sin(k * Mathf.PI);
                        Size(seal, PalaceSealSize * bounce);
                        seal.color = Color.Lerp(Color.white, sealBaseColor, k);
                    }
                    if (palaceRipple != null && hubRippleFrames != null && hubRippleFrames.Length > 0)
                    {
                        int rf = Mathf.Clamp(Mathf.FloorToInt(k * hubRippleFrames.Length), 0, hubRippleFrames.Length - 1);
                        palaceRipple.sprite = hubRippleFrames[rf];
                        Size(palaceRipple, 2.55f * Mathf.Lerp(.92f, 1.10f, k));
                    }
                    yield return null;
                }
                if (palaceRipple != null) { Destroy(palaceRipple.gameObject); palaceRipple = null; }
                if (seal != null) { Size(seal, PalaceSealSize); seal.color = sealBaseColor; }
            }

            // Beat 3: Luminous water orb arcs from palace to fish while camera tracks smoothly.
            if (!skipped)
            {
                Sprite orbSprite = hubOrbFrames != null && hubOrbFrames.Length > 0 ? hubOrbFrames[0] : solid;
                orb = SpawnFxSprite("TideReturnOrb", palacePos, orbSprite, .62f, 15);
                Vector2 diff = fishPos - palacePos;
                Vector2 perp = diff.sqrMagnitude > .001f ? new Vector2(-diff.y, diff.x).normalized : Vector2.up;
                Vector2 control = (palacePos + fishPos) * .5f + perp * Mathf.Clamp(diff.magnitude * .22f, .8f, 2.2f);

                const float travelDuration = .80f;
                for (float t = 0f; t < travelDuration; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / travelDuration));
                    float inv = 1f - k;
                    Vector2 orbPos = inv * inv * palacePos + 2f * inv * k * control + k * k * fishPos;
                    if (orb != null)
                    {
                        orb.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                        if (hubOrbFrames != null && hubOrbFrames.Length > 0)
                            orb.sprite = hubOrbFrames[Mathf.FloorToInt(t * 12f) % hubOrbFrames.Length];
                        Size(orb, .62f * (1f + .12f * Mathf.Sin(t * 16f)));
                    }
                    FocusCamera(Vector2.Lerp(palacePos, fishPos, k));
                    view.orthographicSize = Mathf.Lerp(focusZoom, playZoom, k);
                    yield return null;
                }
                if (orb != null) { Destroy(orb.gameObject); orb = null; }
            }

            // Beat 4: Orb absorbed at fish -> Aseprite soft ripple + Aseprite fish bounce + HUD fade-in.
            if (!skipped)
            {
                FocusCamera(fishPos);
                view.orthographicSize = playZoom;
                fishBouncing = true;
                var bounceFrames = FishArt.Bounce();
                float bounceDuration = bounceFrames != null && bounceFrames.Length > 0 ? FishArt.BounceTotalSeconds : .42f;
                const float rippleDuration = .48f;
                float beatDuration = Mathf.Max(bounceDuration, rippleDuration);

                if (hubRippleFrames != null && hubRippleFrames.Length > 0)
                    fishRipple = SpawnFxSprite("FishAbsorbRipple", fishPos, hubRippleFrames[0], 1.85f, 14);
                if (status != null)
                    LocalizedLabel.Set(status, $"已通关第 {chapter + 1} 章。可继续旋转大厅探索其余宫殿。");

                bool splashSpawned = false;
                for (float t = 0f; t < beatDuration; t += Time.unscaledDeltaTime)
                {
                    if (SkipPressed()) { skipped = true; break; }
                    float bk = bounceDuration > 0f ? Mathf.Clamp01(t / bounceDuration) : 1f;
                    fishBounceHeight = Mathf.Sin(bk * Mathf.PI);
                    if (!splashSpawned && bk >= 0.92f && Room != null && Room.Fish != null)
                    {
                        splashSpawned = true;
                        SpawnHubFishRipple(Room.Fish.transform.position, FishUnderwaterFx.SplashRippleColor, 0.56f, 0.85f, 1.55f);
                    }
                    if (Room != null && Room.Fish != null && bounceFrames != null && bounceFrames.Length > 0)
                    {
                        int bf = FishArt.OnceFrameAt(Mathf.Min(t, bounceDuration - .001f), FishArt.BounceSeconds);
                        Room.Fish.sprite = bounceFrames[Mathf.Clamp(bf, 0, bounceFrames.Length - 1)];
                    }
                    if (fishRipple != null && hubRippleFrames != null && hubRippleFrames.Length > 0)
                    {
                        float rk = Mathf.Clamp01(t / rippleDuration);
                        int rf = Mathf.Clamp(Mathf.FloorToInt(rk * hubRippleFrames.Length), 0, hubRippleFrames.Length - 1);
                        fishRipple.sprite = hubRippleFrames[rf];
                        Size(fishRipple, 1.85f * Mathf.Lerp(.92f, 1.08f, rk));
                    }
                    if (hudGroup != null)
                        hudGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .35f));
                    yield return null;
                }
            }

            // Clean final state (whether completed naturally or skipped).
            if (orb != null) Destroy(orb.gameObject);
            if (palaceRipple != null) Destroy(palaceRipple.gameObject);
            if (fishRipple != null) Destroy(fishRipple.gameObject);
            unlitPalaceOverride = -1;
            fishBouncing = false;
            fishBounceHeight = 0f;
            if (seal != null)
            {
                Size(seal, PalaceSealSize);
                seal.color = sealBaseColor;
            }
            int nextGuide = FirstUnclearedChapter();
            if (nextGuide >= 0)
            {
                spatialGuideActive = true;
                SelectTarget(nextGuide, userInitiated: false);
            }
            else if (GameSession.HiddenUnlocked && !GameSession.HiddenCleared)
            {
                nextGuide = HiddenPalace;
            }

            // Beat 5: Smoothly pan camera to the next chapter's puzzle landmark so the player sees the mechanism & synced guide subtitle.
            bool guideStarted = false;
            if (nextGuide >= 0 && Room != null && Room.Root != null)
            {
                Vector2 landmarkPos = ChapterLandmarkWorldPos(nextGuide);
                float tourZoom = playZoom * 1.08f;
                bool panSkipped = false;

                if (Vector2.Distance(fishPos, landmarkPos) > 1.2f)
                {
                    const float panOutSeconds = 0.9f;
                    for (float t = 0f; t < panOutSeconds; t += Time.unscaledDeltaTime)
                    {
                        if (t > 0.15f && SkipPressed()) { panSkipped = true; break; }
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / panOutSeconds));
                        FocusCamera(Vector2.Lerp(fishPos, landmarkPos, k));
                        view.orthographicSize = Mathf.Lerp(playZoom, tourZoom, k);
                        yield return null;
                    }

                    if (!panSkipped)
                    {
                        FocusCamera(landmarkPos);
                        view.orthographicSize = tourZoom;
                        guideStarted = true;
                        StartRippleRouteCue(nextGuide);
                        StartCoroutine(ShowChapterClearGuideSubtitle(chapter, nextGuide));

                        const float landmarkHoldSeconds = 3.0f;
                        bool secondPulseSent = false;
                        for (float t = 0f; t < landmarkHoldSeconds; t += Time.unscaledDeltaTime)
                        {
                            if (SkipPressed()) { panSkipped = true; break; }
                            if (!secondPulseSent && t >= 1.5f)
                            {
                                secondPulseSent = true;
                                StartCoroutine(PlaySoftRipple(landmarkPos, 2.25f, 1.05f));
                            }
                            yield return null;
                        }
                    }

                    Vector2 returnFrom = view.transform.position;
                    float returnZoom = view.orthographicSize;
                    float panBackSeconds = panSkipped ? 0.35f : 0.85f;
                    for (float t = 0f; t < panBackSeconds; t += Time.unscaledDeltaTime)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / panBackSeconds));
                        FocusCamera(Vector2.Lerp(returnFrom, fishPos, k));
                        view.orthographicSize = Mathf.Lerp(returnZoom, playZoom, k);
                        yield return null;
                    }
                }
            }

            FocusCamera(fishPos);
            view.orthographicSize = playZoom;
            cameraVelocity = Vector2.zero;
            if (hudGroup != null)
            {
                hudGroup.alpha = 1f;
                hudGroup.interactable = true;
                hudGroup.blocksRaycasts = true;
            }
            if (status != null)
                LocalizedLabel.Set(status, GameSession.HiddenUnlocked
                    ? "大厅中央的金色海草苏醒了。"
                    : $"已通关第 {chapter + 1} 章。可继续旋转大厅探索其余宫殿。");
            introActive = false;
            RefreshGuideBeacon();
            ScheduleHubRotatePrompt();
            if (nextGuide >= 0 && !guideStarted)
            {
                StartRippleRouteCue(nextGuide);
                StartCoroutine(ShowChapterClearGuideSubtitle(chapter, nextGuide));
            }
        }

        Vector2 ChapterLandmarkWorldPos(int target)
        {
            if (Room == null || Room.Root == null) return Vector2.zero;
            int gx, gy;
            switch (target)
            {
                case 0: gx = 4; gy = 8; break;
                case 1: gx = 8; gy = 12; break;  // Shows sensor s(7,11), south shaft, gate D(8,13), and Ch02 door E(8,15)
                case 2: gx = 16; gy = 7; break;  // Shows Portal 1(14,8), Portal 2(16,7), valve ^(18,6), and Ch03 door E(18,5)
                case 3: gx = 10; gy = 3; break;  // Shows water bridge M(10,4), spring o(10,3), inner water, and Ch04 door E(9,0)
                case 4: gx = 14; gy = 12; break; // Shows wet crate O(14,11), plate X(16,11), gate H(12,13), and Ch05 door
                case HiddenPalace: gx = HiddenX; gy = HiddenY; break;
                default: gx = 6; gy = 7; break;
            }
            return Room.Root.TransformPoint(Room.Cell(gy * Room.Level.Width + gx));
        }

        static string ChapterThemeTitle(int chapter)
        {
            if (chapter < 0 || chapter >= Campaign.Chapters.Length) return "";
            string raw = Campaign.Chapters[chapter];
            int slash = raw.IndexOf('/');
            string theme = slash >= 0 ? raw.Substring(slash + 1).Trim() : raw;
            return chapter < 5 ? $"第 {chapter + 1} 章 · {theme}" : $"EX · {theme}";
        }

        void PlayHubMusic()
        {
            var mix = AudioMixConfig.Current;
            gameObject.AddComponent<SceneMusic>().Play("Audio/HubUnderwaterPad",
                .8f * (mix != null ? mix.hubMusic : AudioMixConfig.DefaultHubMusicVolume));
        }

        void BuildStartMenu()
        {
            startMenuOpen = true;
            startMenuDismissing = false;
            titleMusic = gameObject.AddComponent<SceneMusic>();
            var mix = AudioMixConfig.Current;
            titleMusic.Play("Audio/Aquaria", .7f * (mix != null ? mix.hubMusic : AudioMixConfig.DefaultHubMusicVolume));
            hudGroup.gameObject.SetActive(false);
            RefreshGuideBeacon();
            UpdateSpatialGuidance();
            FocusCamera(world.position);
            view.orthographicSize = Mathf.Max(10.5f, 13.5f / view.aspect);

            var root = ForgeUi.Fill(ForgeUi.Node(hudCanvas, "TideTurn Start Menu"));
            startMenu = root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.AddComponent<Image>().color = new Color32(2, 6, 14, 255);

            var waterFill = ForgeUi.Node(root, "Water Base");
            waterFill.anchorMin = Vector2.zero;
            waterFill.anchorMax = new Vector2(1f, 0.2f);
            waterFill.offsetMin = waterFill.offsetMax = Vector2.zero;
            var waterFillImage = waterFill.gameObject.AddComponent<Image>();
            waterFillImage.color = new Color32(3, 13, 25, 255);
            waterFillImage.raycastTarget = false;
            startWaterBaseImage = waterFillImage;

            var frame = ForgeUi.Node(root, "Menu Layout");
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * .5f;
            frame.sizeDelta = new Vector2(1280, 720);
            var title = ForgeUi.Fill(ForgeUi.Node(frame, "Title Screen"));
            var titleColor = new Color32(18, 112, 119, 210);
            titleSubtitle = ForgeUi.Label(title, "TIDE TURN", 52, titleColor, TextAnchor.MiddleCenter, 240, 305, 800, 72);
            titleSubtitle.fontStyle = FontStyle.Bold;
            var waterTitle = ForgeUi.Fill(ForgeUi.Node(title, "Title Water View"));
            waterTitle.gameObject.AddComponent<RawImage>();
            startTitleWater = waterTitle.gameObject.AddComponent<StartTitleWaterView>();
            float langX = WebRuntimeBridge.IsWeChatMiniGame ? 960 : 1116;
            languageButton = (RectTransform)ForgeUi.Button(title, "English", 19, Control, Paper,
                langX, 30, 132, 44, LocalizedLabel.Toggle).transform;

            var startBtn = ForgeUi.Button(title, "开始游戏", 28, new Color32(26, 118, 128, 245), Color.white,
                480, 562, 320, 68, EnterFromStartMenu);
            startGameButtonGroup = startBtn.gameObject.AddComponent<CanvasGroup>();
            var startOutline = startBtn.gameObject.AddComponent<Outline>();
            startOutline.effectColor = new Color32(142, 252, 244, 190);
            startOutline.effectDistance = new Vector2(2f, -2f);
            var startLabel = startBtn.GetComponentInChildren<Text>();
            if (startLabel != null) startLabel.fontStyle = FontStyle.Bold;

            titlePrompt = ForgeUi.Label(title, WebRuntimeBridge.UseTouchControls ? "点击开始游戏或轻触屏幕继续" : "点击开始游戏或按任意键继续", 20, Color.white,
                TextAnchor.MiddleCenter, 320, 644, 640, 40);
        }

        void EnterFromStartMenu()
        {
            if (!startMenuOpen || startMenuDismissing || !startMenu.interactable || WaterFx.Busy) return;
            titleMusic.FadeOut();
            startMenuDismissing = true;
            startMenuAccepted = true;
            startMenu.interactable = startMenu.blocksRaycasts = false;
            EventSystem.current?.SetSelectedGameObject(null);
            StartCoroutine(FadeStartMenu());
        }

        IEnumerator PlayOpeningCue(float seconds)
        {
            openingCueActive = true;
            SelectTarget(0, userInitiated: true);
            fishIsIdle = fishOnceActive = true;
            fishOnceClock = 0f;
            Vector2 firstGate = Room.Root.TransformPoint(Room.Cell(PalaceCell(0)));
            StartCoroutine(PlaySoftRipple(firstGate, 2.2f, 1.25f));
            yield return new WaitForSecondsRealtime(seconds);
            openingCueActive = false;
            RefreshGuideBeacon();
        }

        IEnumerator FadeStartMenu()
        {
            const float waterFadeOutSeconds = .35f;
            const float sceneFadeInSeconds = .55f;
            const float panoramaHoldSeconds = .85f;
            CanvasGroup menu = startMenu;
            RawImage waterRaw = startTitleWater != null ? startTitleWater.GetComponent<RawImage>() : null;
            bool playOpening = GameSession.NeedsOpening;
            CutsceneOverlay openingCutscene = playOpening
                ? CutsceneOverlay.Create(CutsceneOverlay.OpeningVideoRelativePath)
                : null;
            openingCutscene?.BeginPrepare();

            if (startTitleWater != null) startTitleWater.TriggerFlowDown();
            Color subStart = titleSubtitle != null ? titleSubtitle.color : Color.clear;
            Color promptStart = titlePrompt != null ? titlePrompt.color : Color.clear;

            // 1. Wait until all title water droplets have completely fallen into the water.
            for (float t = 0f; t < 1.8f; t += Time.unscaledDeltaTime)
            {
                float textFade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.28f));
                if (titleSubtitle != null)
                    titleSubtitle.color = new Color(subStart.r, subStart.g, subStart.b, subStart.a * textFade);
                if (titlePrompt != null)
                    titlePrompt.color = new Color(promptStart.r, promptStart.g, promptStart.b, promptStart.a * textFade);
                if (startGameButtonGroup != null)
                    startGameButtonGroup.alpha = textFade;
                if (t >= 0.55f && (startTitleWater == null || startTitleWater.IsFlowComplete))
                    break;
                yield return null;
            }
            if (titleSubtitle != null) titleSubtitle.color = new Color(subStart.r, subStart.g, subStart.b, 0f);
            if (titlePrompt != null) titlePrompt.color = new Color(promptStart.r, promptStart.g, promptStart.b, 0f);
            if (startGameButtonGroup != null) startGameButtonGroup.alpha = 0f;
            yield return new WaitForSecondsRealtime(0.15f);

            // 2. Fade out the water surface to pure dark before transitioning out.
            Color baseColor = startWaterBaseImage != null ? startWaterBaseImage.color : Color.clear;
            for (float t = 0f; t < waterFadeOutSeconds; t += Time.unscaledDeltaTime)
            {
                float a = 1f - Mathf.SmoothStep(0f, 1f, t / waterFadeOutSeconds);
                if (waterRaw != null) waterRaw.color = new Color(1f, 1f, 1f, a);
                if (startWaterBaseImage != null)
                    startWaterBaseImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * a);
                yield return null;
            }

            if (openingCutscene != null)
            {
                // 3a. Fresh save: play opening video, hold black, close-up belly-up wake-up, then pull back to hub.
                introActive = true;
                startMenuOverview = false;
                startMenuOpen = false;
                startMenuDismissing = false;
                startMenuClosedFrame = Time.frameCount;

                float playZoom = Mathf.Max(6.5f, 9.2f / view.aspect);
                float closeZoom = playZoom * 0.45f;
                var wakeFrames = FishArt.WakeUp();
                yield return openingCutscene.PlayAndReveal(
                    fadeInSeconds: 0.4f,
                    audioFadeInSeconds: 2.2f,
                    endFadeOutSeconds: 1.0f,
                    skipFadeOutSeconds: 0.35f,
                    blackHoldSeconds: 0.5f,
                    revealFadeSeconds: 0.75f,
                    allowSkip: true,
                    onBlackHoldEntered: () =>
                    {
                        GameSession.MarkOpeningSeen();
                        if (menu != null) Destroy(menu.gameObject);
                        fishFacing = FishFacing.Right;
                        fishWakingUp = true;
                        if (Room != null && Room.Fish != null && wakeFrames != null && wakeFrames.Length > 0 && wakeFrames[0] != null)
                            Room.Fish.sprite = wakeFrames[0];
                        FocusCamera(CameraTarget());
                        view.orthographicSize = closeZoom;
                        cameraVelocity = Vector2.zero;
                        SetOpeningMatte(1f);
                        PlayHubMusic();
                    });

                yield return PlayFishWakeUpCloseup(wakeFrames, closeZoom, playZoom);
                introActive = false;
                startMenuClosedFrame = Time.frameCount;
                StartCoroutine(ShowOpeningSubtitleSequence());
            }
            else
            {
                // 3b. Returning save: fade into the hub panoramic overview, then zoom to the fish.
                startMenuOverview = true;
                startMenuOpen = false;
                startMenuDismissing = false;
                startMenuClosedFrame = Time.frameCount;
                FocusCamera(world.position);
                view.orthographicSize = Mathf.Max(10.5f, 13.5f / view.aspect);
                PlayHubMusic();

                for (float t = 0f; t < sceneFadeInSeconds; t += Time.unscaledDeltaTime)
                {
                    menu.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / sceneFadeInSeconds);
                    yield return null;
                }
                Destroy(menu.gameObject);

                // 4. Hold panoramic view briefly, then return to the fish perspective.
                yield return new WaitForSecondsRealtime(panoramaHoldSeconds);
                startMenuOverview = false;
            }

            hudGroup.gameObject.SetActive(true);
            hudGroup.alpha = 0f;
            if (GameSession.LevelsCleared <= 0 && !GameSession.NeedsTutorial)
                StartCoroutine(PlayOpeningCue(2.6f));
            RefreshGuideBeacon();

            const float hudFadeSeconds = .35f;
            for (float t = 0f; t < hudFadeSeconds; t += Time.unscaledDeltaTime)
            {
                hudGroup.alpha = Mathf.SmoothStep(0f, 1f, t / hudFadeSeconds);
                yield return null;
            }
            hudGroup.alpha = 1f;
        }

        void SetOpeningMatte(float amount)
        {
            if (upperMatte == null || lowerMatte == null) return;
            float height = 80f * Mathf.Clamp01(amount);
            upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0f, height);
        }

        IEnumerator PlayFishWakeUpCloseup(Sprite[] wakeFrames, float closeZoom, float playZoom)
        {
            // Brief unconscious hold after black veil lifts so the belly-up pose reads clearly.
            yield return new WaitForSecondsRealtime(0.15f);

            bool hasWakeArt = wakeFrames != null && wakeFrames.Length > 0 && wakeFrames[0] != null;
            bool flipFxTriggered = false;

            if (hasWakeArt && Room != null && Room.Fish != null)
            {
                // Frame 0 was already shown during veil fade-in; advance cleanly from frame 1 through the last frame.
                float elapsed = FishArt.WakeUpSeconds.Length > 0 ? FishArt.WakeUpSeconds[0] : 0f;
                float total = FishArt.WakeUpTotalSeconds;
                while (elapsed < total)
                {
                    int idx = Mathf.Clamp(FishArt.OnceFrameAt(elapsed, FishArt.WakeUpSeconds), 0, wakeFrames.Length - 1);
                    if (wakeFrames[idx] != null) Room.Fish.sprite = wakeFrames[idx];
                    if (!flipFxTriggered && idx >= FishArt.WakeUpFlipFrame)
                    {
                        flipFxTriggered = true;
                        Vector3 fishPos = Room.Fish.transform.position;
                        SpawnHubFishRipple(fishPos, FishUnderwaterFx.SplashRippleColor, 0.9f, 0.78f, 1.65f);
                        StartCoroutine(PlaySoftRipple(fishPos, 2.0f, 1.15f));
                        PlaySplash(stopPrevious: false);
                    }
                    FocusCamera(CameraTarget());
                    view.orthographicSize = closeZoom;
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }

                var finalFrame = wakeFrames[wakeFrames.Length - 1];
                if (finalFrame != null) Room.Fish.sprite = finalFrame;
            }
            else if (Room != null && Room.Fish != null)
            {
                Vector3 fishPos = Room.Fish.transform.position;
                SpawnHubFishRipple(fishPos, FishUnderwaterFx.SplashRippleColor, 0.9f, 0.78f, 1.65f);
                StartCoroutine(PlaySoftRipple(fishPos, 2.0f, 1.15f));
                PlaySplash(stopPrevious: false);
            }

            // Keep hovering smoothly on idle_right frames while holding & pulling back (introActive stays true until done).
            var idleRight = fishIdle[(int)FishFacing.Right];
            fishIdleAnim = 0f;
            fishOnceActive = false;
            fishOnceClock = 0f;
            ResetHallFishOnce();

            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                fishIdleAnim += Time.unscaledDeltaTime;
                if (Room != null && Room.Fish != null && idleRight != null && idleRight.Length > 0)
                    Room.Fish.sprite = idleRight[FishArt.IdleFrameAt(fishIdleAnim)];
                FocusCamera(CameraTarget());
                view.orthographicSize = closeZoom;
                yield return null;
            }

            // Smoothly pull back from close-up to normal hub framing and retract cinematic mattes.
            const float pullBackSeconds = 1.1f;
            for (float t = 0f; t < pullBackSeconds; t += Time.unscaledDeltaTime)
            {
                fishIdleAnim += Time.unscaledDeltaTime;
                if (Room != null && Room.Fish != null && idleRight != null && idleRight.Length > 0)
                    Room.Fish.sprite = idleRight[FishArt.IdleFrameAt(fishIdleAnim)];
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / pullBackSeconds));
                FocusCamera(CameraTarget());
                view.orthographicSize = Mathf.Lerp(closeZoom, playZoom, k);
                SetOpeningMatte(1f - k);
                yield return null;
            }

            FocusCamera(CameraTarget());
            view.orthographicSize = playZoom;
            SetOpeningMatte(0f);
            cameraVelocity = Vector2.zero;
            fishIsIdle = true;
            fishWakingUp = false;
        }

        bool ShouldDismissOpeningSubtitle() =>
            !GameSession.NeedsTutorial ||
            Room == null ||
            Room.State.Fish == TutorialWaterCell ||
            passageFocus != null ||
            WaterFx.Busy;

        IEnumerator ShowOpeningSubtitleSequence()
        {
            if (hudCanvas == null) yield break;

            var overlay = StorySubtitleOverlay.Create(hudCanvas);
            var lines = new[]
            {
                new StorySubtitleOverlay.Line(
                    "潮退了，五座宫殿的水道也断了",
                    holdSeconds: 3.0f,
                    textColor: new Color32(244, 251, 255, 255),
                    accentColor: new Color32(103, 225, 203, 185)),
                new StorySubtitleOverlay.Line(
                    prefix: WebRuntimeBridge.UseTouchControls ? "点" : "按",
                    keycapIndex: 3,
                    keycapKey: Key.W,
                    suffix: "向上游进第00章",
                    holdSeconds: 4.5f,
                    textColor: new Color32(255, 245, 212, 255),
                    accentColor: new Color32(246, 204, 128, 215)),
            };
            yield return overlay.PlaySequence(lines, ShouldDismissOpeningSubtitle);
        }

        bool ShouldDismissTutorialReturnSubtitle() =>
            Room == null ||
            passageFocus != null ||
            WaterFx.Busy ||
            PalaceAt(Room.State.Fish) >= 0;

        IEnumerator ShowTutorialReturnSubtitle()
        {
            if (hudCanvas == null) yield break;
            while (WaterFx.Busy) yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            if (ShouldDismissTutorialReturnSubtitle()) yield break;

            var overlay = StorySubtitleOverlay.Create(hudCanvas);
            var lines = new[]
            {
                new StorySubtitleOverlay.Line(
                    "向左游进第01章，唤醒五座宫殿的潮水",
                    holdSeconds: 4.2f,
                    textColor: new Color32(244, 251, 255, 255),
                    accentColor: new Color32(103, 225, 203, 205)),
            };
            StartRippleRouteCue(0);
            yield return overlay.PlaySequence(lines, ShouldDismissTutorialReturnSubtitle);
        }

        IEnumerator HiddenClearFinaleRoutine()
        {
            if (Room == null || view == null) yield break;

            introActive = true;
            CancelUndoHold();
            if (hudGroup != null)
            {
                hudGroup.alpha = 0f;
                hudGroup.interactable = false;
                hudGroup.blocksRaycasts = false;
            }

            Vector2 centerPos = Room.Root.TransformPoint(Room.Cell(HiddenCell));
            Vector2 wideTarget = Room.Root != null ? (Vector2)Room.Root.position : (world != null ? (Vector2)world.position : Vector2.zero);
            float playZoom = Mathf.Max(6.5f, 9.2f / Mathf.Max(.5f, view.aspect));
            float wideZoom = Mathf.Max(12.4f, 14.8f / Mathf.Max(.5f, view.aspect));

            // Prepare floor-seepage reveal: keep exact water cells from before entering the seaweed visible,
            // and hide all other newly flooded cells at full 1:1 size (transparent & slightly sunken).
            var preFloodCells = savedHiddenEntryWaterCells != null && savedHiddenEntryWaterCells.Length > 0
                ? new HashSet<int>(savedHiddenEntryWaterCells)
                : null;
            savedHiddenEntryWaterCells = null;
            var floodTiles = new List<(int WaterIndex, float Delay, Vector2 BaseLocal)>();
            if (IsHubFlooded && Room.Water != null && Room.State != null)
            {
                int w = Room.Level.Width;
                float maxDist = 1f;
                var raw = new List<(int WaterIndex, int X, int Y, float Dist, Vector2 BaseLocal)>();
                for (int i = 0; i < Room.Water.Length && i < Room.State.Water.Length; i++)
                {
                    int cell = Room.State.Water[i];
                    if (cell < 0) continue;
                    bool wasWaterBefore = preFloodCells != null
                        ? preFloodCells.Contains(cell)
                        : WasPreFloodWaterCell(cell);
                    if (wasWaterBefore) continue;
                    int x = cell % w;
                    int y = cell / w;
                    float dist = Mathf.Sqrt((x - HiddenX) * (x - HiddenX) + (y - HiddenY) * (y - HiddenY));
                    if (dist > maxDist) maxDist = dist;
                    var drop = Room.Water[i];
                    if (drop == null) continue;
                    Vector2 baseLocal = Room.Cell(cell);
                    raw.Add((i, x, y, dist, baseLocal));
                    Size(drop, 1f);
                    drop.transform.localPosition = baseLocal + new Vector2(0f, -.08f);
                    var c = drop.color;
                    c.a = 0f;
                    drop.color = c;
                }
                foreach (var item in raw)
                {
                    float jitter = ((item.X * 13 + item.Y * 29) & 7) * .045f;
                    float delay = (item.Dist / maxDist) * 1.35f + jitter;
                    floodTiles.Add((item.WaterIndex, delay, item.BaseLocal));
                }
                floodTiles.Sort((a, b) => a.Delay.CompareTo(b.Delay));
            }

            FocusCamera(centerPos);
            view.orthographicSize = playZoom * .94f;

            while (WaterFx.Busy) yield return null;

            Sprite glow = GetSoftGlowSprite();
            Vector2 orbStart = centerPos + new Vector2(0f, .06f);
            Vector2 orbHover = centerPos + new Vector2(0f, .62f);
            var outerHalo = SpawnFxSprite("FinaleWarmHalo", orbStart, glow, .30f, FishSortingOrder + 3);
            var innerCore = SpawnFxSprite("FinaleWarmCore", orbStart, glow, .14f, FishSortingOrder + 4);
            outerHalo.color = new Color(1f, .86f, .46f, 0f);
            innerCore.color = new Color(1f, .98f, .86f, 0f);

            var chime = Resources.Load<AudioClip>("Audio/VibraphoneTriad");
            if (chime != null && splashSource != null)
            {
                var mix = AudioMixConfig.Current;
                float sfxVol = (mix != null ? mix.masterSfx : 1f) * AudioMixConfig.EffectsVolume;
                splashSource.PlayOneShot(chime, .42f * sfxVol);
            }
            StartCoroutine(PlaySoftRipple(centerPos, 2.25f, 1.15f));

            bool skipped = false;
            float elapsed = 0f;
            bool SkipPressed() =>
                elapsed >= .80f &&
                (MobileControls.Tapped || Keyboard.current?.anyKey.wasPressedThisFrame == true ||
                 Mouse.current?.leftButton.wasPressedThisFrame == true);

            // Beat 1 (0.0s - 1.6s): Warm golden light rises from the seaweed and hovers serenely over the fish.
            const float beat1Duration = 1.60f;
            for (float t = 0f; t < beat1Duration; t += Time.unscaledDeltaTime)
            {
                elapsed += Time.unscaledDeltaTime;
                if (SkipPressed()) { skipped = true; break; }
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / beat1Duration));
                float pulse = 1f + .08f * Mathf.Sin(elapsed * 5.2f);
                Vector2 orbPos = Vector2.Lerp(orbStart, orbHover, k);
                outerHalo.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                innerCore.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                Size(outerHalo, Mathf.Lerp(.30f, 1.45f, k) * pulse);
                Size(innerCore, Mathf.Lerp(.14f, .46f, k) * pulse);
                outerHalo.color = new Color(1f, .87f, .48f, Mathf.Lerp(0f, .58f, k));
                innerCore.color = new Color(1f, .98f, .86f, Mathf.Lerp(0f, .94f, k));
                if (upperMatte != null && lowerMatte != null)
                    upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0f, 86f * k);
                FocusCamera(centerPos);
                view.orthographicSize = Mathf.Lerp(playZoom * .94f, playZoom, k);
                yield return null;
            }

            // Beat 2 (1.6s - 5.0s): Smoothly pull camera out to the full lit-up hall while showing「潮回来了。」.
            bool subtitleCancelled = false;
            Coroutine subtitleRoutine = null;
            if (!skipped && hudCanvas != null)
            {
                var overlay = StorySubtitleOverlay.Create(hudCanvas);
                var lines = new[]
                {
                    new StorySubtitleOverlay.Line(
                        "潮回来了。",
                        holdSeconds: 2.6f,
                        textColor: new Color32(252, 244, 214, 255),
                        accentColor: new Color32(246, 204, 128, 215)),
                };
                subtitleRoutine = StartCoroutine(overlay.PlaySequence(lines, () => subtitleCancelled || Room == null));
            }

            const float beat2Duration = 3.40f;
            const float seepStart = .18f;
            const float tileFadeDuration = .72f;
            float nextWaveSplashAt = .35f;
            var rippleIndices = new List<int>();
            if (floodTiles.Count > 0)
            {
                int rippleCount = Mathf.Min(18, floodTiles.Count);
                for (int r = 0; r < rippleCount; r++)
                {
                    int pick = Mathf.Clamp((r * floodTiles.Count) / rippleCount + (floodTiles.Count / (rippleCount * 2)),
                        0, floodTiles.Count - 1);
                    rippleIndices.Add(pick);
                }
            }
            int nextRippleSlot = 0;
            if (!skipped)
            {
                for (float t = 0f; t < beat2Duration; t += Time.unscaledDeltaTime)
                {
                    elapsed += Time.unscaledDeltaTime;
                    if (SkipPressed()) { skipped = true; subtitleCancelled = true; break; }
                    float zoomK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.2f));
                    float pulse = 1f + .09f * Mathf.Sin(elapsed * 4.4f);
                    float bob = .06f * Mathf.Sin(elapsed * 2.2f);
                    Vector2 orbPos = orbHover + new Vector2(0f, bob);
                    outerHalo.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                    innerCore.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                    Size(outerHalo, 1.45f * pulse);
                    Size(innerCore, .46f * pulse);
                    outerHalo.color = new Color(1f, .87f, .48f, .58f);
                    innerCore.color = new Color(1f, .98f, .86f, .94f);
                    FocusCamera(Vector2.Lerp(centerPos, wideTarget, zoomK));
                    view.orthographicSize = Mathf.Lerp(playZoom, wideZoom, zoomK);

                    // Water seeps gently up from the original stone floor with scattered soft ripples.
                    if (floodTiles.Count > 0 && t >= seepStart)
                    {
                        if (t >= nextWaveSplashAt && t < seepStart + 2.1f)
                        {
                            PlaySplash();
                            nextWaveSplashAt = t + .65f;
                        }
                        while (nextRippleSlot < rippleIndices.Count)
                        {
                            var pick = floodTiles[rippleIndices[nextRippleSlot]];
                            if (t < seepStart + pick.Delay + .10f) break;
                            Vector2 worldAt = Room.Root.TransformPoint(pick.BaseLocal);
                            float rippleSize = .74f + (nextRippleSlot % 4) * .13f;
                            StartCoroutine(PlaySoftRipple(worldAt, rippleSize, .70f));
                            nextRippleSlot++;
                        }
                        for (int i = 0; i < floodTiles.Count; i++)
                        {
                            var entry = floodTiles[i];
                            var drop = Room.Water[entry.WaterIndex];
                            if (drop == null) continue;
                            float localK = Mathf.Clamp01((t - (seepStart + entry.Delay)) / tileFadeDuration);
                            if (localK <= 0f) continue;
                            float ease = Mathf.SmoothStep(0f, 1f, localK);
                            drop.transform.localPosition = entry.BaseLocal + new Vector2(0f, -.08f * (1f - ease));
                            Color tint = HubWaterTint(true);
                            tint.a *= ease;
                            drop.color = tint;
                        }
                    }

                    yield return null;
                }
            }

            // Beat 3 (5.0s - 6.2s): Golden light settles gently back into the seaweed; camera & HUD return.
            const float beat3Duration = 1.20f;
            if (!skipped)
            {
                Vector2 returnTarget = CameraTarget();
                Vector2 fromPos = view.transform.position;
                float fromZoom = view.orthographicSize;
                for (float t = 0f; t < beat3Duration; t += Time.unscaledDeltaTime)
                {
                    elapsed += Time.unscaledDeltaTime;
                    if (SkipPressed()) { skipped = true; subtitleCancelled = true; break; }
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / beat3Duration));
                    Vector2 orbPos = Vector2.Lerp(orbHover, orbStart, k);
                    outerHalo.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                    innerCore.transform.position = new Vector3(orbPos.x, orbPos.y, 0f);
                    Size(outerHalo, Mathf.Lerp(1.45f, .28f, k));
                    Size(innerCore, Mathf.Lerp(.46f, .10f, k));
                    outerHalo.color = new Color(1f, .87f, .48f, .58f * (1f - k));
                    innerCore.color = new Color(1f, .98f, .86f, .94f * (1f - k));
                    if (upperMatte != null && lowerMatte != null)
                        upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0f, 86f * (1f - k));
                    if (hudGroup != null) hudGroup.alpha = k;
                    FocusCamera(Vector2.Lerp(fromPos, returnTarget, k));
                    view.orthographicSize = Mathf.Lerp(fromZoom, playZoom, k);
                    yield return null;
                }
            }

            subtitleCancelled = true;
            for (int i = 0; i < floodTiles.Count; i++)
            {
                var entry = floodTiles[i];
                var drop = Room.Water[entry.WaterIndex];
                if (drop == null) continue;
                drop.transform.localPosition = entry.BaseLocal;
                Size(drop, 1f);
                drop.color = HubWaterTint(true);
            }
            if (outerHalo != null) Destroy(outerHalo.gameObject);
            if (innerCore != null) Destroy(innerCore.gameObject);
            if (upperMatte != null && lowerMatte != null)
                upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = Vector2.zero;
            FocusCamera(CameraTarget());
            view.orthographicSize = playZoom;
            if (hudGroup != null)
            {
                hudGroup.alpha = 1f;
                hudGroup.interactable = true;
                hudGroup.blocksRaycasts = true;
            }
            if (status != null)
                LocalizedLabel.Set(status, "潮已归来。可随时在潮汐大厅重游任意章节。");
            introActive = false;
            RefreshGuideBeacon();
        }

        bool ShouldDismissChapterGuideSubtitle(int nextTarget) =>
            Room == null ||
            passageFocus != null ||
            WaterFx.Busy ||
            (nextTarget == HiddenPalace
                ? Room.State.Fish == HiddenCell
                : nextTarget >= 0 && PalaceAt(Room.State.Fish) == nextTarget);

        static StorySubtitleOverlay.Line BuildChapterPuzzleGuideLine(int nextTarget)
        {
            var guideText = new Color32(255, 245, 212, 255);
            var guideAccent = new Color32(246, 204, 128, 215);
            switch (nextTarget)
            {
                case 0:
                    return new StorySubtitleOverlay.Line(
                        "沿左下静水游到门前进入第01章",
                        holdSeconds: 4.4f, textColor: guideText, accentColor: guideAccent);
                case 1:
                    return new StorySubtitleOverlay.Line(
                        prefix: WebRuntimeBridge.UseTouchControls ? "游到南侧大门附近，点" : "游到南侧大门附近，按",
                        keycapIndex: 1,
                        keycapKey: Key.E,
                        suffix: "旋转房间让水压住按钮打开闸门",
                        holdSeconds: 6.2f, textColor: guideText, accentColor: guideAccent);
                case 2:
                    return new StorySubtitleOverlay.Line(
                        prefix: WebRuntimeBridge.UseTouchControls ? "对准东侧传送门点" : "对准东侧传送门按",
                        keycapIndex: 1,
                        keycapKey: Key.E,
                        suffix: "乘着水传送过去",
                        holdSeconds: 6.0f, textColor: guideText, accentColor: guideAccent);
                case 3:
                    return new StorySubtitleOverlay.Line(
                        "那里有一座桥，顺着桥游过去",
                        holdSeconds: 6.0f, textColor: guideText, accentColor: guideAccent);
                case 4:
                    return new StorySubtitleOverlay.Line(
                        "推一推东南侧木箱，打开闸门",
                        holdSeconds: 6.0f, textColor: guideText, accentColor: guideAccent);
                case HiddenPalace:
                    return new StorySubtitleOverlay.Line(
                        "大厅中央的金色海草亮了，游过去看看吧",
                        holdSeconds: 4.6f, textColor: guideText, accentColor: guideAccent);
                default:
                    return new StorySubtitleOverlay.Line(
                        "继续探索潮汐大厅的其余宫殿",
                        holdSeconds: 4.0f, textColor: guideText, accentColor: guideAccent);
            }
        }

        static string ChapterClearLeadCopy(int clearedChapter, int nextTarget)
        {
            if (nextTarget == HiddenPalace)
                return "五座宫殿的潮水都醒了";
            if (clearedChapter == 0 && nextTarget == 1)
                return "第一道潮水醒了——往南去第02章";
            if (clearedChapter == 1 && nextTarget == 2)
                return "第二座宫殿亮了——往东去第03章";
            if (clearedChapter == 2 && nextTarget == 3)
                return "第三道水道通了——往北去第04章";
            if (clearedChapter == 3 && nextTarget == 4)
                return "只剩最后一座宫殿——往东南去第05章";
            return $"第 {clearedChapter + 1:00} 章的潮水醒了——前往第 {nextTarget + 1:00} 章";
        }

        IEnumerator ShowChapterClearGuideSubtitle(int clearedChapter, int nextTarget)
        {
            if (hudCanvas == null || nextTarget < 0) yield break;
            if (ShouldDismissChapterGuideSubtitle(nextTarget)) yield break;

            var overlay = StorySubtitleOverlay.Create(hudCanvas);
            var lines = new[]
            {
                new StorySubtitleOverlay.Line(
                    ChapterClearLeadCopy(clearedChapter, nextTarget),
                    holdSeconds: 2.6f,
                    textColor: new Color32(244, 251, 255, 255),
                    accentColor: new Color32(103, 225, 203, 195)),
                BuildChapterPuzzleGuideLine(nextTarget),
            };
            yield return overlay.PlaySequence(lines, () => ShouldDismissChapterGuideSubtitle(nextTarget));
        }

        void StartRippleRouteCue(int target)
        {
            if (Room == null || target < 0) return;
            if (rippleRouteRoutine != null) StopCoroutine(rippleRouteRoutine);
            rippleRouteRoutine = StartCoroutine(RippleRouteCueRoutine(target));
        }

        Vector2Int[] RippleWaypointsFor(int target)
        {
            int fx = Room != null ? Room.State.Fish % Room.Level.Width : 6;
            int fy = Room != null ? Room.State.Fish / Room.Level.Width : 7;
            switch (target)
            {
                case 0:
                    return new[] { new Vector2Int(6, 7), new Vector2Int(6, 8), new Vector2Int(4, 8), new Vector2Int(2, 8), new Vector2Int(2, 7) };
                case 1:
                    if (Room != null && Room.State.Gate)
                        return new[] { new Vector2Int(8, 12), new Vector2Int(8, 13), new Vector2Int(8, 14) };
                    return new[] { new Vector2Int(6, 8), new Vector2Int(9, 8), new Vector2Int(9, 10), new Vector2Int(7, 11), new Vector2Int(8, 13) };
                case 2:
                    if (fx >= 16)
                        return new[] { new Vector2Int(17, 7), new Vector2Int(18, 6), new Vector2Int(18, 5) };
                    return new[] { new Vector2Int(9, 10), new Vector2Int(9, 8), new Vector2Int(12, 8), new Vector2Int(14, 8), new Vector2Int(16, 7), new Vector2Int(18, 6), new Vector2Int(18, 5) };
                case 3:
                    if (fy <= 3)
                        return new[] { new Vector2Int(10, 2), new Vector2Int(10, 1), new Vector2Int(9, 0) };
                    return new[] { new Vector2Int(8, 7), new Vector2Int(10, 7), new Vector2Int(10, 5), new Vector2Int(10, 4), new Vector2Int(10, 3), new Vector2Int(9, 0) };
                case 4:
                    if (Room != null && Room.State.PlateGate)
                        return new[] { new Vector2Int(12, 12), new Vector2Int(12, 13), new Vector2Int(12, 15) };
                    return new[] { new Vector2Int(9, 8), new Vector2Int(9, 11), new Vector2Int(12, 11), new Vector2Int(14, 11), new Vector2Int(16, 11), new Vector2Int(12, 13) };
                case HiddenPalace:
                    return new[] { new Vector2Int(9, 9), new Vector2Int(10, 9), new Vector2Int(10, 9) };
                default:
                    return Array.Empty<Vector2Int>();
            }
        }

        IEnumerator RippleRouteCueRoutine(int target)
        {
            var points = RippleWaypointsFor(target);
            if (points == null || points.Length == 0 || Room == null || Room.Root == null)
            {
                rippleRouteRoutine = null;
                yield break;
            }

            for (int i = 0; i < points.Length; i++)
            {
                if (Room == null || Room.Root == null || dying || passageFocus != null || WaterFx.Busy)
                    break;

                bool final = i == points.Length - 1;
                var pt = points[i];
                int cell = pt.y * Room.Level.Width + pt.x;
                Vector2 worldPos = Room.Root.TransformPoint(Room.Cell(cell));
                StartCoroutine(PlaySoftRipple(worldPos, final ? 2.15f : 1.45f, final ? 1.05f : 0.68f));
                SpawnHubFishRipple(worldPos, FishUnderwaterFx.IdleRippleColor, final ? 0.95f : 0.68f, 0.72f, final ? 1.55f : 1.25f);

                if (!final)
                    yield return new WaitForSecondsRealtime(0.24f);
            }
            rippleRouteRoutine = null;
        }

        void UpdateTutorialMoveKey()
        {
            if (tutorialMoveKey == null) return;
            bool show = GameSession.NeedsTutorial && !startMenuOpen && !startMenuOverview && !introActive && !overview &&
                !dying && !WaterFx.Busy && pausePanel?.IsOpen != true && Room.State.Fish != TutorialWaterCell;
            tutorialMoveKey.gameObject.SetActive(show);
            if (!show) return;

            var canvas = (RectTransform)hudCanvas;
            Vector3 hintPosition = Room.Fish.transform.position + new Vector3(.92f, -.12f, 0f);
            Vector2 screen = view.WorldToScreenPoint(hintPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var anchor);
            tutorialMoveKey.rectTransform.anchoredPosition = anchor;
            bool pressed = Keyboard.current?.wKey.isPressed == true;
            float pulse = pressed ? 0f : .5f - .5f * Mathf.Cos(Time.unscaledTime * 4.5f);
            TutorialKeycaps.SetAdaptiveFrame(tutorialMoveKey, 3, pressed);
            tutorialMoveKey.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.16f, pulse);
            TutorialKeycaps.TintAdaptive(tutorialMoveKey, new Color(1f, 1f, 1f, pressed ? 1f : Mathf.Lerp(.72f, 1f, pulse)));
        }

        void ClearHubRotatePrompt()
        {
            if (rotatePromptRoutine != null)
            {
                StopCoroutine(rotatePromptRoutine);
                rotatePromptRoutine = null;
            }
            hubRotateKeyIndex = -1;
            hubRotateKeyCode = Key.None;
            hubRotateKeyFade = 0f;
            if (hubRotateKey != null) hubRotateKey.gameObject.SetActive(false);
        }

        bool IsInChapterRotationZone(int target, Position state)
        {
            if (Room == null || state == null) return false;
            int fx = state.Fish % Room.Level.Width;
            int fy = state.Fish / Room.Level.Width;
            switch (target)
            {
                case 1:
                    // Chapter 02: south shaft by timed sensor s(7,11) & gate D(8,13).
                    return fx >= 7 && fx <= 10 && fy >= 9 && fy <= 13;
                case 2:
                    // Chapter 03: east portal 1(14,8) approach and post-portal 2(16,7) valve corridor.
                    return (fx >= 9 && fx <= 15 && fy >= 7 && fy <= 11) ||
                           (fx >= 16 && fx <= 19 && fy >= 6 && fy <= 8);
                case 3:
                    // Chapter 04: past water bridge M(10,4) on spring o(10,3) & inner chamber.
                    return fx >= 8 && fx <= 11 && fy >= 0 && fy <= 4;
                case 4:
                    // Chapter 05: southeast wet-crate track & heavy gate H(12,13) corridor.
                    return fx >= 9 && fx <= 17 && fy >= 9 && fy <= 14;
                default:
                    return false;
            }
        }

        void ScheduleHubRotatePrompt()
        {
            ClearHubRotatePrompt();
            if (hubRotateKey == null || Room == null || Room.State == null || Room.Dead) return;
            if (GameSession.NeedsTutorial || startMenuOpen || startMenuOverview || introActive || overview || dying) return;

            int target = ResolveGuideTarget();
            if (target < 1 || target >= Palaces.Length) return;
            if (PalaceAt(Room.State.Fish) == target || AvailablePalace() != NoPalace) return;
            if (!IsInChapterRotationZone(target, Room.State)) return;
            if (TryFindHubPushCratePrompt(out _, out _, out _)) return;

            int targetExit = PalaceDoorstepCell(target);
            if (!string.IsNullOrEmpty(FindSwimRoute(Room.Level, Room.State, targetExit))) return;

            if (!TryResolveDirectHubRotation(target, Room.State, out int keyIndex, out Key keyCode))
                return;

            rotatePromptRoutine = StartCoroutine(DelayHubRotatePromptRoutine(target, Room.State, keyIndex, keyCode));
        }

        bool TryRotateTowardTurn(Position state, int desiredTurn, out int keyIndex, out Key keyCode)
        {
            keyIndex = -1;
            keyCode = Key.None;
            if (Room == null || state == null) return false;
            int cwDelta = (desiredTurn - state.Turn + 4) % 4;
            if (cwDelta == 0) return false;

            Move primary = cwDelta == 3 ? Move.TurnLeft : Move.Turn;
            Move secondary = primary == Move.TurnLeft ? Move.Turn : Move.TurnLeft;

            if (IsSafeTurnMove(state, primary))
                return MapTurnMove(primary, out keyIndex, out keyCode);
            if (cwDelta == 2 && IsSafeTurnMove(state, secondary))
                return MapTurnMove(secondary, out keyIndex, out keyCode);
            return false;
        }

        bool IsSafeTurnMove(Position state, Move move)
        {
            var next = Puzzle.Apply(Room.Level, state, move, out _);
            return next != null && !Puzzle.OnGate(Room.Level, next);
        }

        static bool MapTurnMove(Move move, out int keyIndex, out Key keyCode)
        {
            if (move == Move.TurnLeft)
            {
                keyIndex = 0; // Q
                keyCode = Key.Q;
                return true;
            }
            if (move == Move.Turn)
            {
                keyIndex = 1; // E
                keyCode = Key.E;
                return true;
            }
            keyIndex = -1;
            keyCode = Key.None;
            return false;
        }

        bool TryResolveDirectHubRotation(int target, Position state, out int keyIndex, out Key keyCode)
        {
            keyIndex = -1;
            keyCode = Key.None;
            if (Room == null || state == null) return false;
            int w = Room.Level.Width;
            int fx = state.Fish % w;
            int fy = state.Fish / w;

            switch (target)
            {
                case 1:
                {
                    // Chapter 02: turn gravity Left (Turn=3) so shaft water presses sensor s(7,11) to open gate D(8,13);
                    // once Gate is open, turn gravity back Down (Turn=0) to drop through D(8,13) onto doorstep o(8,14).
                    if (!state.Gate)
                    {
                        var leftPos = Puzzle.Apply(Room.Level, state, Move.TurnLeft, out _);
                        if (leftPos != null && !Puzzle.OnGate(Room.Level, leftPos) && leftPos.Gate)
                            return MapTurnMove(Move.TurnLeft, out keyIndex, out keyCode);
                        var rightPos = Puzzle.Apply(Room.Level, state, Move.Turn, out _);
                        if (rightPos != null && !Puzzle.OnGate(Room.Level, rightPos) && rightPos.Gate)
                            return MapTurnMove(Move.Turn, out keyIndex, out keyCode);
                        return TryRotateTowardTurn(state, 3, out keyIndex, out keyCode);
                    }
                    return TryRotateTowardTurn(state, 0, out keyIndex, out keyCode);
                }

                case 2:
                {
                    // Chapter 03: before Portal 1(14,8), gravity Right (Turn=1) flows into Portal 1 -> 2(16,7);
                    // after Portal 2, gravity Right (Turn=1) reaches (18,7), then gravity Up (Turn=2) climbs valve ^(18,6) into E(18,5).
                    if (fx < 16)
                        return TryRotateTowardTurn(state, 1, out keyIndex, out keyCode);
                    if (fx < 18)
                        return TryRotateTowardTurn(state, 1, out keyIndex, out keyCode);
                    return TryRotateTowardTurn(state, 2, out keyIndex, out keyCode);
                }

                case 3:
                {
                    // Chapter 04: past water bridge M(10,4):
                    // on spring o(10,3) while (10,2) is dry -> gravity Down (Turn=0) summons inner water;
                    // at (10,2) -> gravity Up (Turn=2) lifts to (10,1);
                    // at (10,1) -> gravity Left (Turn=3) slides to (9,1);
                    // at (9,1) -> gravity Up (Turn=2) lifts into E(9,0).
                    int cell10_2 = 2 * w + 10;
                    if (fx == 10 && fy == 3)
                        return Array.IndexOf(state.Water, cell10_2) < 0
                            ? TryRotateTowardTurn(state, 0, out keyIndex, out keyCode)
                            : false;
                    if (fx == 10 && fy == 2)
                        return TryRotateTowardTurn(state, 2, out keyIndex, out keyCode);
                    if (fx == 10 && fy == 1)
                        return TryRotateTowardTurn(state, 3, out keyIndex, out keyCode);
                    if (fx == 9 && fy == 1)
                        return TryRotateTowardTurn(state, 2, out keyIndex, out keyCode);
                    return false;
                }

                case 4:
                {
                    // Chapter 05: after heavy plate X opens gate H(12,13), bring water back to x=12 (Turn=3) then Down (Turn=0) into E(12,15).
                    if (state.PlateGate)
                    {
                        if (fx > 12 && fy <= 11 && Array.IndexOf(state.Water, 11 * w + 12) < 0)
                            return TryRotateTowardTurn(state, 3, out keyIndex, out keyCode);
                        return TryRotateTowardTurn(state, 0, out keyIndex, out keyCode);
                    }
                    // Before opening H: if fish is near SE crate area but water isn't reaching the crate track at y=11, bring gravity Right/Down.
                    int crateLeft = 11 * w + 13;
                    if (Array.IndexOf(state.Water, crateLeft) < 0)
                        return TryRotateTowardTurn(state, state.Turn == 0 ? 1 : 0, out keyIndex, out keyCode);
                    return false;
                }

                default:
                    return false;
            }
        }

        IEnumerator DelayHubRotatePromptRoutine(int target, Position snapshot, int keyIndex, Key keyCode)
        {
            for (float waited = 0f; waited < RotatePromptDelaySeconds; waited += Time.unscaledDeltaTime)
            {
                if (Room == null || Room.State != snapshot || busy || dying || overview || introActive)
                {
                    rotatePromptRoutine = null;
                    yield break;
                }
                yield return null;
            }

            if (Room == null || Room.State != snapshot || busy || dying || overview || introActive ||
                ResolveGuideTarget() != target || AvailablePalace() != NoPalace ||
                TryFindHubPushCratePrompt(out _, out _, out _))
            {
                rotatePromptRoutine = null;
                yield break;
            }

            hubRotateKeyIndex = keyIndex;
            hubRotateKeyCode = keyCode;
            hubRotateKeyFade = 0f;
            rotatePromptRoutine = null;
        }

        void UpdateHubRotateKey()
        {
            if (hubRotateKey == null) return;
            bool show = hubRotateKeyIndex >= 0 &&
                !GameSession.NeedsTutorial && !startMenuOpen && !startMenuOverview && !introActive && !overview &&
                !busy && !dying && !respawning && !WaterFx.Busy && pausePanel?.IsOpen != true &&
                Room != null && Room.Fish != null && AvailablePalace() == NoPalace &&
                !TryFindHubPushCratePrompt(out _, out _, out _);
            hubRotateKey.gameObject.SetActive(show);
            if (!show) return;

            hubRotateKeyFade = Mathf.MoveTowards(hubRotateKeyFade, 1f, Time.unscaledDeltaTime / RotatePromptFadeSeconds);
            float fade = Mathf.SmoothStep(0f, 1f, hubRotateKeyFade);

            var canvas = (RectTransform)hudCanvas;
            Vector3 hintPosition = Room.Fish.transform.position + new Vector3(.92f, -.12f, 0f);
            Vector2 screen = view.WorldToScreenPoint(hintPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var anchor);
            hubRotateKey.rectTransform.anchoredPosition = anchor;

            bool pressed = hubRotateKeyCode != Key.None &&
                Keyboard.current != null && Keyboard.current[hubRotateKeyCode].isPressed;
            float pulse = pressed ? 0f : .5f - .5f * Mathf.Cos(Time.unscaledTime * 4.5f);
            TutorialKeycaps.SetAdaptiveFrame(hubRotateKey, hubRotateKeyIndex, pressed);
            hubRotateKey.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.16f, pulse);
            float alpha = (pressed ? 1f : Mathf.Lerp(.72f, 1f, pulse)) * fade;
            TutorialKeycaps.TintAdaptive(hubRotateKey, new Color(1f, 1f, 1f, alpha));
        }

        bool TryFindHubPushCratePrompt(out int crateCell, out int keyIndex, out Key keyCode)
        {
            crateCell = -1;
            keyIndex = -1;
            keyCode = Key.None;
            if (Room == null || Room.State == null || Room.Dead) return false;
            if (GameSession.NeedsTutorial || GameSession.IsChapterCleared(4) || Room.State.PlateGate) return false;

            int w = Room.Level.Width;
            int h = Room.Level.Height;
            int fishCell = Room.State.Fish;
            int fx = fishCell % w;
            int fy = fishCell / w;
            const int plateX = 16, plateY = 11;

            int bestScore = int.MinValue;
            Move[] moves = { Move.Up, Move.Right, Move.Down, Move.Left };
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };

            for (int i = 0; i < moves.Length; i++)
            {
                Move m = moves[i];
                int dir = ((int)m - Room.State.Turn + 4) % 4;
                int nx = fx + dx[dir];
                int ny = fy + dy[dir];
                if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                int step = ny * w + nx;
                if (!Room.State.HasBox(step) || Array.IndexOf(Room.State.Water, step) < 0) continue;

                var pushed = Puzzle.Apply(Room.Level, Room.State, m, out _);
                if (pushed == null || Puzzle.OnGate(Room.Level, pushed)) continue;

                // Score pushes that open PlateGate or move the crate closer to heavy plate X(16,11) highest.
                int beforeDist = Mathf.Abs(nx - plateX) + Mathf.Abs(ny - plateY);
                int afterDist = beforeDist;
                for (int b = 0; b < pushed.Boxes.Length; b++)
                {
                    int bx = pushed.Boxes[b] % w;
                    int by = pushed.Boxes[b] / w;
                    int d = Mathf.Abs(bx - plateX) + Mathf.Abs(by - plateY);
                    if (d < afterDist) afterDist = d;
                }
                int score = (pushed.PlateGate ? 100 : 0) + (beforeDist - afterDist) * 10;
                if (score <= bestScore) continue;

                bestScore = score;
                crateCell = step;
                switch (m)
                {
                    case Move.Up:    keyIndex = 3; keyCode = Key.W; break;
                    case Move.Left:  keyIndex = 4; keyCode = Key.A; break;
                    case Move.Down:  keyIndex = 5; keyCode = Key.S; break;
                    case Move.Right: keyIndex = 6; keyCode = Key.D; break;
                }
            }
            return crateCell >= 0 && keyIndex >= 0;
        }

        void UpdateHubCratePushKey()
        {
            if (hubCratePushKey == null) return;
            bool eligible = !startMenuOpen && !startMenuOverview && !introActive && !overview &&
                !busy && !dying && !respawning && !WaterFx.Busy && pausePanel?.IsOpen != true &&
                Room != null && Room.Fish != null && AvailablePalace() == NoPalace;
            int crateCell = -1;
            int keyIndex = -1;
            Key keyCode = Key.None;
            bool show = eligible && TryFindHubPushCratePrompt(out crateCell, out keyIndex, out keyCode);
            hubCratePushKey.gameObject.SetActive(show);
            if (!show) return;

            var canvas = (RectTransform)hudCanvas;
            Vector3 hintPosition = Room.Fish.transform.position + new Vector3(.92f, -.12f, 0f);
            Vector2 screen = view.WorldToScreenPoint(hintPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, screen, null, out var anchor);
            hubCratePushKey.rectTransform.anchoredPosition = anchor;

            bool pressed = keyCode != Key.None &&
                Keyboard.current != null && Keyboard.current[keyCode].isPressed;
            float pulse = pressed ? 0f : .5f - .5f * Mathf.Cos(Time.unscaledTime * 4.5f);
            TutorialKeycaps.SetAdaptiveFrame(hubCratePushKey, keyIndex, pressed);
            hubCratePushKey.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.16f, pulse);
            TutorialKeycaps.TintAdaptive(hubCratePushKey, new Color(1f, 1f, 1f, pressed ? 1f : Mathf.Lerp(.78f, 1f, pulse)));
        }

        void BuildPalaceEntryUi(RectTransform hud)
        {
            palaceEnterPrompt = HubUi.NewRect(hud, "Palace Entry", Vector2.zero, new Vector2(78, 42));
            if (WebRuntimeBridge.UseTouchControls)
            {
                palaceEnterKey = TutorialKeycaps.CreateAdaptive(palaceEnterPrompt, "Enter", Vector2.zero, 46, 8);
            }
            else
            {
                var keyTexture = Resources.Load<Texture2D>("Art/Tutorial/EnterKey");
                if (keyTexture != null)
                {
                    var cap = HubUi.NewRect(palaceEnterPrompt, "F Keycap", new Vector2(-18, 0), Vector2.one * 42);
                    var raw = cap.gameObject.AddComponent<RawImage>();
                    raw.texture = keyTexture;
                    raw.raycastTarget = false;
                    palaceEnterKey = raw;
                }
                else
                    HubUi.NewText(palaceEnterPrompt, "F", "F", 18, Paper,
                        TextAnchor.MiddleCenter, new Vector2(-18, 0), Vector2.one * 30);
                var caption = HubUi.NewText(palaceEnterPrompt, "Enter", "进入", 18, new Color32(250, 253, 255, 255),
                    TextAnchor.MiddleLeft, new Vector2(24, 0), new Vector2(56, 30));
                var outline = caption.gameObject.AddComponent<Outline>();
                outline.effectColor = Ink;
                outline.effectDistance = new Vector2(1, -1);
            }

            palaceLevelPicker = HubUi.NewRect(hud, "Palace Quick Select", Vector2.zero, new Vector2(180, 36));
            var ripple = Resources.Load<Sprite>("Art/Hub/Fx/Ripple/ripple_3");
            if (ripple != null)
                palacePickerRipple = HubUi.NewImage(palaceLevelPicker, "Tide Ripple", new Vector2(0, -6),
                    new Vector2(124, 24), ripple, Color.clear);
            palaceBeadActiveGlow = HubUi.NewImage(palaceLevelPicker, "ActiveGlow", Vector2.zero,
                new Vector2(48, 48), HubArt.Glow, Color.clear);
            palaceBeadActiveGlow.raycastTarget = false;
            palaceBeadActiveRing = HubUi.NewImage(palaceLevelPicker, "ActiveRing", Vector2.zero,
                new Vector2(34, 34), HubArt.Ring, Color.clear);
            palaceBeadActiveRing.raycastTarget = false;
            for (int i = 0; i < palaceLevelButtons.Length; i++)
            {
                int step = i;
                var socket = HubUi.NewImage(palaceLevelPicker, $"Bead {i + 1}", Vector2.zero,
                    new Vector2(24, 24), HubArt.Circle, new Color32(6, 18, 26, 175));
                socket.raycastTarget = true;
                var button = socket.gameObject.AddComponent<Button>();
                button.targetGraphic = socket;
                button.transition = Selectable.Transition.None;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SelectPalaceStep(step));
                var core = HubUi.NewImage(socket.rectTransform, "Core", Vector2.zero,
                    new Vector2(14, 14), HubArt.Circle, new Color32(142, 188, 198, 145));
                core.raycastTarget = false;
                palaceBeadCores[i] = core;
                palaceLevelButtons[i] = button;
            }
            palaceBeadActiveRing.transform.SetAsLastSibling();
            palaceEnterPrompt.gameObject.SetActive(false);
            palaceLevelPicker.gameObject.SetActive(false);
        }

        int AvailablePalace()
        {
            if (Room == null || startMenuOpen || startMenuOverview || overview || introActive || busy || dying ||
                Room.Dead || WaterFx.Busy || pausePanel?.IsOpen == true) return NoPalace;
            if (Room.State.Fish == TutorialWaterCell) return TutorialPalace;
            if (GameSession.HiddenUnlocked && Room.State.Fish == HiddenCell) return HiddenPalace;
            int chapter = PalaceAt(Room.State.Fish);
            return chapter >= 0 && !GameSession.NeedsTutorial ? chapter : NoPalace;
        }

        static int PalaceStepCount(int palace) => GameSession.PalaceStepCount(palace);

        static bool PalaceStepUnlocked(int palace, int step) =>
            GameSession.IsPalaceStepUnlocked(palace, step);

        static bool CanQuickSelect(int palace) => palace == TutorialPalace
            ? GameSession.HasVisitedTutorial
            : palace >= 0 && palace < Palaces.Length &&
              (GameSession.HasChapterKnowledge(palace) || GameSession.IsChapterCleared(palace));

        void SelectPalaceStep(int step)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            int palace = AvailablePalace();
            if (!CanQuickSelect(palace)) return;
            if (entryPalace != palace) entryPalace = palace;
            if (!PalaceStepUnlocked(palace, step)) return;
            SetSelectedPalaceStep(step);
        }

        void SetSelectedPalaceStep(int step)
        {
            if (step == selectedPalaceStep) return;
            selectedPalaceStep = step;
            palaceStepTurnedAt = Time.unscaledTime;
        }

        bool TryCyclePalaceStep(int direction)
        {
            int palace = AvailablePalace();
            if (!CanQuickSelect(palace)) return false;
            if (entryPalace != palace)
            {
                entryPalace = palace;
                selectedPalaceStep = 0;
            }
            for (int step = selectedPalaceStep + direction; step >= 0 && step < PalaceStepCount(palace); step += direction)
            {
                if (!PalaceStepUnlocked(palace, step)) continue;
                SetSelectedPalaceStep(step);
                break;
            }
            return true;
        }

        void UpdatePalaceEntryUi()
        {
            int palace = AvailablePalace();
            bool show = palace != NoPalace;
            palaceEnterPrompt.gameObject.SetActive(show);
            bool showPicker = CanQuickSelect(palace);
            if (showPicker && (!palaceLevelPicker.gameObject.activeSelf || entryPalace != palace))
            {
                palacePickerOpenedAt = Time.unscaledTime;
                palaceStepTurnedAt = float.NegativeInfinity;
                foreach (var chip in palaceLevelButtons)
                {
                    chip.transform.localScale = Vector3.one * .78f;
                    chip.transform.localRotation = Quaternion.identity;
                }
            }
            palaceLevelPicker.gameObject.SetActive(showPicker);
            if (!show) return;
            if (entryPalace != palace)
            {
                entryPalace = palace;
                selectedPalaceStep = 0;
            }

            var hud = (RectTransform)palaceEnterPrompt.parent;
            Vector3 fish = Room.Fish.transform.position + new Vector3(1.12f, -.26f, 0);
            Vector2 fishScreen = view.WorldToScreenPoint(fish);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, fishScreen, null, out var fishAnchor);
            palaceEnterPrompt.anchoredPosition = fishAnchor;
            bool pressed = Keyboard.current?.fKey.isPressed == true;
            float pulse = pressed ? 0f : .5f - .5f * Mathf.Cos(Time.unscaledTime * 4.5f);
            if (palaceEnterKey != null)
            {
                if (!WebRuntimeBridge.UseTouchControls && palaceEnterKey is RawImage rawEnter)
                    rawEnter.uvRect = new Rect(pressed ? .5f : 0f, 0f, .5f, 1f);
                else
                    TutorialKeycaps.SetAdaptiveFrame(palaceEnterKey, 8, pressed);
                palaceEnterKey.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.16f, pulse);
                TutorialKeycaps.TintAdaptive(palaceEnterKey, new Color(1f, 1f, 1f, pressed ? 1f : Mathf.Lerp(.72f, 1f, pulse)));
            }

            if (!showPicker) return;
            int cell = palace == TutorialPalace ? TutorialWaterCell : PalaceCell(palace);
            Vector3 doorUp = Room.Root.TransformDirection(Vector3.up);
            bool sideways = Mathf.Abs(doorUp.x) > Mathf.Abs(doorUp.y);
            Vector3 doorCenter = Room.Root.TransformPoint(Room.Cell(cell));
            Vector3 pickerOffset = sideways ? Vector3.down * 1.12f : Vector3.up * 1.58f;
            Vector2 doorScreen = view.WorldToScreenPoint(doorCenter + pickerOffset);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud, doorScreen, null, out var doorAnchor);
            palaceLevelPicker.anchoredPosition = doorAnchor;
            int count = PalaceStepCount(palace);
            Color palaceAccent = palace == TutorialPalace ? Paper : Color.Lerp(PalaceStone[palace], Paper, .24f);
            float elapsed = Time.unscaledTime - palacePickerOpenedAt;
            if (palacePickerRipple != null)
            {
                float spread = Mathf.Clamp01(elapsed / .55f);
                palacePickerRipple.rectTransform.localScale = Vector3.one * Mathf.Lerp(.4f, 1.4f, spread);
                palacePickerRipple.color = new Color(palaceAccent.r, palaceAccent.g, palaceAccent.b,
                    .32f * Mathf.Sin(Mathf.PI * spread));
            }
            Vector2 selectedPos = Vector2.zero;
            float selectedReveal = 0f;
            float beadWave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.8f);
            for (int i = 0; i < palaceLevelButtons.Length; i++)
            {
                var button = palaceLevelButtons[i];
                button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                bool unlocked = PalaceStepUnlocked(palace, i);
                bool selected = i == selectedPalaceStep;
                bool cleared = GameSession.IsPalaceStepCleared(palace, i);
                float progress = Mathf.Clamp01((elapsed - i * .045f) / .28f);
                float reveal = 1f - Mathf.Pow(1f - progress, 3f);
                button.interactable = unlocked && progress >= .3f;
                var rect = (RectTransform)button.transform;
                float restY = selected ? 3f : 0f;
                float y = Mathf.Lerp(-8f, restY, reveal);
                if (progress >= 1f)
                    y = Mathf.Lerp(rect.anchoredPosition.y, restY, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
                Vector2 beadPos = new Vector2((i - (count - 1) * .5f) * 34f, y);
                rect.anchoredPosition = beadPos;
                rect.sizeDelta = selected ? new Vector2(28f, 28f) : new Vector2(24f, 24f);
                float pop = selected ? Mathf.Sin(Mathf.Clamp01((Time.unscaledTime - palaceStepTurnedAt) / .22f) * Mathf.PI) * .16f : 0f;
                float scale = Mathf.Lerp(.74f, (selected ? 1.08f : 1f) + pop, reveal);
                rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * scale,
                    1f - Mathf.Exp(-24f * Time.unscaledDeltaTime));
                rect.localRotation = Quaternion.identity;

                var socket = (Image)button.targetGraphic;
                socket.color = new Color(6f / 255f, 18f / 255f, 26f / 255f, (unlocked ? .74f : .54f) * reveal);

                var core = palaceBeadCores[i];
                core.rectTransform.sizeDelta = selected ? new Vector2(18f, 18f) : new Vector2(14f, 14f);
                Color coreColor = selected
                    ? (Color)new Color32(236, 252, 250, 255)
                    : cleared
                        ? (Color)new Color32(138, 228, 220, 215)
                        : unlocked
                            ? (Color)new Color32(142, 188, 198, 145)
                            : (Color)new Color32(102, 134, 150, 52);
                coreColor.a *= reveal;
                core.color = coreColor;

                if (selected)
                {
                    selectedPos = beadPos;
                    selectedReveal = reveal;
                }
            }
            if (palaceBeadActiveGlow != null)
            {
                palaceBeadActiveGlow.rectTransform.anchoredPosition = selectedPos;
                float glowSize = Mathf.Lerp(44f, 54f, beadWave);
                palaceBeadActiveGlow.rectTransform.sizeDelta = new Vector2(glowSize, glowSize);
                palaceBeadActiveGlow.color = new Color(palaceAccent.r, palaceAccent.g, palaceAccent.b,
                    Mathf.Lerp(.22f, .46f, beadWave) * selectedReveal);
            }
            if (palaceBeadActiveRing != null)
            {
                palaceBeadActiveRing.rectTransform.anchoredPosition = selectedPos;
                float ringSize = Mathf.Lerp(33f, 36f, beadWave);
                palaceBeadActiveRing.rectTransform.sizeDelta = new Vector2(ringSize, ringSize);
                palaceBeadActiveRing.color = new Color(palaceAccent.r, palaceAccent.g, palaceAccent.b,
                    .78f * selectedReveal);
            }
        }

        int ResolveGuideTarget()
        {
            if (GameSession.NeedsTutorial) return -1;
            if (spatialGuideActive && targetChapter >= 0 && targetChapter < Palaces.Length &&
                !GameSession.IsChapterCleared(targetChapter))
                return targetChapter;
            int first = FirstUnclearedChapter();
            if (first >= 0) return first;
            if (GameSession.HiddenUnlocked && !GameSession.HiddenCleared) return HiddenPalace;
            return -1;
        }

        void RefreshGuideBeacon()
        {
            if (startMenuOpen || Room == null || introActive || GameSession.NeedsTutorial)
            {
                if (guideRing != null) guideRing.gameObject.SetActive(false);
                return;
            }
            if (openingCueActive) return;

            int target = ResolveGuideTarget();
            if (target < 0)
            {
                if (guideRing != null) guideRing.gameObject.SetActive(false);
                return;
            }

            if ((target == HiddenPalace && Room.State.Fish == HiddenCell) ||
                (target < Palaces.Length && PalaceAt(Room.State.Fish) == target))
            {
                if (guideRing != null) guideRing.gameObject.SetActive(false);
                return;
            }

            int fx = Room.State.Fish % Room.Level.Width;
            int fy = Room.State.Fish / Room.Level.Width;

            switch (target)
            {
                case 0:
                    if (!hasTurnedInHub && fx == 6 && fy <= 7)
                        SetGuideBeacon(6, 8);
                    else if (!hasTurnedInHub && fx > 4)
                        SetGuideBeacon(4, 8);
                    else if (!hasTurnedInHub)
                        SetGuideBeacon(2, 8);
                    else
                        SetGuideBeacon(2, 7);
                    break;

                case 1:
                    if (Room.State.Gate)
                    {
                        if (fy < 13) SetGuideBeacon(8, 13);
                        else SetGuideBeacon(8, 14);
                    }
                    else
                    {
                        if (fx < 6) SetGuideBeacon(6, 8);
                        else if (fx < 9 && fy < 9) SetGuideBeacon(9, 8);
                        else if (fy < 10) SetGuideBeacon(9, 10);
                        else SetGuideBeacon(7, 11);
                    }
                    break;

                case 2:
                    if (fx >= 16)
                    {
                        if (fx < 18) SetGuideBeacon(18, 7);
                        else if (fy > 6) SetGuideBeacon(18, 6);
                        else SetGuideBeacon(18, 5);
                    }
                    else
                    {
                        if (fy > 11) SetGuideBeacon(9, 11);
                        else if (fx < 9) SetGuideBeacon(9, 8);
                        else SetGuideBeacon(14, 8);
                    }
                    break;

                case 3:
                    if (fy <= 3)
                        SetGuideBeacon(9, 0);
                    else if (fy <= 5 && fx >= 9)
                        SetGuideBeacon(10, 3);
                    else if (fx >= 9 && fy <= 8)
                        SetGuideBeacon(10, 5);
                    else
                        SetGuideBeacon(10, 7);
                    break;

                case 4:
                    if (Room.State.PlateGate)
                    {
                        if (fy < 13) SetGuideBeacon(12, 13);
                        else SetGuideBeacon(12, 15);
                    }
                    else
                    {
                        if (fx < 9 || fy < 9) SetGuideBeacon(9, 11);
                        else if (fx < 13) SetGuideBeacon(14, 11);
                        else SetGuideBeacon(16, 11);
                    }
                    break;

                case HiddenPalace:
                    SetGuideBeacon(HiddenX, HiddenY);
                    break;

                default:
                    if (guideRing != null) guideRing.gameObject.SetActive(false);
                    break;
            }
        }

        void SetGuideBeacon(int gx, int gy)
        {
            if (guideRing == null || Room == null) return;
            guideRing.sortingOrder = WaterSortingOrder + 1;
            guideRing.gameObject.SetActive(true);
            guideRing.transform.localPosition = Room.Cell(gy * Room.Level.Width + gx);
        }

        void RefreshGuidance()
        {
            bool touch = WebRuntimeBridge.UseTouchControls;
            if (GameSession.NeedsTutorial)
            {
                LocalizedLabel.Set(title, "潮汐大厅 · 目标 00");
                LocalizedLabel.Set(goal, touch
                    ? "从出生点向上游到 00 门下，点「进入」开始基础操作教程。"
                    : "从出生点向上游到 00 门下，按 F 进入基础操作教程。");
                return;
            }
            var spec = Palaces[targetChapter];
            string guide = touch && targetChapter == 1
                ? "沿大厅静水游进西南竖井，点一次「右转」让左侧的水压住时效格 s 开闸 D，再游到门前静水格进入 02。"
                : spec.Guide;
            LocalizedLabel.Set(title, $"潮汐大厅 · 目标 {(targetChapter + 1):00}");
            LocalizedLabel.Set(goal, overview
                ? (touch
                    ? "五座宫殿环绕潮汐大厅。点「潮汐图」返回探索，或点击下方 1–5 切换提示。"
                    : "五座宫殿环绕潮汐大厅。按 Tab 返回探索，或点击下方 1–5 切换提示。")
                : guide);
        }

        void UpdateSpatialGuidance()
        {
            bool show = spatialGuideActive && !GameSession.NeedsTutorial && !startMenuOpen && !introActive && !dying && passageFocus == null &&
                Room != null && view != null && targetChapter >= 0 && targetChapter < Palaces.Length;
            if (!show)
            {
                if (palaceGuideArrow != null) palaceGuideArrow.gameObject.SetActive(false);
                if (edgeGuideRoot != null) edgeGuideRoot.gameObject.SetActive(false);
                return;
            }

            float now = Time.unscaledTime;
            Sprite arrowFrame = hubGuideArrowFrames != null && hubGuideArrowFrames.Length > 0
                ? hubGuideArrowFrames[Mathf.FloorToInt(now * 8f) % hubGuideArrowFrames.Length]
                : solid;

            Vector3 palaceWorld = Room.Root.TransformPoint(Room.Cell(PalaceCell(targetChapter)));
            Vector3 vp = view.WorldToViewportPoint(palaceWorld);
            bool onScreen = vp.z > 0f && vp.x >= .07f && vp.x <= .93f && vp.y >= .08f && vp.y <= .92f;

            if (onScreen || overview)
            {
                if (edgeGuideRoot != null) edgeGuideRoot.gameObject.SetActive(false);
                if (palaceGuideArrow != null)
                {
                    palaceGuideArrow.gameObject.SetActive(true);
                    palaceGuideArrow.sprite = arrowFrame;
                    float bob = .15f * Mathf.Sin(now * 5.2f);
                    float yOff = overview ? 1.75f : 1.55f;
                    palaceGuideArrow.transform.position = new Vector3(palaceWorld.x, palaceWorld.y + yOff + bob, 0f);
                    palaceGuideArrow.transform.rotation = Quaternion.Euler(0f, 0f, -90f);
                    Size(palaceGuideArrow, overview ? 1.15f : .92f);
                }
                return;
            }

            if (palaceGuideArrow != null) palaceGuideArrow.gameObject.SetActive(false);
            if (edgeGuideRoot == null) return;

            edgeGuideRoot.gameObject.SetActive(true);
            Vector2 dir = new Vector2(vp.x - .5f, vp.y - .5f);
            if (vp.z < 0f) dir = -dir;
            if (dir.sqrMagnitude < .0001f) dir = Vector2.right;
            dir.Normalize();

            const float halfW = 575f;
            const float halfH = 290f;
            float scaleX = Mathf.Abs(dir.x) > .001f ? halfW / Mathf.Abs(dir.x) : float.MaxValue;
            float scaleY = Mathf.Abs(dir.y) > .001f ? halfH / Mathf.Abs(dir.y) : float.MaxValue;
            float dist = Mathf.Min(scaleX, scaleY);
            Vector2 pos = dir * dist;
            // Avoid overlapping top-left Objective HUD card.
            if (pos.x < -250f && pos.y > 40f)
                pos.y = 40f;

            edgeGuideRoot.anchoredPosition = pos;
            if (edgeGuideArrow != null)
            {
                edgeGuideArrow.sprite = arrowFrame;
                edgeGuideArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                float pulse = 1f + .08f * Mathf.Sin(now * 5.2f);
                edgeGuideArrow.rectTransform.localScale = Vector3.one * pulse;
            }
            if (edgeGuideLabel != null)
                edgeGuideLabel.text = (targetChapter + 1).ToString("00");
        }



        void InitHubSpikes(Chamber room)
        {
            for (int i = 0; i < spikeRoutines.Count; i++)
                if (spikeRoutines[i] != null) StopCoroutine(spikeRoutines[i]);
            spikeRoutines.Clear();
            spikeRenderers.Clear();
            spikeCells.Clear();
            spikeNextGlint.Clear();
            spikeGlintUntil.Clear();
            if (room == null) return;

            for (int p = 0; p < room.Level.Tiles.Length && p < room.Mechanisms.Length; p++)
            {
                if (room.Level.Tiles[p] != 'G') continue;
                var sr = room.Mechanisms[p];
                if (sr == null) continue;
                int idx = spikeRenderers.Count;
                spikeRenderers.Add(sr);
                spikeCells.Add(p);
                spikeNextGlint.Add(Time.unscaledTime + 2.4f + (idx % 5) * 0.7f);
                spikeGlintUntil.Add(-1f);
                if (SpikeArt.Retracted != null) sr.sprite = SpikeArt.Retracted;
                spikeRoutines.Add(StartCoroutine(PlayHubSpikeExtend(idx, idx * 0.04f)));
            }
        }

        void AnimateHubSpikes()
        {
            if (spikeRenderers.Count == 0 || SpikeArt.Idle == null || SpikeArt.Glint == null) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < spikeRenderers.Count; i++)
            {
                var sr = spikeRenderers[i];
                if (sr == null) continue;
                if (i < spikeRoutines.Count && spikeRoutines[i] != null) continue;
                if (spikeGlintUntil[i] > 0f)
                {
                    if (now >= spikeGlintUntil[i])
                    {
                        sr.sprite = SpikeArt.Idle;
                        spikeGlintUntil[i] = -1f;
                        spikeNextGlint[i] = now + 3.0f + ((i * 13) % 7) * 0.45f;
                    }
                }
                else if (now >= spikeNextGlint[i])
                {
                    sr.sprite = SpikeArt.Glint;
                    spikeGlintUntil[i] = now + 0.12f;
                }
            }
        }

        void TriggerHubSpikeSnap(int cell)
        {
            bool matched = false;
            for (int i = 0; i < spikeRenderers.Count; i++)
            {
                if (spikeCells[i] != cell) continue;
                matched = true;
                RestartHubSpikeSnap(i);
            }
            if (!matched)
            {
                for (int i = 0; i < spikeRenderers.Count; i++)
                    RestartHubSpikeSnap(i);
            }
        }

        void RestartHubSpikeSnap(int idx)
        {
            if (idx < 0 || idx >= spikeRenderers.Count || spikeRenderers[idx] == null) return;
            if (idx < spikeRoutines.Count && spikeRoutines[idx] != null)
                StopCoroutine(spikeRoutines[idx]);
            while (spikeRoutines.Count <= idx) spikeRoutines.Add(null);
            spikeGlintUntil[idx] = -1f;
            spikeRoutines[idx] = StartCoroutine(PlayHubSpikeSnap(idx));
        }

        IEnumerator PlayHubSpikeExtend(int idx, float delay)
        {
            if (delay > 0f)
                for (float t = 0f; t < delay; t += Time.unscaledDeltaTime) yield return null;

            var frames = SpikeArt.ExtendFrames;
            float step = 1f / SpikeArt.FrameRate;
            for (int f = 0; f < frames.Length; f++)
            {
                if (idx >= spikeRenderers.Count || spikeRenderers[idx] == null) yield break;
                if (frames[f] != null) spikeRenderers[idx].sprite = frames[f];
                for (float t = 0f; t < step; t += Time.unscaledDeltaTime) yield return null;
            }
            if (idx < spikeRenderers.Count && spikeRenderers[idx] != null && SpikeArt.Idle != null)
                spikeRenderers[idx].sprite = SpikeArt.Idle;
            if (idx < spikeRoutines.Count) spikeRoutines[idx] = null;
        }

        IEnumerator PlayHubSpikeSnap(int idx)
        {
            var retract = SpikeArt.RetractFrames;
            var extend = SpikeArt.ExtendFrames;
            float fastStep = 1f / 24f;
            for (int f = 0; f < 3 && f < retract.Length; f++)
            {
                if (idx >= spikeRenderers.Count || spikeRenderers[idx] == null) yield break;
                if (retract[f] != null) spikeRenderers[idx].sprite = retract[f];
                for (float t = 0f; t < fastStep; t += Time.unscaledDeltaTime) yield return null;
            }
            float extendStep = 1f / 18f;
            for (int f = 0; f < extend.Length; f++)
            {
                if (idx >= spikeRenderers.Count || spikeRenderers[idx] == null) yield break;
                if (extend[f] != null) spikeRenderers[idx].sprite = extend[f];
                for (float t = 0f; t < extendStep; t += Time.unscaledDeltaTime) yield return null;
            }
            if (idx < spikeRenderers.Count && spikeRenderers[idx] != null && SpikeArt.Idle != null)
                spikeRenderers[idx].sprite = SpikeArt.Idle;
            if (idx < spikeRoutines.Count) spikeRoutines[idx] = null;
        }

        bool CanUndo => Room != null && !busy && !dying && !overview && !introActive && !WaterFx.Busy && Room.History.Count > 0;

        void OpenPause()
        {
            if (startMenuOpen || startMenuOverview || Room == null || busy || dying || introActive || WaterFx.Busy) return;
            CancelUndoHold();
            pausePanel ??= new PausePanel(hudCanvas, interactionAudio);
            pausePanel.Open();
        }

        bool TryEnterPalace()
        {
            int palace = AvailablePalace();
            if (palace == NoPalace) return false;
            int step = CanQuickSelect(palace) && entryPalace == palace && PalaceStepUnlocked(palace, selectedPalaceStep)
                ? selectedPalaceStep : 0;
            CancelUndoHold();
            if (palace == TutorialPalace)
                StartCoroutine(PlayPalaceEntry(step, palace));
            else if (palace == HiddenPalace)
                StartCoroutine(PlayPalaceEntry(Campaign.VisibleLevels, palace));
            else
            {
                int firstLevel = GameSession.BeginHubChapter(palace);
                StartCoroutine(PlayPalaceEntry(firstLevel + step, palace));
            }
            return true;
        }

        void Update()
        {
            AnimateHubSpikes();
            if (startMenuOpen)
            {
                var keyboard = Keyboard.current;
                if (pausePanel?.IsOpen == true)
                {
                    if (keyboard?.escapeKey.wasPressedThisFrame == true) pausePanel.Back();
                    return;
                }
                if (!startMenuDismissing)
                {
                    if (keyboard?.escapeKey.wasPressedThisFrame == true)
                    {
                        pausePanel ??= new PausePanel(hudCanvas, interactionAudio);
                        pausePanel.OpenQuitConfirm();
                        return;
                    }
                    float value = .74f + .18f * Mathf.Sin(Time.unscaledTime * 2.8f);
                    titlePrompt.color = new Color(value * 0.85f, value, value);
                    var pointer = Pointer.current;
                    bool pointerTap = pointer != null && pointer.press.wasPressedThisFrame &&
                        !RectTransformUtility.RectangleContainsScreenPoint(languageButton, pointer.position.ReadValue());
                    if (MobileControls.Tapped || pointerTap || keyboard?.spaceKey.isPressed == true ||
                        keyboard?.anyKey.wasPressedThisFrame == true ||
                        (Mouse.current?.leftButton.wasPressedThisFrame == true &&
                         !RectTransformUtility.RectangleContainsScreenPoint(languageButton, Mouse.current.position.ReadValue())))
                        EnterFromStartMenu();
                }
                return;
            }
            if (startMenuClosedFrame == Time.frameCount || startMenuOverview || CutsceneOverlay.Active) return;
            if (Room == null || dying || respawning || introActive || WaterFx.Busy) return;
            var keys = Keyboard.current;
            if (pausePanel?.IsOpen == true)
            {
                if (keys?.escapeKey.wasPressedThisFrame == true) pausePanel.Back();
                return;
            }
            if (keys == null) return;
            if (keys.escapeKey.wasPressedThisFrame) { OpenPause(); return; }
            if ((keys.fKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                 keys.numpadEnterKey.wasPressedThisFrame) && TryEnterPalace()) return;
            if (keys.tabKey.wasPressedThisFrame && !busy) { ToggleOverview(); return; }
            if (keys.rKey.wasPressedThisFrame && !overview) { ResetRoom(); return; }
            UpdateUndoHold(keys);
            if (keys.zKey.isPressed || keys.zKey.wasPressedThisFrame) return;
            if (busy || overview) return;
            if (TrySelectPalaceStepInput(keys)) return;
            if (keys.hKey.wasPressedThisFrame) Hint();
            else if (keys.qKey.wasPressedThisFrame) Play(Move.TurnLeft);
            else if (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Play(Move.Turn);
            else if (TryDirectionalMove(keys)) return;
        }

        bool TrySelectPalaceStepInput(Keyboard keys)
        {
            int palace = AvailablePalace();
            if (!CanQuickSelect(palace)) return false;

            int direct = -1;
            if (keys.digit1Key.wasPressedThisFrame || keys.numpad1Key.wasPressedThisFrame) direct = 0;
            else if (keys.digit2Key.wasPressedThisFrame || keys.numpad2Key.wasPressedThisFrame) direct = 1;
            else if (keys.digit3Key.wasPressedThisFrame || keys.numpad3Key.wasPressedThisFrame) direct = 2;
            else if (keys.digit4Key.wasPressedThisFrame || keys.numpad4Key.wasPressedThisFrame) direct = 3;
            else if (keys.digit5Key.wasPressedThisFrame || keys.numpad5Key.wasPressedThisFrame) direct = 4;
            if (direct >= 0)
            {
                SelectPalaceStep(direct);
                return true;
            }

            float scrollY = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            if (Mathf.Abs(scrollY) > 0.01f)
                return TryCyclePalaceStep(scrollY > 0f ? -1 : 1);

            return false;
        }

        bool TryDirectionalMove(Keyboard keys)
        {
            Move pressed = (Move)(-1);
            if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) pressed = Move.Up;
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) pressed = Move.Right;
            else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) pressed = Move.Down;
            else if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) pressed = Move.Left;

            double now = Time.unscaledTimeAsDouble;
            if ((int)pressed >= 0)
            {
                heldMoveDir = pressed;
                moveHoldReadyAt = now + MoveHoldDelay;
                Play(pressed);
                return true;
            }

            Move held = HeldDirection(keys);
            if ((int)held < 0)
            {
                heldMoveDir = (Move)(-1);
                moveHoldReadyAt = double.PositiveInfinity;
                return false;
            }
            if (held != heldMoveDir)
            {
                heldMoveDir = held;
                moveHoldReadyAt = now + MoveHoldDelay;
                return false;
            }
            if (now >= moveHoldReadyAt)
            {
                Play(held);
                return true;
            }
            return false;
        }

        static Move HeldDirection(Keyboard keys)
        {
            if (keys.upArrowKey.isPressed || keys.wKey.isPressed) return Move.Up;
            if (keys.downArrowKey.isPressed || keys.sKey.isPressed) return Move.Down;
            if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) return Move.Right;
            if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) return Move.Left;
            return (Move)(-1);
        }

        void UpdateUndoHold(Keyboard keys)
        {
            double now = Time.unscaledTimeAsDouble;
            if (keys.zKey.wasPressedThisFrame)
            {
                keyboardUndoAt = now + UndoHoldDelay;
                Undo();
            }
            if (!keys.zKey.isPressed) keyboardUndoAt = double.PositiveInfinity;

            if (now < keyboardUndoAt || now < nextUndoRepeatAt || !CanUndo) return;
            nextUndoRepeatAt = now + UndoRepeatInterval;
            moveRoutine = StartCoroutine(AnimateUndo(quick: true));
        }

        void CancelUndoHold()
        {
            keyboardUndoAt = double.PositiveInfinity;
            nextUndoRepeatAt = 0;
            heldMoveDir = (Move)(-1);
            moveHoldReadyAt = double.PositiveInfinity;
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) CancelUndoHold();
        }

        void OnDisable() => CancelUndoHold();

        void LateUpdate()
        {
            if (hubControlsSafeArea != null)
            {
                bool showHubBar = hudGroup != null && hudGroup.gameObject.activeSelf && hudGroup.alpha > 0.01f &&
                    !startMenuOpen && !startMenuOverview && !introActive && !CutsceneOverlay.Active;
                hubControlsSafeArea.gameObject.SetActive(showHubBar);
                if (showHubBar) MobileControls.FitSafeArea(hubControlsSafeArea);
            }
            mobileControls?.Show(Room != null && !startMenuOpen && !startMenuOverview && !introActive &&
                !overview && !dying && !respawning && !WaterFx.Busy && !CutsceneOverlay.Active &&
                pausePanel?.IsOpen != true, !GameSession.NeedsTutorial, AvailablePalace() != NoPalace);
            if (view == null || Room == null) return;
            waterSurface.UpdateTransform(Room.Root);
            AnimateHallFish(Time.unscaledDeltaTime);
            AnimateHubWater();
            foreach (int cell in Room.PortalCells)
            {
                var portal = Room.Mechanisms[cell];
                if (portal == null) continue;
                portal.sprite = portalFlashes.TryGetValue(cell, out float flashProgress)
                    ? WaterGame.PortalFlashFrame(flashProgress)
                    : WaterGame.PortalIdleFrame();
                Size(portal, .9f);
            }
            if (Room.Fish != null && world != null)
                Room.Fish.transform.localRotation = Quaternion.Euler(0, 0, -world.localEulerAngles.z);
            UpdateHubFishUnderwaterVisuals();
            if (guideRing != null && guideRing.gameObject.activeSelf)
            {
                if (hubGuideRingFrames != null && hubGuideRingFrames.Length > 0)
                {
                    int rf = Mathf.FloorToInt(Time.unscaledTime * 7f) % hubGuideRingFrames.Length;
                    guideRing.sprite = hubGuideRingFrames[rf];
                    Size(guideRing, 1.12f + .10f * Mathf.Sin(Time.unscaledTime * 4.2f));
                    guideRing.color = new Color(1f, 1f, 1f, .92f);
                }
                else
                {
                    float pulse = .78f + .16f * Mathf.Sin(Time.unscaledTime * 3.8f);
                    Size(guideRing, pulse);
                    var c = guideRing.color;
                    c.a = .45f + .35f * Mathf.Sin(Time.unscaledTime * 3.8f);
                    guideRing.color = c;
                }
            }
            UpdateSpatialGuidance();
            if (!introActive && passageFocus == null)
            {
                bool wideView = overview || startMenuOpen || startMenuOverview;
                Vector2 target = wideView ? (Vector2)world.position : CameraTarget();
                float smooth = wideView ? OverviewSmoothTime : CameraSmoothTime;
                FocusCamera(Vector2.SmoothDamp(view.transform.position, target, ref cameraVelocity,
                    smooth, Mathf.Infinity, Time.unscaledDeltaTime));
                float zoom = wideView ? Mathf.Max(10.5f, 13.5f / view.aspect) : Mathf.Max(6.5f, 9.2f / view.aspect);
                zoom *= Mathf.Lerp(1f, .71f, cinematic);
                view.orthographicSize = Mathf.Lerp(view.orthographicSize, zoom, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            }
            UpdateTutorialMoveKey();
            UpdateHubRotateKey();
            UpdateHubCratePushKey();
            UpdatePalaceEntryUi();
            if (passageFocus == null)
            {
                int baseFrame = Mathf.FloorToInt(Time.unscaledTime * 7f);
                if (tutorialSeal != null && tutorialPortalIdle != null)
                    tutorialSeal.sprite = tutorialPortalIdle[baseFrame % tutorialPortalIdle.Length];
                if (hiddenSeaweed != null)
                {
                    bool fishNear = Room != null && Room.Fish != null &&
                        Vector2.Distance(Room.Fish.transform.position, hiddenSeaweed.transform.position) < .85f;
                    float targetAlphaScale = fishNear ? .50f : 1f;
                    hiddenSeaweedAlphaScale = Mathf.Lerp(hiddenSeaweedAlphaScale, targetAlphaScale,
                        1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));

                    if (GameSession.HiddenUnlocked)
                    {
                        bool hasCustom = hiddenSeaweedAwakeFrames != null && hiddenSeaweedAwakeFrames.Length > 0;
                        var hiddenFrames = hasCustom
                            ? hiddenSeaweedAwakeFrames
                            : (PortalFramesFor(0, true) ?? PortalFramesFor(0, false));
                        if (hiddenFrames != null && hiddenFrames.Length > 0)
                        {
                            int seaweedFrame = hasCustom
                                ? Mathf.FloorToInt(Time.unscaledTime * 5f) % hiddenFrames.Length
                                : baseFrame % hiddenFrames.Length;
                            hiddenSeaweed.sprite = hiddenFrames[seaweedFrame];
                        }
                        float waveSpeed = GameSession.HiddenCleared ? 1.8f : 2.6f;
                        float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * waveSpeed);
                        Color baseColor = hasCustom
                            ? Color.Lerp(new Color32(246, 238, 222, 255), Color.white, wave)
                            : Color.Lerp(new Color32(246, 210, 114, 255), new Color32(255, 240, 178, 255), wave);
                        baseColor.a *= hiddenSeaweedAlphaScale;
                        hiddenSeaweed.color = baseColor;
                        if (hiddenSeaweedGlow != null)
                        {
                            if (hubGuideRingFrames != null && hubGuideRingFrames.Length > 0)
                                hiddenSeaweedGlow.sprite = hubGuideRingFrames[baseFrame % hubGuideRingFrames.Length];
                            float minGlow = GameSession.HiddenCleared ? 1.32f : 1.24f;
                            float maxGlow = GameSession.HiddenCleared ? 1.54f : 1.46f;
                            float minAlpha = GameSession.HiddenCleared ? .34f : .24f;
                            float maxAlpha = GameSession.HiddenCleared ? .58f : .52f;
                            Size(hiddenSeaweedGlow, Mathf.Lerp(minGlow, maxGlow, wave));
                            hiddenSeaweedGlow.color = new Color(1f, .87f, .48f, Mathf.Lerp(minAlpha, maxAlpha, wave));
                        }
                    }
                    else
                    {
                        bool hasCustom = hiddenSeaweedDormantFrames != null && hiddenSeaweedDormantFrames.Length > 0;
                        Color baseColor = hasCustom
                            ? (Color)new Color32(230, 224, 210, 225)
                            : (Color)new Color32(138, 128, 102, 190);
                        baseColor.a *= hiddenSeaweedAlphaScale;
                        hiddenSeaweed.color = baseColor;
                    }
                }
                for (int i = 0; i < palaceSeals.Length; i++)
                {
                    var seal = palaceSeals[i];
                    if (seal == null) continue;
                    bool cleared = i != unlitPalaceOverride && GameSession.IsChapterCleared(i);
                    var frames = PortalFramesFor(i, cleared);
                    if (frames == null || frames.Length == 0) continue;
                    seal.sprite = frames[(baseFrame + i * 2) % frames.Length];
                }
            }
            if (backdropLayers != null && backdropLayers.Length > 0)
            {
                Vector2 camPos = view.transform.position;
                for (int i = 0; i < backdropLayers.Length; i++)
                {
                    var layer = backdropLayers[i];
                    if (layer == null || layer.sprite == null) continue;
                    Vector2 size = layer.sprite.bounds.size;
                    float pad = 1.12f;
                    float scale = 2f * view.orthographicSize * pad * Mathf.Max(view.aspect / size.x, 1f / size.y);
                    layer.transform.localScale = new Vector3(scale, scale, 1);
                    float p = i < backdropParallax.Length ? backdropParallax[i] : 0.04f;
                    float maxShiftX = (size.x * scale - 2f * view.orthographicSize * view.aspect) * 0.45f;
                    float maxShiftY = (size.y * scale - 2f * view.orthographicSize) * 0.45f;
                    float ox = Mathf.Clamp(-camPos.x * p, -Mathf.Max(0f, maxShiftX), Mathf.Max(0f, maxShiftX));
                    float oy = Mathf.Clamp(-camPos.y * p, -Mathf.Max(0f, maxShiftY), Mathf.Max(0f, maxShiftY));
                    layer.transform.localPosition = new Vector3(ox, oy, 0);
                }
                return;
            }
            if (backdrop == null) return;
            Vector2 bgSize = backdrop.sprite.bounds.size;
            float bgScale = 2 * view.orthographicSize * Mathf.Max(view.aspect / bgSize.x, 1f / bgSize.y);
            backdrop.transform.localScale = new Vector3(bgScale, bgScale, 1);
            backdrop.transform.localPosition = new Vector3(0, 0, 24);
        }

        void TriggerHubWaterMerges(Level level, Position start, Position next, bool[] triggered)
        {
            if (level == null || start == null || next == null || hubWaterMergeStarts == null) return;
            for (int i = 0; i < Room.Water.Length && i < start.Water.Length && i < next.Water.Length; i++)
            {
                if (triggered[i] || start.Water[i] < 0 || next.Water[i] < 0) continue;
                int sourceMask = WaterGame.ComputeWaterMask(level, start.Water[i], start.Water);
                int targetMask = WaterGame.ComputeWaterMask(level, next.Water[i], next.Water);
                int gained = sourceMask & ~targetMask;
                if (gained == 0) continue;
                int axis = 0;
                if ((gained & (4 | 8)) != 0) axis |= 1;
                if ((gained & (1 | 2)) != 0) axis |= 2;
                if (axis == 0) continue;
                triggered[i] = true;
                hubWaterMergeStarts[i] = Time.unscaledTime;
                hubWaterMergeAxes[i] = axis;
            }
        }

        static Color HubWaterTint(bool isSpring) =>
            isSpring ? new Color32(126, 208, 198, 232) : Paper;

        void AnimateHubWater()
        {
            if (Room == null || Room.Water == null || Room.Water.Length == 0) return;
            int gravitySide = (6 - hubActiveTurn) & 3;
            int idleTick = Mathf.FloorToInt(Time.unscaledTime * 6f);
            int calmTick = Mathf.FloorToInt(Time.unscaledTime * 3f);
            int flowTick = Mathf.FloorToInt(Time.unscaledTime * 15f);
            bool flowing = hubWaterSliding || Time.unscaledTime < hubWaterFlowUntil;

            if (waterVariants != null && waterVariants.Length > 0 && hubWaterMasks != null)
            {
                int idleFrame = idleTick % waterVariants.Length;
                int calmFrame = calmTick % waterVariants.Length;
                int flowFrame = waterFlowVariants != null && waterFlowVariants.Length > 0
                    ? flowTick % waterFlowVariants.Length : 0;
                var idleSet = waterVariants[idleFrame];
                var calmSet = waterVariants[calmFrame];
                var flowSet = waterFlowVariants != null && waterFlowVariants.Length > 0
                    ? waterFlowVariants[flowFrame] : null;
                for (int i = 0; i < Room.Water.Length; i++)
                {
                    var renderer = Room.Water[i];
                    if (renderer == null) continue;
                    int mask = i < hubWaterMasks.Length ? hubWaterMasks[i] : 0;
                    bool isSpring = hubWaterIsSpring != null && i < hubWaterIsSpring.Length && hubWaterIsSpring[i];
                    var set = isSpring ? calmSet : (flowing && flowSet != null ? flowSet : idleSet);
                    var perMask = set != null && mask >= 0 && mask < set.Length ? set[mask] : null;
                    var sprite = perMask != null && gravitySide < perMask.Length ? perMask[gravitySide] : null;
                    if (sprite != null) renderer.sprite = sprite;
                }
            }

            if (hubWaterMergeStarts == null) return;
            const float mergeDuration = .28f;
            var flashTint = new Color(.78f, .99f, .98f, 1f);
            float now = Time.unscaledTime;
            for (int i = 0; i < Room.Water.Length; i++)
            {
                var renderer = Room.Water[i];
                if (renderer == null || !renderer.gameObject.activeSelf) continue;
                float start = hubWaterMergeStarts[i];
                if (start < 0f) continue;
                Color baseColor = HubWaterTint(hubWaterIsSpring[i]);

                float m = (now - start) / mergeDuration;
                if (m >= 1f)
                {
                    hubWaterMergeStarts[i] = -1f;
                    Size(renderer, 1f);
                    renderer.color = baseColor;
                    continue;
                }

                float pulse = Mathf.Sin(m * Mathf.PI) * (1f - m * .35f);
                int axis = hubWaterMergeAxes[i];
                float sx = axis == 1 ? 1f + .16f * pulse : axis == 2 ? 1f - .12f * pulse : 1f + .14f * pulse;
                float sy = axis == 2 ? 1f + .16f * pulse : axis == 1 ? 1f - .12f * pulse : 1f + .14f * pulse;
                Vector2 bounds = renderer.sprite != null ? (Vector2)renderer.sprite.bounds.size : Vector2.one;
                float baseScale = 1f / Mathf.Max(bounds.x, bounds.y);
                renderer.transform.localScale = new Vector3(baseScale * sx, baseScale * sy, 1f);
                var color = Color.Lerp(baseColor, flashTint, pulse * .55f);
                color.a = baseColor.a;
                renderer.color = color;
            }
        }

        IEnumerator RotateWorld(Move move)
        {
            float delta = move == Move.Turn ? -90f : 90f;
            int targetTurn = (worldTurn + (move == Move.Turn ? 1 : 3)) & 3;
            yield return RotateWorldDelta(targetTurn, delta, TurnTime);
        }

        IEnumerator RotateWorldDelta(int targetTurn, float delta, float duration)
        {
            PlayRoomTurnAudio();
            float start = -90f * worldTurn;
            Vector3 focus = Room.Fish.transform.position;
            Vector3 pivot = world.InverseTransformPoint(focus);
            rotationFocus = (Vector2)focus;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float k = Mathf.Clamp01(elapsed / duration);
                RotateAround(start + delta * Mathf.SmoothStep(0f, 1f, k), pivot, focus);
                if (k >= .5f) hubActiveTurn = targetTurn;
                yield return null;
            }
            worldTurn = targetTurn & 3;
            hubActiveTurn = worldTurn;
            RotateAround(-90f * worldTurn, pivot, focus);
            rotationFocus = null;
            cameraVelocity = Vector2.zero;
        }

        void RotateAround(float angle, Vector3 pivot, Vector3 focus)
        {
            world.localRotation = Quaternion.Euler(0, 0, angle);
            world.position += focus - world.TransformPoint(pivot);
        }

        Vector2 CameraTarget() => passageFocus ?? rotationFocus ?? (Vector2)Room.Fish.transform.position;

        void ToggleOverview()
        {
            if (busy || dying || introActive || WaterFx.Busy) return;
            CancelUndoHold();
            overview = !overview;
            ForgeUi.SetLabel(overviewButton, overview ? "返回探索" : "潮汐图");
            RefreshGuidance();
        }

        void Undo()
        {
            if (CanUndo) moveRoutine = StartCoroutine(AnimateUndo(quick: false));
        }

        IEnumerator AnimateUndo(bool quick)
        {
            busy = true;
            var room = Room;
            var source = room.State;
            var previous = room.History.Pop();
            var target = previous.State;
            var portalPaths = previous.PortalPaths;
            BoxTransit? reversedBox = null;
            if (previous.BoxTransit.HasValue)
            {
                var bt = previous.BoxTransit.Value;
                reversedBox = new BoxTransit(bt.To, bt.From, new PortalTransit(bt.Portal.Exit, bt.Portal.Entrance));
            }
            if (portalPaths != null)
            {
                foreach (var path in portalPaths)
                {
                    if (path == null) continue;
                    path.Reverse();
                    for (int i = 0; i < path.Count; i++)
                        path[i] = new PortalTransit(path[i].Exit, path[i].Entrance);
                }
            }

            bool moved = source.Fish != target.Fish || source.Boxes.Length != target.Boxes.Length;
            for (int i = 0; i < source.Boxes.Length && !moved; i++)
                moved = source.Boxes[i] != target.Boxes[i];
            for (int i = 0; i < source.Water.Length && !moved; i++)
                moved = source.Water[i] != target.Water[i];

            if (moved || portalPaths != null || reversedBox.HasValue)
            {
                int mostTransits = CountLongestPortalPath(portalPaths);
                if (reversedBox.HasValue) mostTransits = Mathf.Max(1, mostTransits);
                yield return SlideChamber(room, source, target, portalPaths, reversedBox,
                    SlideDuration(room.Level, source, target, mostTransits) * (quick ? .5f : 1f), reversing: true);
            }

            float turnDelta = Mathf.DeltaAngle(-90f * worldTurn, -90f * target.Turn);
            if (Mathf.Abs(turnDelta) > .01f)
                yield return RotateWorldDelta(target.Turn, turnDelta, quick ? UndoQuickTurnTime : UndoTurnTime);

            interactionAudio.PlayGateChanges(room.Level, source, target);
            room.State = target;
            room.Dead = false;
            worldTurn = target.Turn;
            hubActiveTurn = worldTurn;
            DrawState(room, room.State);
            RefreshGuidance();
            RefreshGuideBeacon();
            busy = false;
            moveRoutine = null;
            ScheduleHubRotatePrompt();
            LocalizedLabel.Set(status, "已恢复到上一步。");
        }

        void ResetStateImmediate()
        {
            CancelUndoHold();
            portalFlashes.Clear();
            hubWaterSliding = false;
            rotationFocus = null;
            cameraVelocity = Vector2.zero;
            Room.State = Room.Initial;
            Room.History.Clear();
            Room.Dead = false;
            worldTurn = 0;
            hubActiveTurn = 0;
            hasTurnedInHub = false;
            fishFacing = FishFacing.Right;
            if (Room.Fish != null)
            {
                Room.Fish.flipX = false;
                var idle = fishIdle[(int)fishFacing];
                if (idle != null && idle.Length > 0) Room.Fish.sprite = idle[0];
            }
            world.localPosition = Vector3.zero;
            world.localRotation = Quaternion.identity;
            DrawState(Room, Room.State);
            RefreshGuidance();
            RefreshGuideBeacon();
            ScheduleHubRotatePrompt();
        }

        void ResetRoom()
        {
            if (dying || respawning || overview || introActive || WaterFx.Busy) return;
            if (moveRoutine != null)
            {
                StopCoroutine(moveRoutine);
                moveRoutine = null;
                busy = false;
                hubWaterSliding = false;
                rotationFocus = null;
                portalFlashes.Clear();
            }
            if (busy) return;
            StartCoroutine(ResetRoomRoutine());
        }

        IEnumerator ResetRoomRoutine()
        {
            busy = true;
            Vector2 focus = view.WorldToScreenPoint(CameraTarget());
            yield return WaterFx.CloseAt(focus);
            ResetStateImmediate();
            FocusCamera(CameraTarget());
            yield return new WaitForSecondsRealtime(WaterFx.BlackHoldSeconds);
            yield return WaterFx.OpenAt(focus);
            busy = false;
            LocalizedLabel.Set(status, "已回到潮汐大厅起点。");
        }

        void Hint()
        {
            if (busy || dying || overview || introActive || Room.Dead) return;
            bool tutorial = GameSession.NeedsTutorial;
            if (!tutorial)
            {
                int guideTarget = ResolveGuideTarget();
                if (guideTarget >= 0 && hudCanvas != null && !ShouldDismissChapterGuideSubtitle(guideTarget))
                {
                    StartRippleRouteCue(guideTarget);
                    var overlay = StorySubtitleOverlay.Create(hudCanvas);
                    StartCoroutine(overlay.PlaySequence(
                        new[] { BuildChapterPuzzleGuideLine(guideTarget) },
                        () => ShouldDismissChapterGuideSubtitle(guideTarget)));
                }
            }
            bool touch = WebRuntimeBridge.UseTouchControls;
            int targetExit = tutorial ? TutorialWaterCell : PalaceDoorstepCell(targetChapter);
            string destination = tutorial ? "00 教程" : $"第 {targetChapter + 1} 章";
            if ((tutorial && Room.State.Fish == targetExit) || (!tutorial && PalaceAt(Room.State.Fish) == targetChapter))
            {
                LocalizedLabel.Set(status, touch ? $"点「进入」前往{destination}。" : $"按 F 进入{destination}。");
                return;
            }
            string route = FindSwimRoute(Room.Level, Room.State, targetExit);
            if (string.IsNullOrEmpty(route))
                route = Puzzle.SolveTo(Room.Level, targetExit, Room.State);
            if (string.IsNullOrEmpty(route))
            {
                LocalizedLabel.Set(status, touch
                    ? $"当前水路无法到达{destination}。点「撤销」回退或点「重置」。"
                    : $"当前水路无法到达{destination}。按 Z 回退或 R 重置。");
                return;
            }
            string[] keys = touch
                ? new[] { "↑", "→", "↓", "←", "右转", "左转" }
                : new[] { "↑", "→", "↓", "←", "E 顺时针转", "Q 逆时针转" };
            LocalizedLabel.Set(status, $"去{destination}({route.Length}步)：下一步 {keys[route[0] - '0']}");
        }

        public static string FindSwimRoute(Level level, Position start, int targetCell)
        {
            if (level == null || start == null || targetCell < 0) return null;
            if (start.Fish == targetCell) return "";
            var wet = new HashSet<int>(start.Water);
            if (!wet.Contains(targetCell)) return null;
            var queue = new Queue<(int cell, string route)>();
            var seen = new HashSet<int> { start.Fish };
            queue.Enqueue((start.Fish, ""));
            int[] dx = { 0, 1, 0, -1 };
            int[] dy = { -1, 0, 1, 0 };
            while (queue.Count > 0)
            {
                var (cell, route) = queue.Dequeue();
                int x = cell % level.Width;
                int y = cell / level.Width;
                for (int dir = 0; dir < 4; dir++)
                {
                    int nx = x + dx[dir];
                    int ny = y + dy[dir];
                    if (nx < 0 || nx >= level.Width || ny < 0 || ny >= level.Height) continue;
                    int next = ny * level.Width + nx;
                    if (!wet.Contains(next) || !seen.Add(next)) continue;
                    char tile = level.Tiles[next];
                    if (tile == 'G' || tile == 'M' || tile == 'A') continue;
                    if (tile == 'D' && !start.Gate) continue;
                    if (tile == 'H' && !start.PlateGate) continue;
                    if (start.HasBox(next)) continue;
                    string nextRoute = route + dir;
                    if (next == targetCell) return nextRoute;
                    queue.Enqueue((next, nextRoute));
                }
            }
            return null;
        }

        public void DebugTravelTo(int level) => WaterFx.GoToLevel(level);
    }
}
