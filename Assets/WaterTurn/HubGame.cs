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
        const float TurnTime = .37f;
        const float FlowTime = .17f;
        const float SplashVolume = .55f;

        public static readonly string[] HubMapRows =
        {
            "#####################", // 0
            "#########E###########", // 1  第 5 章宫殿 (9,1)
            "#########.~##########", // 2  第 5 章内室独立水
            "#########..##########", // 3
            "##########o##########", // 4  第 5 章固定泉眼 (10,4)
            "##########M#######E##", // 5  第 5 章薄膜 (10,5) | 第 2 章宫殿 (18,5)
            "##########.#######^##", // 6  第 5 章北侧门洞 | 第 2 章向上单向阀 ^(18,6)
            "##E.G.P.......##2..##", // 7  第 1 章 E(2,7) + 尖刺 G(4,7) + 小鱼起点 P(6,7) | 第 2 章传送门 2(16,7)
            "##....~.......1######", // 8  第 1 章下格安全道 + 垫底水 ~(6,8) | 第 2 章内凹定向传送门 1(14,8)
            "#######.......#######", // 9
            "#######..~~..~#######", // 10 大厅 3 块活水
            "#######s......BoX####", // 11 大厅时效格 s(7,11) | 第 4 章泉眼推箱轨 B(14,11) -> o(15,11) -> X(16,11)
            "########.###.########", // 12
            "########D###H########", // 13 第 3 章石闸 D(8,13) | 第 4 章独立重压石闸 H(12,13)
            "########.###.########", // 14
            "########E###E########", // 15 第 3 章 E(8,15) | 第 4 章 E(12,15)
            "#####################", // 16
        };

        public readonly struct PalaceSpec
        {
            public readonly int Chapter;
            public readonly int X, Y;
            public readonly string ShortName;
            public readonly string Guide;

            public PalaceSpec(int chapter, int x, int y, string shortName, string guide)
            {
                Chapter = chapter;
                X = x;
                Y = y;
                ShortName = shortName;
                Guide = guide;
            }
        }

        public static readonly PalaceSpec[] Palaces =
        {
            new PalaceSpec(0, 2, 7, "一·引水", "西侧通道两格宽，上格有尖刺 G：先向下换到安全水块，再左转绕过尖刺进 01。"),
            new PalaceSpec(1, 18, 5, "二·通行", "东侧凹槽传送门 1→2 仅向右连通密室：穿门后向上顺单向阀 ↑ 进入 02。"),
            new PalaceSpec(2, 8, 15, "三·开关", "西南竖井有石闸 D：先用一股水压住大厅左下时效格 s，同时让载鱼水落进 03。"),
            new PalaceSpec(3, 12, 15, "四·沉箱", "东南石闸 H 认重压板 X：把湿箱 B 推过固定泉眼 o 保水压上 X，永久开闸进 04。"),
            new PalaceSpec(4, 9, 1, "五·换乘", "北侧薄膜 M 挡水过鱼：引水贴膜后穿 M 站上泉眼 o，转室召来内室水换乘进 05。"),
        };

        static readonly Color[] PalaceStone =
        {
            new Color32(128, 194, 154, 255),
            new Color32(118, 174, 224, 255),
            new Color32(176, 146, 214, 255),
            new Color32(218, 178, 108, 255),
            new Color32(212, 134, 152, 255),
        };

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
            public readonly Stack<Position> History = new Stack<Position>();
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

        [Header("Baked Scene References")]
        [SerializeField] Transform bakedWorld;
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
        readonly Sprite[][] fishSwim = new Sprite[4][];
        readonly Sprite[][] fishIdle = new Sprite[4][];
        Sprite[] fishBubbleR, fishBubbleL, fishDozeUp, fishDozeDown;
        float fishAnim, fishIdleAnim, fishOnceClock, fishOnceWait;
        bool fishIsIdle, fishOnceActive;
        FishFacing fishFacing = FishFacing.Right;
        Transform world;
        [SerializeField, HideInInspector] SpriteRenderer backdrop;
        [SerializeField, HideInInspector] Transform generated;
        [SerializeField, HideInInspector] Sprite runtimeSolid;
        Sprite solid;
        AudioSource splashSource;
        AudioClip[] splashClips;
        int lastSplash = -1;
        Button overviewButton;
        Text title, goal, status, sceneTitle, guideBannerText;
        RectTransform guideBanner;
        SpriteRenderer guideRing;
        int targetChapter;
        int worldTurn;
        bool hasTurnedInHub;
        bool introActive;
        Image upperMatte, lowerMatte;
        CanvasGroup hudGroup;
        float cinematic, nextUndo, nextSwim;
        bool busy, dying, overview;
        Vector2? passageFocus, rotationFocus;
        Vector2 cameraVelocity;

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
            if (runtimeSolid != null) Destroy(runtimeSolid);
            generated = new GameObject("Tidal cave runtime").transform;
            generated.SetParent(transform, false);

            int returned = GameSession.ReturnLevel;
            int returnedChapter = GameSession.ConsumeReturnChapter();
            GameSession.ReturnLevel = -1;
            GameSession.LastCompletedLevel = -1;
            targetChapter = returnedChapter >= 0 ? Mathf.Clamp(returnedChapter, 0, Palaces.Length - 1) : 0;

            LoadArt(null);
            LoadSplashAudio();
            BuildWorld();
            BuildHud();
            SelectTarget(targetChapter);
            RefreshOnboarding();

            if (returned >= 0)
            {
                FocusCamera(CameraTarget());
                int ch = Campaign.Chapter(returned);
                if (ch >= 0 && ch < Palaces.Length)
                    status.text = GameSession.IsChapterCleared(ch)
                        ? $"已通关第 {ch + 1} 章。可继续旋转大厅探索其余宫殿。"
                        : $"已从第 {ch + 1} 章返回潮汐大厅。";
            }
            else if (!GameSession.IsChapterCleared(0))
            {
                StartCoroutine(OpeningOverviewRoutine());
            }
            else
            {
                FocusCamera(CameraTarget());
            }
        }

        void LoadArt(Sprite overrideWhite)
        {
            solid = overrideWhite != null ? overrideWhite : LoadSolidSprite();
            if (overrideWhite == null && solid != Resources.Load<Sprite>("Art/Hub/hub_white"))
                runtimeSolid = solid;
            water = ForgeBoard.BrushSprite('~');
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

        void PlaySplash()
        {
            if (splashSource == null || splashClips == null || splashClips.Length == 0) return;
            int pick = splashClips.Length == 1
                ? 0
                : (lastSplash + 1 + UnityEngine.Random.Range(0, splashClips.Length - 1)) % splashClips.Length;
            lastSplash = pick;
            splashSource.Stop();
            splashSource.pitch = UnityEngine.Random.Range(.94f, 1.06f);
            splashSource.PlayOneShot(splashClips[pick], SplashVolume);
        }

        void OnDestroy()
        {
            if (backdrop != null) Destroy(backdrop.gameObject);
            if (runtimeSolid != null) Destroy(runtimeSolid);
        }

        void BuildWorld()
        {
            view = Camera.main;
            if (view == null) view = new GameObject("Map Camera").AddComponent<Camera>();
            view.orthographic = true;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Ink;
            view.transform.rotation = Quaternion.identity;
            Sprite bg = Resources.Load<Sprite>("Art/Background/bg_board");
            if (bg != null) backdrop = SpriteAt(view.transform, "Cave backdrop", bg, Vector2.zero, 1,
                new Color32(84, 112, 123, 255), -98);

            var level = new Level("潮汐大厅", "旋转大厅并顺水游向五座宫殿入口。", HubMapRows);
            if (HasValidBakedScene(level))
            {
                world = bakedWorld;
                world.localPosition = Vector3.zero;
                world.localRotation = Quaternion.identity;
                Room = new Chamber(level, bakedRoom, bakedWater, bakedBoxes, bakedMechanisms, bakedGateFrames, bakedFish);
                Room.Initial = Room.State;
                Room.PortalCells.AddRange(bakedPortalCells);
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
                return;
            }

            world = new GameObject("Rotating palace map").transform;
            world.SetParent(generated, false);
            Room = BuildBoardHierarchy(world, level, false);
        }

        bool HasValidBakedScene(Level level)
        {
            return bakedWorld != null && bakedRoom != null && bakedFish != null &&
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
            Color sealColor = cleared ? new Color32(255, 224, 138, 255) : Aqua;
            seal.color = sealColor;
            var facade = seal.transform.parent;
            if (facade == null) return;
            foreach (var tm in facade.GetComponentsInChildren<TextMesh>(true))
            {
                if (tm.gameObject.name.StartsWith("0"))
                {
                    tm.text = (chapter + 1).ToString("00") + (cleared ? " ✓" : "");
                    tm.color = sealColor;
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
                SpriteAt(dynamicRoot, "Fish", fishSprite, Vector2.zero, .83f, Paper, 7));
            room.Initial = room.State;

            string[] rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++)
                rows[y] = level.Tiles.Substring(y * level.Width, level.Width);

            for (int i = 0; i < level.Tiles.Length; i++)
            {
                char type = level.Tiles[i];
                Vector2 at = room.Cell(i);
                int x = i % level.Width, y = i / level.Width;
                if (type == '#' && !HasOpenNeighbor(rows, x, y))
                    continue;
                Sprite ground = type == '#' ? ForgeTerrain.Wall(rows, x, y) : ForgeTerrain.Floor;
                Color stone = type == '#' ? new Color32(84, 117, 119, 255) :
                    type == 'o' ? new Color32(72, 132, 134, 255) : CaveFloor;
                SpriteAt(terrainRoot, $"Tile_{x}_{y}", ground, at, 1.015f, stone, 0);

                switch (type)
                {
                    case '1':
                    case '2':
                        mechanisms[i] = SpriteAt(mechRoot, "Portal " + type, WaterGame.PortalSprite, at, .9f, Color.white, 5);
                        room.PortalCells.Add(i);
                        Mark(mechRoot, at + new Vector2(0, .36f), type.ToString(), Aqua, 6);
                        break;
                    case 'D':
                    case 'H':
                        Color frameTint = type == 'H' ? Bronze : new Color(1f, .757f, .486f, 1f);
                        mechanisms[i] = SpriteAt(mechRoot, "Gate " + type, gateDoor != null ? gateDoor : gate,
                            at, .70f, Paper, 5);
                        gateFrames[i] = SpriteAt(mechRoot, "GateFrame " + type, gate, at, .94f, frameTint, 6);
                        break;
                    case 's':
                        mechanisms[i] = SpriteAt(mechRoot, "TimedSensor", sensor, at, .76f, Warning, 2);
                        break;
                    case 'X':
                    case 'x':
                        mechanisms[i] = SpriteAt(mechRoot, "Plate", solid, at, .76f, new Color32(134, 152, 166, 255), 2);
                        SpriteAt(mechanisms[i].transform, "Inset", solid, Vector2.zero, .72f,
                            new Color32(24, 38, 48, 255), 2);
                        Mark(mechRoot, at, "X", Paper, 4);
                        break;
                    case 'r':
                        mechanisms[i] = SpriteAt(mechRoot, "Reverse", sensor, at, .74f,
                            new Color32(236, 116, 92, 255), 5);
                        Mark(mechRoot, at, "⇄", Paper, 6);
                        break;
                    case 'M':
                        SpriteAt(mechRoot, "Membrane", membrane, at, .92f, Paper, 4);
                        break;
                    case 'o':
                        SpriteAt(terrainRoot, "SpringRing", solid, at, .88f, new Color32(142, 240, 232, 110), 1);
                        break;
                    case 'G':
                        if (grate != null) SpriteAt(mechRoot, "Grate", grate, at, .96f, Paper, 4);
                        else Mark(mechRoot, at, "▲▲", Warning, 5);
                        break;
                    case '^':
                    case '>':
                    case 'v':
                    case '<':
                        int dir = type == '^' ? 0 : type == '>' ? 1 : type == 'v' ? 2 : 3;
                        var socket = SpriteAt(mechRoot, "ValveSocket", solid, at, .74f, new Color32(26, 40, 50, 235), 5);
                        var arrowGo = new GameObject("Arrow");
                        arrowGo.transform.SetParent(socket.transform, false);
                        arrowGo.transform.localRotation = Quaternion.Euler(0, 0,
                            dir == 0 ? 0 : dir == 1 ? -90 : dir == 2 ? 180 : 90);
                        Mark(arrowGo.transform, Vector2.zero, "↑", new Color32(150, 245, 240, 255), 6);
                        room.ValveArrows.Add((arrowGo.transform, dir));
                        break;
                }
            }

            for (int i = 0; i < drops.Length; i++)
            {
                bool isSpring = level.Tiles[level.Start.Water[i]] == 'o';
                drops[i] = SpriteAt(dynamicRoot, isSpring ? $"SpringWater_{i}" : $"Water_{i}", water, Vector2.zero,
                    1.015f, isSpring ? new Color32(118, 224, 218, 220) : Color.white, 3);
            }
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = SpriteAt(dynamicRoot, $"Crate_{i}", crate, Vector2.zero, .84f, Color.white, 6);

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

        SpriteRenderer BuildPalaceGate(Transform parent, int chapter, Vector2 at, bool checkCleared)
        {
            var facade = new GameObject($"Palace_{chapter + 1:00}_{Palaces[chapter].ShortName}").transform;
            facade.SetParent(parent, false);
            facade.localPosition = at;
            facade.localScale = Vector3.one * .58f;
            Color stone = PalaceStone[chapter];
            Color shadow = Color.Lerp(stone, Ink, .68f);
            Sprite block = ForgeTerrain.WallPreview;
            bool cleared = checkCleared && GameSession.IsChapterCleared(chapter);
            Color sealColor = cleared ? new Color32(255, 224, 138, 255) : Aqua;

            GateStone(facade, "Recess", solid, new Vector2(0, -.24f), new Vector2(1.38f, 1.62f), Ink, 2);
            GateStone(facade, "Bridge", ForgeTerrain.Floor, new Vector2(0, -.9f), new Vector2(1.22f, 1.36f), stone, -2);
            GateStone(facade, "Weathered lintel", block, new Vector2(0, .94f), new Vector2(2.51f, .42f), stone, 4);
            GateStone(facade, "Stepped cornice", block, new Vector2(0, 1.18f), new Vector2(2.11f, .28f), shadow, 5);
            GateStone(facade, "Keystone", block, new Vector2(0, 1.22f), new Vector2(.68f, .63f), stone, 6);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .93f;
                GateStone(facade, "Stone column", block, new Vector2(x, -.22f), new Vector2(.50f, 1.48f), stone, 4);
                GateStone(facade, "Column edge", solid, new Vector2(x + side * .12f, -.22f), new Vector2(.08f, 1.34f), shadow, 5);
                GateStone(facade, "Column foot", block, new Vector2(x, -.96f), new Vector2(.77f, .29f), shadow, 5);
                GateStone(facade, "Lamp", pearl, new Vector2(side * 1.31f, .31f), new Vector2(.27f, .27f), sealColor, 6);
                var shoulder = GateStone(facade, "Arch shoulder", block,
                    new Vector2(side * .72f, .69f), new Vector2(.53f, .66f), stone, 5);
                shoulder.localRotation = Quaternion.Euler(0, 0, -side * 30f);
                GateStone(facade, "Moss seam", membrane, new Vector2(side * 1.2f, -.58f),
                    new Vector2(.27f, .73f), new Color32(112, 139, 90, 196), 5);
            }
            var seal = SpriteAt(facade, "Tidal seal", WaterGame.PortalSprite,
                new Vector2(0, -.16f), .85f, sealColor, 6);
            string tag = (chapter + 1).ToString("00") + (cleared ? " ✓" : "");
            Mark(facade, new Vector2(0, 1.23f), tag, sealColor, 7);
            Mark(facade, new Vector2(0, -1.55f), Palaces[chapter].ShortName, stone, 7);
            return seal;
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

        static void Mark(Transform parent, Vector2 at, string symbol, Color color, int order = 5)
        {
            var marker = new GameObject(symbol);
            marker.transform.SetParent(parent, false);
            marker.transform.localPosition = at;
            var mesh = marker.AddComponent<TextMesh>();
            mesh.font = ForgeUi.UiFont;
            mesh.fontSize = 48;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.characterSize = .105f;
            mesh.color = color;
            mesh.text = symbol;
            var renderer = marker.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.sortingOrder = order;
        }

        static Image BuildMatte(Transform parent, bool upper)
        {
            float edge = upper ? 1 : 0;
            var matte = ForgeUi.Box(parent, "Cinematic matte", new Color32(4, 8, 11, 255), 0, 0, 0, 0);
            var rect = matte.rectTransform;
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.pivot = new Vector2(.5f, edge);
            return matte;
        }

        static Button ActionButton(Transform parent, string label, int x, int y, int width, Action click)
        {
            var button = ForgeUi.Button(parent, label, 17, Control, Paper, x, y, width, 42, click);
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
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

        void BuildHud()
        {
            var canvas = new GameObject("Route HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(generated, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (EventSystem.current == null)
                new GameObject("Map Input", typeof(EventSystem), typeof(InputSystemUIInputModule))
                    .transform.SetParent(generated, false);

            var hud = ForgeUi.Node(canvas.transform, "HUD");
            hud.anchorMin = hud.anchorMax = hud.pivot = new Vector2(.5f, .5f);
            hud.anchoredPosition = Vector2.zero;
            hud.sizeDelta = scaler.referenceResolution;
            hudGroup = hud.gameObject.AddComponent<CanvasGroup>();
            overviewButton = ActionButton(hud, "潮汐图 · Tab", 41, 29, 148, ToggleOverview);

            ForgeUi.Box(hud, "Objective", Glass, 25, 88, 326, 186);
            title = ForgeUi.Label(hud, "", 22, Paper, TextAnchor.MiddleLeft, 41, 94, 294, 34);
            goal = ForgeUi.Label(hud, "", 15, Muted, TextAnchor.UpperLeft, 41, 132, 294, 52);
            status = ForgeUi.Label(hud, "", 15, Aqua, TextAnchor.MiddleLeft, 41, 186, 294, 28);

            for (int i = 0; i < Palaces.Length; i++)
            {
                int ch = i;
                string mark = GameSession.IsChapterCleared(ch) ? $"{ch + 1}✓" : $"{ch + 1}";
                var btn = ForgeUi.Button(hud, mark, 15, Control, Paper, 41 + i * 58, 222, 52, 34, () => SelectTarget(ch));
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                targetButtons[i] = btn;
            }

            ActionButton(hud, "Q 左转", 40, 650, 100, () => Play(Move.TurnLeft));
            ActionButton(hud, "E 右转", 146, 650, 100, () => Play(Move.Turn));
            ActionButton(hud, "H 提示", 252, 650, 93, Hint);
            ActionButton(hud, "Z 撤回", 351, 650, 93, Undo);
            ActionButton(hud, "R 重置", 450, 650, 93, ResetRoom);
            if (GameSession.HiddenUnlocked)
                ActionButton(hud, "回声暗门", 1098, 650, 148, () => WaterFx.GoToLevel(Campaign.VisibleLevels));

            guideBanner = ForgeUi.Box(hud, "Onboarding", Glass, 576, 646, 500, 44).rectTransform;
            guideBannerText = ForgeUi.Label(hud, "", 15, Aqua, TextAnchor.MiddleCenter, 586, 646, 480, 44);

            upperMatte = BuildMatte(canvas.transform, true);
            lowerMatte = BuildMatte(canvas.transform, false);
            var titleFrame = ForgeUi.Node(canvas.transform, "Cinematic title");
            titleFrame.anchorMin = titleFrame.anchorMax = titleFrame.pivot = new Vector2(.5f, .5f);
            titleFrame.anchoredPosition = Vector2.zero;
            titleFrame.sizeDelta = scaler.referenceResolution;
            sceneTitle = ForgeUi.Label(titleFrame, "", 29, Paper, TextAnchor.MiddleCenter, 320, 543, 640, 50);
            sceneTitle.enabled = false;
        }

        void SelectTarget(int chapter)
        {
            targetChapter = Mathf.Clamp(chapter, 0, Palaces.Length - 1);
            for (int i = 0; i < targetButtons.Length; i++)
            {
                if (targetButtons[i] == null) continue;
                var img = targetButtons[i].GetComponent<Image>();
                if (img != null) img.color = i == targetChapter ? ControlActive : Control;
            }
            RefreshGuidance();
        }

        void AnimateHallFish(float dt)
        {
            if (dying) return;
            var visible = Room.Fish;
            if (visible == null) return;

            bool idle = !busy && !WaterFx.Busy && passageFocus == null && !introActive;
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

        static int PalaceCell(int chapter)
        {
            var p = Palaces[chapter];
            return p.Y * HubMapRows[0].Length + p.X;
        }

        static int PalaceAt(int cell)
        {
            for (int i = 0; i < Palaces.Length; i++)
                if (PalaceCell(i) == cell) return i;
            return -1;
        }

        void Play(Move move)
        {
            if (busy || dying || overview || introActive || WaterFx.Busy) return;
            if (Room.Dead) return;
            var room = Room;
            var paths = room.Level.HasPortal ? new List<PortalTransit>[room.State.Water.Length] : null;
            Position next = Puzzle.Apply(room.Level, room.State, move, out Block block, paths, out var boxTransit);
            bool fatal = false;
            if (next == null && block == Block.Grate)
            {
                next = Puzzle.ApplyLethal(room.Level, room.State, move, out fatal);
                paths = null;
            }
            if (next == null)
            {
                status.text = block == Block.Arrow ? "只能沿箭头穿过单向阀。" :
                    block == Block.Crate ? "箱子前方没有可以推入的格子。" : "小鱼只能游向有水的格子。";
                return;
            }

            if (move == Move.Up) fishFacing = FishFacing.Up;
            else if (move == Move.Right) fishFacing = FishFacing.Right;
            else if (move == Move.Down) fishFacing = FishFacing.Down;
            else if (move == Move.Left) fishFacing = FishFacing.Left;
            else hasTurnedInHub = true;

            Room.History.Push(room.State);
            StartCoroutine(AnimateMove(room, move, next, fatal, paths, boxTransit));
        }

        IEnumerator AnimateMove(Chamber room, Move move, Position next, bool fatal,
            List<PortalTransit>[] paths, BoxTransit? boxTransit)
        {
            busy = true;
            Position start = room.State;
            if (move == Move.Turn || move == Move.TurnLeft)
            {
                PlaySplash();
                yield return RotateWorld(move);
                if (next.Fish != start.Fish)
                {
                    Vector2 delta = world.TransformVector(room.Cell(next.Fish) - room.Cell(start.Fish));
                    fishFacing = FishArt.FacingOf(delta * 100f, fishFacing);
                }
            }

            int hops = boxTransit.HasValue ? 1 : 0;
            if (paths != null)
                foreach (var path in paths)
                    if (path != null) hops = Mathf.Max(hops, path.Count);
            float duration = FlowTime + .24f * hops;
            int movingBox = -1;
            if (boxTransit.HasValue) movingBox = Array.IndexOf(start.Boxes, boxTransit.Value.From);
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / duration);
                for (int i = 0; i < room.Water.Length; i++)
                {
                    if (start.Water[i] == next.Water[i] && i != next.Rider) continue;
                    var path = paths?[i];
                    Vector2 at = FlowPosition(room, start.Water[i], next.Water[i], path, t, out float size);
                    room.Water[i].transform.localPosition = at;
                    Size(room.Water[i], 1.015f * size);
                    if (i == next.Rider)
                    {
                        Vector2 fishAt = start.Rider == next.Rider || t > .99f ? at :
                            Vector2.Lerp(room.Cell(start.Fish), at, t);
                        FaceFish(room, fishAt, .83f * size);
                    }
                }
                for (int i = 0; i < room.Boxes.Length; i++)
                {
                    int from = start.Boxes[i];
                    int to = next.HasBox(from) ? from : Array.Find(next.Boxes, cell => !start.HasBox(cell));
                    if (i == movingBox && boxTransit.HasValue)
                    {
                        var transit = boxTransit.Value;
                        room.Boxes[i].transform.localPosition = FlowPosition(room, from, transit.To,
                            transit.Portal, t, out float size);
                        Size(room.Boxes[i], .84f * size);
                    }
                    else
                        room.Boxes[i].transform.localPosition = Vector2.Lerp(room.Cell(from), room.Cell(to), t);
                }
                yield return null;
            }
            room.State = next;
            room.Dead = fatal || Puzzle.OnGate(room.Level, next);
            DrawState(room, next);
            RefreshOnboarding();
            busy = false;
            if (room.Dead)
            {
                StartCoroutine(DeathSequence(fatal
                    ? "小鱼撞上了尖刺 —— 冷光一闪。"
                    : "小鱼碰到了闭合石闸 —— 冷光一闪。"));
                yield break;
            }

            int palace = PalaceAt(next.Fish);
            if (palace >= 0)
            {
                int startLevel = GameSession.BeginHubChapter(palace);
                yield return EnterLevelScene(startLevel, palace);
                yield break;
            }

            if (!start.PlateGate && next.PlateGate)
                status.text = "木箱压住重压板，第 4 章石闸 H 已永久打开！";
            else if (start.Gate != next.Gate)
                status.text = next.Gate ? "时效感应格被压住，第 3 章石闸 D 已打开。" : "感应格失去压力，石闸 D 关闭。";
            else if (Puzzle.Reversed(room.Level, start) != Puzzle.Reversed(room.Level, next))
                status.text = Puzzle.Reversed(room.Level, next) ? "反向按钮已按下，单向阀翻转 180°。" : "反向按钮松开，单向阀恢复。";
            else
                status.text = "";
            RefreshGuidance();
        }

        IEnumerator DeathSequence(string reason)
        {
            if (dying) yield break;
            dying = true;
            busy = true;
            status.text = reason;
            if (Room.Fish != null) Room.Fish.flipX = fishFacing == FishFacing.Left;
            StartCoroutine(PlayDeathAnimation());
            Vector2 screen = view != null && Room.Fish != null
                ? (Vector2)view.WorldToScreenPoint(Room.Fish.transform.position)
                : new Vector2(Screen.width * .5f, Screen.height * .5f);
            yield return WaterFx.Instance.DeathBlast(screen);
            ResetStateImmediate();
            FocusCamera(CameraTarget());
            yield return WaterFx.Open(.4f);
            dying = false;
            busy = false;
            status.text = "已回到潮汐大厅起点。";
        }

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

        Vector2 FlowPosition(Chamber room, int from, int to, List<PortalTransit> path, float t, out float scale)
        {
            scale = 1;
            if (path == null || path.Count == 0) return Vector2.Lerp(room.Cell(from), room.Cell(to), t);
            float leg = t * (path.Count + 1);
            int index = Mathf.Min((int)leg, path.Count);
            float progress = leg - index;
            int origin = index == 0 ? from : path[index - 1].Exit;
            int target = index == path.Count ? to : path[index].Entrance;
            if (index > 0 && progress < .55f)
                room.Mechanisms[origin].sprite = WaterGame.PortalFlashFrame(.5f + progress * .9f);
            if (index < path.Count && progress > .55f)
                room.Mechanisms[target].sprite = WaterGame.PortalFlashFrame((progress - .55f) * 1.1f);
            if (index > 0) scale = Mathf.Min(scale, .06f + progress * 3);
            if (index < path.Count) scale = Mathf.Min(scale, .06f + (1 - progress) * 3);
            return Vector2.Lerp(room.Cell(origin), room.Cell(target), progress);
        }

        Vector2 FlowPosition(Chamber room, int from, int to, PortalTransit transit, float t, out float scale)
        {
            bool entering = t < .5f;
            float progress = entering ? t * 2 : (t - .5f) * 2;
            if ((entering && progress > .55f) || (!entering && progress < .55f))
                room.Mechanisms[entering ? transit.Entrance : transit.Exit].sprite = WaterGame.PortalFlashFrame(t);
            scale = Mathf.Clamp(.06f + (entering ? 1 - progress : progress) * 3, .06f, 1);
            return Vector2.Lerp(room.Cell(entering ? from : transit.Exit),
                room.Cell(entering ? transit.Entrance : to), progress);
        }

        void DrawState(Chamber room, Position state)
        {
            for (int i = 0; i < room.Water.Length; i++)
            {
                bool isSpring = room.Level.Tiles[state.Water[i]] == 'o';
                room.Water[i].transform.localPosition = room.Cell(state.Water[i]);
                room.Water[i].color = isSpring ? new Color32(118, 224, 218, 220) : Paper;
                Size(room.Water[i], 1.015f);
            }
            for (int i = 0; i < room.Boxes.Length; i++)
            {
                room.Boxes[i].transform.localPosition = room.Cell(state.Boxes[i]);
                Size(room.Boxes[i], .84f);
            }
            room.Fish.color = room.Dead ? Warning : Paper;
            FaceFish(room, room.Cell(state.Fish), .83f);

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
                        token.color = state.Gate ? new Color32(140, 210, 200, 60) : Paper;
                        if (room.GateFrames[i] != null)
                            room.GateFrames[i].color = state.Gate ? Aqua : new Color(1f, .757f, .486f, 1f);
                        break;
                    case 'H':
                        token.color = state.PlateGate ? new Color32(140, 210, 200, 60) : Paper;
                        if (room.GateFrames[i] != null)
                            room.GateFrames[i].color = state.PlateGate ? Aqua : Bronze;
                        break;
                    case 's':
                        token.color = Array.IndexOf(state.Water, i) >= 0 ? Aqua : Warning;
                        break;
                    case 'X':
                    case 'x':
                        token.color = state.HasBox(i) ? Aqua : new Color32(134, 152, 166, 255);
                        break;
                    case 'r':
                        token.color = reversed ? Aqua : new Color32(236, 116, 92, 255);
                        break;
                }
            }
        }

        IEnumerator EnterLevelScene(int level, int chapter)
        {
            if (busy || WaterFx.Busy) yield break;
            busy = true;
            overview = false;
            hudGroup.interactable = false;
            var room = Room;
            SpriteRenderer riderWater = room.Water[room.State.Rider];
            Vector2 from = CameraTarget();
            Vector2 fishAt = room.Fish.transform.position;
            Vector2 exitAt = room.Root.TransformPoint(room.Cell(PalaceCell(chapter)));
            Color fishColor = room.Fish.color;
            sceneTitle.enabled = true;
            sceneTitle.text = $"第 {chapter + 1} 章 · {Campaign.Levels[level].Name}";
            var seal = palaceSeals[chapter];
            for (float t = 0; t < .96f; t += Time.unscaledDeltaTime)
            {
                cinematic = Mathf.SmoothStep(0, 1, t / .96f);
                passageFocus = Vector2.Lerp(from, Vector2.Lerp(fishAt, exitAt, .38f), cinematic);
                upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0, 110 * cinematic);
                hudGroup.alpha = 1 - Mathf.Clamp01(t * 4);
                sceneTitle.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.Clamp01(t * 3 - .5f));
                float pull = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.31f, .92f, t));
                Size(room.Fish, Mathf.Lerp(.83f, .06f, pull));
                Size(riderWater, Mathf.Lerp(1.015f, .15f, pull));
                room.Fish.color = new Color(fishColor.r, fishColor.g, fishColor.b, 1 - pull);
                if (seal != null) seal.sprite = WaterGame.PortalFlashFrame(cinematic);
                yield return null;
            }
            WaterFx.GoToLevel(level);
        }

        IEnumerator OpeningOverviewRoutine()
        {
            introActive = true;
            Vector2 overviewPos = world != null ? (Vector2)world.position : Vector2.zero;
            float overviewZoom = Mathf.Max(10.5f, 13.5f / Mathf.Max(.5f, view.aspect));
            float playZoom = Mathf.Max(6.5f, 9.2f / Mathf.Max(.5f, view.aspect));
            FocusCamera(overviewPos);
            view.orthographicSize = overviewZoom;
            if (guideBanner != null) guideBanner.gameObject.SetActive(true);
            if (guideBannerText != null) guideBannerText.text = "潮汐大厅 · 五座宫殿环绕四周（按任意键跳过）";

            for (float t = 0f; t < 1.4f; t += Time.unscaledDeltaTime)
            {
                if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) break;
                yield return null;
            }

            Vector2 endPos = CameraTarget();
            for (float t = 0f; t < 1.05f; t += Time.unscaledDeltaTime)
            {
                if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) break;
                float k = Mathf.SmoothStep(0f, 1f, t / 1.05f);
                FocusCamera(Vector2.Lerp(overviewPos, endPos, k));
                view.orthographicSize = Mathf.Lerp(overviewZoom, playZoom, k);
                yield return null;
            }

            FocusCamera(endPos);
            view.orthographicSize = playZoom;
            introActive = false;
            RefreshOnboarding();
        }

        void RefreshOnboarding()
        {
            if (guideBanner == null || guideBannerText == null) return;
            if (GameSession.IsChapterCleared(0) || Room == null || introActive)
            {
                guideBanner.gameObject.SetActive(false);
                if (guideRing != null) guideRing.gameObject.SetActive(false);
                return;
            }

            guideBanner.gameObject.SetActive(true);
            int fx = Room.State.Fish % Room.Level.Width;
            int fy = Room.State.Fish / Room.Level.Width;

            if (!hasTurnedInHub && fx == 6 && fy == 7)
            {
                guideBannerText.text = "引导 1/3 · 按 S / ↓ 游到下方安全水块，避开前方尖刺";
                SetGuideBeacon(6, 8);
            }
            else if (!hasTurnedInHub)
            {
                guideBannerText.text = "引导 2/3 · 按 Q 左转（或 E 右转）旋转房间，乘水流穿过安全道";
                SetGuideBeacon(4, 8);
            }
            else
            {
                guideBannerText.text = "引导 3/3 · 游进 01 宫殿开启第 1 章 · 按 Tab 随时俯瞰五座宫殿";
                SetGuideBeacon(2, 7);
            }
        }

        void SetGuideBeacon(int gx, int gy)
        {
            if (guideRing == null || Room == null) return;
            guideRing.gameObject.SetActive(true);
            guideRing.transform.localPosition = Room.Cell(gy * Room.Level.Width + gx);
        }

        void RefreshGuidance()
        {
            var spec = Palaces[targetChapter];
            title.text = $"潮汐大厅 · 目标 {spec.ShortName}";
            goal.text = overview
                ? "五座宫殿环绕潮汐大厅。按 Tab 返回探索，或点击下方 1–5 切换提示。"
                : spec.Guide;
        }

        void Update()
        {
            if (Room == null || busy || dying || WaterFx.Busy) return;
            foreach (int cell in Room.PortalCells) Room.Mechanisms[cell].sprite = WaterGame.PortalIdleFrame();
            if (introActive) return;
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.tabKey.wasPressedThisFrame) ToggleOverview();
            else if (keys.hKey.wasPressedThisFrame) Hint();
            else if (keys.rKey.wasPressedThisFrame) ResetRoom();
            else if (keys.zKey.wasPressedThisFrame || (keys.zKey.isPressed && Time.unscaledTime >= nextUndo))
            {
                Undo();
                nextUndo = Time.unscaledTime + (keys.zKey.wasPressedThisFrame ? .35f : .12f);
            }
            else if (keys.qKey.wasPressedThisFrame) Play(Move.TurnLeft);
            else if (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Play(Move.Turn);
            else if (!overview) ReadSwimInput(keys);
        }

        void ReadSwimInput(Keyboard keys)
        {
            Move? move = SwimDirection(keys, true);
            if (!move.HasValue && Time.unscaledTime >= nextSwim)
                move = SwimDirection(keys, false);
            if (!move.HasValue) return;

            nextSwim = Time.unscaledTime + .12f;
            Play(move.Value);
        }

        static Move? SwimDirection(Keyboard keys, bool pressedThisFrame)
        {
            bool Active(UnityEngine.InputSystem.Controls.KeyControl key) =>
                pressedThisFrame ? key.wasPressedThisFrame : key.isPressed;

            if (Active(keys.wKey) || Active(keys.upArrowKey)) return Move.Up;
            if (Active(keys.dKey) || Active(keys.rightArrowKey)) return Move.Right;
            if (Active(keys.sKey) || Active(keys.downArrowKey)) return Move.Down;
            if (Active(keys.aKey) || Active(keys.leftArrowKey)) return Move.Left;
            return null;
        }

        void LateUpdate()
        {
            if (view == null || Room == null) return;
            AnimateHallFish(Time.unscaledDeltaTime);
            if (Room.Fish != null && world != null)
                Room.Fish.transform.localRotation = Quaternion.Euler(0, 0, -world.localEulerAngles.z);
            if (guideRing != null && guideRing.gameObject.activeSelf)
            {
                float pulse = .78f + .16f * Mathf.Sin(Time.unscaledTime * 3.8f);
                Size(guideRing, pulse);
                var c = guideRing.color;
                c.a = .45f + .35f * Mathf.Sin(Time.unscaledTime * 3.8f);
                guideRing.color = c;
            }
            if (!introActive)
            {
                Vector2 target = overview ? (Vector2)world.position : CameraTarget();
                FocusCamera(Vector2.SmoothDamp(view.transform.position, target, ref cameraVelocity,
                    .28f, Mathf.Infinity, Time.unscaledDeltaTime));
                float zoom = overview ? Mathf.Max(10.5f, 13.5f / view.aspect) : Mathf.Max(6.5f, 9.2f / view.aspect);
                zoom *= Mathf.Lerp(1f, .71f, cinematic);
                view.orthographicSize = Mathf.Lerp(view.orthographicSize, zoom, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            }
            if (backdrop == null) return;
            Vector2 size = backdrop.sprite.bounds.size;
            float scale = 2 * view.orthographicSize * Mathf.Max(view.aspect / size.x, 1f / size.y);
            backdrop.transform.localScale = new Vector3(scale, scale, 1);
            backdrop.transform.localPosition = new Vector3(0, 0, 24);
        }

        IEnumerator RotateWorld(Move move)
        {
            float start = -90 * worldTurn;
            float delta = move == Move.Turn ? -90 : 90;
            Vector3 focus = Room.Fish.transform.position;
            Vector3 pivot = world.InverseTransformPoint(focus);
            rotationFocus = (Vector2)focus;
            for (float elapsed = 0; elapsed < TurnTime; elapsed += Time.unscaledDeltaTime)
            {
                RotateAround(start + delta * Mathf.SmoothStep(0, 1, elapsed / TurnTime), pivot, focus);
                yield return null;
            }
            worldTurn = (worldTurn + (move == Move.Turn ? 1 : 3)) % 4;
            RotateAround(-90 * worldTurn, pivot, focus);
            rotationFocus = null;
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
            overview = !overview;
            ForgeUi.SetLabel(overviewButton, overview ? "返回探索 · Tab" : "潮汐图 · Tab");
            RefreshGuidance();
        }

        void Undo()
        {
            if (busy || dying || overview || introActive || WaterFx.Busy || Room.History.Count == 0) return;
            Vector3 focus = Room.Fish.transform.position;
            Room.State = Room.History.Pop();
            Room.Dead = false;
            worldTurn = Room.State.Turn;
            Vector3 pivot = world.InverseTransformPoint(Room.Root.TransformPoint(Room.Cell(Room.State.Fish)));
            RotateAround(-90 * worldTurn, pivot, focus);
            DrawState(Room, Room.State);
            RefreshGuidance();
            RefreshOnboarding();
            status.text = "已回退一步。";
        }

        void ResetStateImmediate()
        {
            Room.State = Room.Initial;
            Room.History.Clear();
            Room.Dead = false;
            worldTurn = 0;
            hasTurnedInHub = false;
            fishFacing = FishFacing.Right;
            if (Room.Fish != null) Room.Fish.flipX = false;
            world.localPosition = Vector3.zero;
            world.localRotation = Quaternion.identity;
            DrawState(Room, Room.State);
            RefreshGuidance();
            RefreshOnboarding();
        }

        void ResetRoom()
        {
            if (busy || dying || overview || introActive || WaterFx.Busy) return;
            StartCoroutine(ResetRoomRoutine());
        }

        IEnumerator ResetRoomRoutine()
        {
            busy = true;
            yield return WaterFx.Close(.28f);
            ResetStateImmediate();
            FocusCamera(CameraTarget());
            yield return new WaitForSecondsRealtime(.08f);
            yield return WaterFx.Open(.28f);
            busy = false;
            status.text = "已回到潮汐大厅起点。";
        }

        void Hint()
        {
            if (busy || dying || overview || introActive || Room.Dead) return;
            int targetExit = PalaceCell(targetChapter);
            string route = Puzzle.SolveTo(Room.Level, targetExit, Room.State);
            if (string.IsNullOrEmpty(route))
            {
                status.text = $"当前水路无法到达第 {targetChapter + 1} 章。按 Z 回退或 R 重置。";
                return;
            }
            string[] keys = { "↑", "→", "↓", "←", "E 顺时针转", "Q 逆时针转" };
            status.text = $"去第 {targetChapter + 1} 章({route.Length}步)：下一步 {keys[route[0] - '0']}";
        }

        public void DebugTravelTo(int level) => WaterFx.GoToLevel(level);
    }
}
