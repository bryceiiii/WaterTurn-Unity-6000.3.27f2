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
        const float TurnTime = .23f;
        const float FlowTime = .24f;
        static readonly Vector2Int[] Locations =
        {
            new Vector2Int(0, 0), new Vector2Int(14, 0), new Vector2Int(28, 0),
            new Vector2Int(28, -16), new Vector2Int(14, -16)
        };
        static readonly Vector2Int[] SwimDirections =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };
        static readonly Vector2Int[] GateOut =
        {
            Vector2Int.up, Vector2Int.right, Vector2Int.right, Vector2Int.up, Vector2Int.left
        };
        static readonly Vector2 MapCenter = new Vector2(14, -4);
        static readonly Vector2Int ArrivalPool = new Vector2Int(-4, 10);
        const string SealsKey = "WaterTurn.OverworldTideSeals.v1";
        static readonly Vector2Int[] SealCells =
        {
            new Vector2Int(8, 13), new Vector2Int(23, 2), new Vector2Int(32, 4),
            new Vector2Int(32, -5), new Vector2Int(25, -5),
            new Vector2Int(14, -10), new Vector2Int(3, -10), new Vector2Int(8, -12)
        };
        static readonly int[] SealChapter = { 1, 2, 2, 3, 3, 4, 4, 4 };
        static readonly int[] GateSeals = { 0, 0b00000001, 0b00000110, 0b00011000, 0b11100000 };
        static readonly Vector2Int[] SealFlow =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.left,
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
        };
        static readonly Color[] PalaceStone =
        {
            new Color32(164, 185, 146, 255), new Color32(130, 171, 195, 255),
            new Color32(176, 152, 200, 255), new Color32(201, 173, 131, 255),
            new Color32(187, 139, 146, 255)
        };

        static readonly Color Ink = new Color32(12, 23, 37, 245);
        static readonly Color Glass = new Color32(10, 24, 32, 165);
        static readonly Color Control = new Color32(32, 55, 73, 255);
        static readonly Color Paper = new Color32(235, 244, 248, 255);
        static readonly Color Muted = new Color32(161, 185, 201, 255);
        static readonly Color Aqua = new Color32(103, 225, 203, 255);
        static readonly Color Warning = new Color32(255, 185, 133, 255);
        static readonly Color CaveWall = new Color32(99, 132, 139, 255);
        static readonly Color CaveFloor = new Color32(152, 167, 154, 255);
        static readonly Color ChannelWater = new Color32(119, 183, 193, 107);

        sealed class Chamber
        {
            public readonly Level Level;
            public readonly Transform Root;
            public readonly Stack<Position> History = new Stack<Position>();
            public readonly List<int> PortalCells = new List<int>();
            public readonly SpriteRenderer[] Water, Boxes, Mechanisms;
            public readonly SpriteRenderer Fish;
            public Position State;
            public int WorldOffset;
            public bool Dead;

            public Chamber(Level level, Transform root, SpriteRenderer[] water, SpriteRenderer[] boxes,
                SpriteRenderer[] mechanisms, SpriteRenderer fish)
            {
                Level = level;
                Root = root;
                Water = water;
                Boxes = boxes;
                Mechanisms = mechanisms;
                Fish = fish;
                State = Puzzle.Begin(level);
            }

            public Vector2 Cell(int index) => new Vector2(index % Level.Width - (Level.Width - 1) * .5f,
                (Level.Height - 1) * .5f - index / Level.Width);
        }

        readonly Chamber[] rooms = new Chamber[Locations.Length];
        readonly HashSet<Vector2Int> channels = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> currentOnly = new HashSet<Vector2Int>();
        readonly SpriteRenderer[] seals = new SpriteRenderer[SealCells.Length];
        readonly SpriteRenderer[] mouths = new SpriteRenderer[Locations.Length];
        readonly Button[] levelButtons = new Button[Campaign.LevelsPerChapter];
        Camera view;
        Sprite water, crate, fish, pearl, gate, sensor, membrane;
        SpriteRenderer channelFish, rideWater;
        Sprite[] fishSwimR, fishSwimL, fishIdleR, fishIdleL, fishBubbleR, fishBubbleL;
        float fishAnim, fishIdleAnim, fishOnceClock, fishOnceWait;
        bool fishIdle, fishOnceActive;
        FishFacing fishFacing = FishFacing.Right;
        Transform world;
        [SerializeField, HideInInspector] SpriteRenderer backdrop;
        [SerializeField, HideInInspector] Transform generated;
        [SerializeField, HideInInspector] Sprite solid;
        Image entrances, objective;
        Button dockAction, undo, hint, hidden, overviewButton;
        Text title, goal, status, steps, clearance;
        int active, worldTurn, stage, chargedSeals;
        Image upperMatte, lowerMatte;
        Text sceneTitle;
        CanvasGroup hudGroup;
        float cinematic;
        Vector2Int channelCell;
        bool busy, overview, inChamber;
        Vector2? passageFocus;
        float nextUndo;
        Vector2 cameraVelocity;
        Chamber Room => rooms[active];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name == GameSession.HubScene &&
                FindFirstObjectByType<HubGame>() == null)
                new GameObject("WaterTurn Map").AddComponent<HubGame>();
        }

        void OnEnable()
        {
            if (rooms[0] != null) return;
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
            if (solid != null) Destroy(solid);
            generated = new GameObject("Tidal cave runtime").transform;
            generated.SetParent(transform, false);
            world = new GameObject("Rotating palace map").transform;
            world.SetParent(generated, false);
            int returned = GameSession.ReturnLevel;
            GameSession.ReturnLevel = -1;
            GameSession.LastCompletedLevel = -1;
            chargedSeals = PlayerPrefs.GetInt(SealsKey, 0);
            LoadArt();
            BuildWorld();
            BuildHud();
            int suggested = Campaign.Chapter(Mathf.Clamp(returned >= 0 ? returned : GameSession.LevelsCleared,
                0, Campaign.VisibleLevels - 1));
            while (!CanVisit(suggested)) suggested--;
            active = suggested;
            channelCell = returned < 0 && !GameSession.HasChapterKnowledge(0) ? ArrivalPool : Dock(suggested);
            channelFish.transform.localPosition = (Vector2)channelCell;
            worldTurn = (EntryTurn(suggested) + 1) % 4;
            SetWorldAngle(-90 * worldTurn);
            FocusCamera(CameraTarget());
            stage = GameSession.HasChapterKnowledge(suggested) ? Mathf.Min(suggested + 1, rooms.Length - 1) : suggested;
            DescribeChannel();
        }

        void LoadArt()
        {
            solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), Vector2.one * .5f, 1);
            water = ForgeBoard.BrushSprite('~');
            crate = ForgeBoard.BrushSprite('B');
            fish = ForgeBoard.BrushSprite('P');
            gate = Resources.Load<Sprite>("Art/Ground/sensor_gate_frame");
            sensor = Resources.Load<Sprite>("Art/Ground/timed_sensor_button");
            pearl = Resources.Load<Sprite>("Art/Ground/pearl_pixel");
            membrane = Resources.Load<Sprite>("Art/Ground/membrane_bridge");
            // The hall fish used to be one static swim frame; give it the same
            // swim / idle / bubble sets the other hosts use. It stays side-on and
            // mirrored with flipX, so only the left/right sets are needed.
            fishSwimR = FishArt.Swim(FishFacing.Right);
            fishSwimL = FishArt.Swim(FishFacing.Left);
            fishIdleR = FishArt.Idle(FishFacing.Right);
            fishIdleL = FishArt.Idle(FishFacing.Left);
            fishBubbleR = FishArt.Bubble(FishFacing.Right);
            fishBubbleL = FishArt.Bubble(FishFacing.Left);
        }

        void OnDestroy()
        {
            if (backdrop != null) Destroy(backdrop.gameObject);
            if (solid != null) Destroy(solid);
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

            BuildChannels();
            for (int i = 0; i < rooms.Length; i++)
            {
                rooms[i] = BuildChamber(i, BoardFor(i));
                rooms[i].Fish.enabled = false;
            }
            rideWater = SpriteAt(world, "Fish's water", water, Vector2.zero, 1.02f, Paper, 4);
            channelFish = SpriteAt(world, "Fish in channels", fish, Vector2.zero, .85f, Paper, 9);
        }

        static Vector2Int Dock(int chapter) => Locations[chapter] + GateOut[chapter] * 5;
        static Vector2 Mouth(int chapter) => (Vector2)Dock(chapter) - (Vector2)GateOut[chapter] * .88f;
        static int EntryTurn(int chapter) => (6 - Array.IndexOf(SwimDirections, -GateOut[chapter])) % 4;

        void BuildChannels()
        {
            Carve((-4, 10), (-4, 8), (-2, 8), (-2, 10), (0, 10), (0, 8));
            Carve((0, 5), (0, 8), (5, 8), (5, 11), (10, 11), (10, 8), (15, 8), (15, 11),
                (20, 11), (20, 8), (25, 8), (25, 10), (30, 10), (30, 7), (35, 7), (35, 4),
                (37, 4), (37, 0), (33, 0));
            Carve((37, 0), (37, -4), (35, -4), (35, -8), (30, -8), (30, -7), (28, -7), (28, -11));
            Carve((28, -7), (24, -7), (24, -9), (21, -9), (21, -6), (17, -6), (17, -8), (12, -8),
                (12, -6), (7, -6));
            Carve((7, -6), (7, -2), (9, -2), (9, 2), (7, 2), (7, 6), (5, 6), (5, 8));
            Carve((19, 0), (21, 0), (21, 4), (23, 4), (23, 8));
            Carve((21, 0), (21, -4), (23, -4), (23, -7), (24, -7));
            Carve((7, -6), (5, -6), (5, -10), (7, -10), (7, -13), (5, -13), (5, -16), (9, -16));

            // The approach to each seal is a spillway. It takes the full water block, not a swim input.
            Carve((8, 11), (8, 13));
            Carve((23, 4), (23, 2));
            Carve((35, 4), (32, 4));
            Carve((35, -5), (32, -5));
            Carve((25, -7), (25, -5));
            Carve((14, -8), (14, -10));
            Carve((5, -10), (3, -10));
            Carve((7, -12), (8, -12));
            for (int i = 0; i < SealCells.Length; i++)
            {
                currentOnly.Add(SealCells[i]);
                Vector2Int lip = SealCells[i] - SealFlow[i];
                if (i != 7) currentOnly.Add(lip);
            }
            currentOnly.Add(new Vector2Int(5, 9));
            currentOnly.Add(new Vector2Int(21, 2));
            currentOnly.Add(new Vector2Int(24, -8));
            currentOnly.Add(new Vector2Int(-3, 8));
            currentOnly.Add(new Vector2Int(-1, 10));

            var banks = new HashSet<Vector2Int>();
            foreach (var cell in channels)
            {
                foreach (var direction in SwimDirections)
                    if (!channels.Contains(cell + direction)) banks.Add(cell + direction);
                SpriteAt(world, "Flooded cave floor", ForgeTerrain.Floor, cell, 1.035f, CaveFloor, -4);
                SpriteAt(world, "Shallows", water, cell, 1.035f,
                    currentOnly.Contains(cell) ? new Color32(97, 167, 166, 195) : ChannelWater, -3);
                if (currentOnly.Contains(cell) && Array.IndexOf(SealCells, cell) < 0)
                    SpriteAt(world, "Spillway ribs", membrane, cell, .77f, new Color32(142, 207, 187, 150), -1);
            }
            Sprite lowerLedge = ForgeTerrain.Wall(new[] { "#", "." }, 0, 0);
            foreach (var cell in banks)
            {
                if (AtMouth(cell)) continue;
                bool ledge = channels.Contains(cell + Vector2Int.down);
                SpriteAt(world, "Cave wall", ledge ? lowerLedge : ForgeTerrain.WallPreview,
                    cell, 1.04f, CaveWall, -5);
            }
            for (int i = 0; i < Locations.Length; i++) BuildPalaceGate(i);
            for (int i = 0; i < seals.Length; i++)
            {
                SpriteAt(world, "Tide seal plinth", sensor, SealCells[i], .86f, PalaceStone[SealChapter[i]], 0);
                seals[i] = SpriteAt(world, "Tide seal", pearl, SealCells[i], .52f, Muted, 1);
                Vector2 symbol = (Vector2)SealCells[i] - new Vector2(SealFlow[i].y, -SealFlow[i].x) * .71f;
                Mark(world, symbol, PalaceSigil(SealChapter[i]), PalaceStone[SealChapter[i]]);
            }
        }

        static string PalaceSigil(int chapter) => chapter switch
        {
            0 => "◇", 1 => "△", 2 => "◆", 3 => "✦", _ => "◎"
        };

        void BuildPalaceGate(int chapter)
        {
            var facade = new GameObject("Palace gate " + (chapter + 1)).transform;
            facade.SetParent(world, false);
            facade.localPosition = Mouth(chapter);
            Vector2 outward = GateOut[chapter];
            facade.localRotation = Quaternion.Euler(0, 0, Vector2.SignedAngle(Vector2.up, outward));
            Color stone = PalaceStone[chapter];
            Color shadow = Color.Lerp(stone, Ink, .68f);
            Sprite block = ForgeTerrain.WallPreview;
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
                GateStone(facade, "Lamp", pearl, new Vector2(side * 1.31f, .31f), new Vector2(.27f, .27f), stone, 6);
                var shoulder = GateStone(facade, "Arch shoulder", block,
                    new Vector2(side * .72f, .69f), new Vector2(.53f, .66f), stone, 5);
                shoulder.localRotation = Quaternion.Euler(0, 0, -side * 30f);
                GateStone(facade, "Moss seam", membrane, new Vector2(side * 1.2f, -.58f),
                    new Vector2(.27f, .73f), new Color32(112, 139, 90, 196), 5);
            }
            mouths[chapter] = SpriteAt(facade, "Tidal seal", WaterGame.PortalSprite,
                new Vector2(0, -.16f), .85f, CanVisit(chapter) ? Aqua : Muted, 6);
            Mark(facade, new Vector2(0, 1.23f), PalaceSigil(chapter), Aqua, 7);
        }

        Transform GateStone(Transform facade, string name, Sprite sprite, Vector2 position, Vector2 size, Color color, int order)
        {
            var piece = SpriteAt(facade, name, sprite, position, 1, color, order);
            Vector2 bounds = piece.sprite.bounds.size;
            piece.transform.localScale = new Vector3(size.x / bounds.x, size.y / bounds.y, 1);
            return piece.transform;
        }

        static bool AtMouth(Vector2Int cell)
        {
            for (int i = 0; i < Locations.Length; i++)
                if (cell == Dock(i) - GateOut[i]) return true;
            return false;
        }

        void AddChannel(Vector2Int from, Vector2Int to)
        {
            var direction = new Vector2Int(Math.Sign(to.x - from.x), Math.Sign(to.y - from.y));
            for (Vector2Int cell = from; cell != to; cell += direction) channels.Add(cell);
            channels.Add(to);
        }

        void Carve(params (int x, int y)[] points)
        {
            for (int i = 1; i < points.Length; i++)
                AddChannel(new Vector2Int(points[i - 1].x, points[i - 1].y), new Vector2Int(points[i].x, points[i].y));
        }

        Chamber BuildChamber(int chapter, Level level)
        {
            var root = new GameObject(level.Name).transform;
            root.SetParent(world, false);
            root.localPosition = (Vector2)Locations[chapter];
            var mechanisms = new SpriteRenderer[level.Tiles.Length];
            var drops = new SpriteRenderer[level.Start.Water.Length];
            var boxes = new SpriteRenderer[level.Start.Boxes.Length];
            var room = new Chamber(level, root, drops, boxes, mechanisms,
                SpriteAt(root, "Fish", fish, Vector2.zero, .83f, Paper, 7));
            room.WorldOffset = EntryTurn(chapter);
            string[] rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++)
                rows[y] = level.Tiles.Substring(y * level.Width, level.Width);
            for (int i = 0; i < level.Tiles.Length; i++)
            {
                char type = level.Tiles[i];
                Vector2 at = room.Cell(i);
                Sprite ground = type == '#' ? ForgeTerrain.Wall(rows, i % level.Width, i / level.Width) : ForgeTerrain.Floor;
                SpriteAt(root, "Masonry", ground, at, 1.015f,
                    type == '#' ? CaveWall : CaveFloor, 0);
                switch (type)
                {
                    case 'E':
                        SpriteAt(root, "Exit", ForgeBoard.BrushSprite('E'), at, .94f, Color.white, 4);
                        break;
                    case '1':
                    case '2':
                        mechanisms[i] = SpriteAt(root, "Portal", WaterGame.PortalSprite, at, .9f, Color.white, 3);
                        room.PortalCells.Add(i);
                        break;
                    case 'D':
                    case 'd':
                        mechanisms[i] = SpriteAt(root, "Gate", gate, at, .94f, Paper, 5);
                        Mark(root, at, type == 'd' ? "−" : "+", Paper);
                        break;
                    case 'S':
                    case 's':
                    case 'X':
                        mechanisms[i] = SpriteAt(root, "Plate", sensor, at, .74f,
                            type == 'X' ? Warning : Aqua, 2);
                        Mark(root, at, type == 'X' ? "X" : "•", Ink);
                        break;
                    case 'M': SpriteAt(root, "Membrane", membrane, at, .92f, Paper, 4); break;
                    case 'G': Mark(root, at, "▲▲", Warning); break;
                    case 'o': Mark(root, at, "◎", Paper); break;
                    case 'K': mechanisms[i] = SpriteAt(root, "Pearl", pearl, at, .56f, Warning, 5); break;
                    case '^': Mark(root, at, "↑", Warning); break;
                    case '>': Mark(root, at, "→", Warning); break;
                    case 'v': Mark(root, at, "↓", Warning); break;
                    case '<': Mark(root, at, "←", Warning); break;
                }
            }
            for (int i = 0; i < drops.Length; i++)
                drops[i] = SpriteAt(root, "Water", water, Vector2.zero, 1.015f, Color.white, 3);
            for (int i = 0; i < boxes.Length; i++)
                boxes[i] = SpriteAt(root, "Crate", crate, Vector2.zero, .88f, Color.white, 6);
            DrawState(room, room.State);
            return room;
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
            mesh.characterSize = .12f;
            mesh.color = color;
            mesh.text = symbol;
            var renderer = marker.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.sortingOrder = order;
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

            objective = ForgeUi.Box(hud, "Objective", Glass, 24, 109, 278, 366);
            title = ForgeUi.Label(hud, "", 26, Paper, TextAnchor.MiddleLeft, 44, 132, 237, 44);
            goal = ForgeUi.Label(hud, "", 19, Muted, TextAnchor.UpperLeft, 44, 194, 237, 125);
            status = ForgeUi.Label(hud, "", 18, Aqua, TextAnchor.UpperLeft, 44, 321, 237, 104);
            steps = ForgeUi.Label(hud, "", 16, Muted, TextAnchor.MiddleLeft, 44, 433, 237, 26);

            entrances = ForgeUi.Box(hud, "Entrances", Glass, 1000, 109, 256, 366);
            clearance = ForgeUi.Label(hud, "", 20, Paper, TextAnchor.MiddleCenter, 1017, 124, 222, 41);
            for (int i = 0; i < levelButtons.Length; i++)
            {
                int offset = i;
                levelButtons[i] = ActionButton(hud, "", 1017, 171 + i * 50, 222, () => EnterLevel(offset));
            }
            dockAction = ActionButton(hud, "F 返回水道", 1017, 379, 222, UseDock);
            hidden = ActionButton(hud, "隐藏关 · 回声", 1017, 429, 222,
                () => { if (!busy && GameSession.HiddenUnlocked) StartCoroutine(EnterLevelScene(Campaign.VisibleLevels)); });

            ForgeUi.Box(hud, "Controls", Glass, 24, 638, 1232, 58);
            ActionButton(hud, "Q 左转", 39, 646, 111, () => Play(Move.TurnLeft));
            ActionButton(hud, "E 右转", 158, 646, 111, () => Play(Move.Turn));
            ActionButton(hud, "↑", 288, 646, 50, () => Play(Move.Up));
            ActionButton(hud, "←", 345, 646, 50, () => Play(Move.Left));
            ActionButton(hud, "↓", 402, 646, 50, () => Play(Move.Down));
            ActionButton(hud, "→", 459, 646, 50, () => Play(Move.Right));
            undo = ActionButton(hud, "Z 撤销", 533, 646, 109, Undo);
            ActionButton(hud, "R 重置", 651, 646, 109, ResetRoom);
            hint = ActionButton(hud, "H 提示", 769, 646, 109, Hint);
            ForgeUi.Label(hud, "↓ 重力方向", 19, Muted, TextAnchor.MiddleCenter, 888, 646, 147, 42);
            upperMatte = BuildMatte(canvas.transform, true);
            lowerMatte = BuildMatte(canvas.transform, false);
            var titleFrame = ForgeUi.Node(canvas.transform, "Cinematic title");
            titleFrame.anchorMin = titleFrame.anchorMax = titleFrame.pivot = new Vector2(.5f, .5f);
            titleFrame.anchoredPosition = Vector2.zero;
            titleFrame.sizeDelta = scaler.referenceResolution;
            sceneTitle = ForgeUi.Label(titleFrame, "", 29, Paper, TextAnchor.MiddleCenter, 320, 543, 640, 50);
            sceneTitle.enabled = false;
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

        bool CanVisit(int chapter) => chapter == 0 ||
            (GameSession.HasChapterKnowledge(chapter - 1) && (chargedSeals & GateSeals[chapter]) == GateSeals[chapter]);

        int AtDock()
        {
            for (int i = 0; i < rooms.Length; i++)
                if (Dock(i) == channelCell) return i;
            return -1;
        }

        void UseDock()
        {
            if (!inChamber || busy || WaterFx.Busy || overview) return;
            StartCoroutine(TraversePassage(active, false));
        }

        IEnumerator TraversePassage(int chapter, bool entering)
        {
            busy = true;
            var room = rooms[chapter];
            if (entering)
            {
                room.WorldOffset = (worldTurn - room.State.Turn + 4) % 4;
                room.Root.localRotation = Quaternion.Euler(0, 0, 90 * room.WorldOffset);
            }
            Vector2 mouth = world.TransformPoint(Mouth(chapter));
            Vector2 dock = world.TransformPoint((Vector2)Dock(chapter));
            Vector2 fishPosition = room.Fish.transform.position;
            Vector2 source = entering ? (Vector2)channelFish.transform.position : fishPosition;
            Vector2 destination = entering ? fishPosition : dock;
            Vector2 from = CameraTarget();
            Vector2 to = entering ? Vector2.Lerp(room.Root.position, fishPosition, .43f) : dock;
            var sourceFish = entering ? channelFish : room.Fish;
            var targetFish = entering ? room.Fish : channelFish;
            Vector2 insideEdge = fishPosition + Vector2.up * .23f;
            Color sourceColor = sourceFish.color;
            Color targetColor = targetFish.color;
            targetFish.enabled = true;
            for (float elapsed = 0; elapsed < .64f; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / .64f;
                passageFocus = Vector2.Lerp(from, to, Mathf.SmoothStep(0, 1, t));
                float departure = Mathf.Clamp01(t / .38f);
                float arrival = Mathf.Clamp01((t - .54f) / .46f);
                sourceFish.transform.position = Vector2.Lerp(source, entering ? mouth : insideEdge, departure);
                targetFish.transform.position = Vector2.Lerp(entering ? insideEdge : mouth, destination, arrival);
                sourceFish.color = new Color(sourceColor.r, sourceColor.g, sourceColor.b, 1 - departure);
                targetFish.color = new Color(targetColor.r, targetColor.g, targetColor.b, arrival);
                mouths[chapter].sprite = WaterGame.PortalFlashFrame(t);
                yield return null;
            }
            sourceFish.enabled = false;
            sourceFish.color = sourceColor;
            targetFish.color = targetColor;
            room.Fish.transform.position = fishPosition;
            channelFish.transform.position = dock;
            mouths[chapter].sprite = WaterGame.PortalSprite;
            mouths[chapter].color = Aqua;
            passageFocus = null;
            inChamber = entering;
            busy = false;
            if (entering)
            {
                active = chapter;
                DescribeRoom();
            }
            else
            {
                channelCell = Dock(chapter);
                channelFish.flipX = room.Fish.flipX;
                if (GameSession.HasChapterKnowledge(chapter)) stage = Mathf.Max(stage, Mathf.Min(chapter + 1, rooms.Length - 1));
                DescribeChannel();
            }
        }

        /// <summary>
        /// The hall / chamber fish: swim frames while a move is playing, idle hover
        /// (with the occasional bubble) while it rests. Both renderers are kept on
        /// the same frame so a room transition never pops.
        /// </summary>
        void AnimateHallFish(float dt)
        {
            var visible = inChamber ? (Room != null ? Room.Fish : null) : channelFish;
            if (visible == null) return;

            bool idle = !busy && !WaterFx.Busy && passageFocus == null;
            if (idle && !fishIdle)
            {
                fishIdleAnim = 0f;
                fishOnceActive = false;
                fishOnceClock = 0f;
                ResetHallFishOnce();
            }
            else if (!idle && fishIdle)
            {
                fishOnceActive = false;
                fishOnceClock = 0f;
            }
            fishIdle = idle;

            fishFacing = visible.flipX ? FishFacing.Left : FishFacing.Right;

            int frame;
            Sprite[] set;
            if (idle)
            {
                if (fishOnceActive)
                {
                    fishOnceClock += dt;
                    set = fishFacing == FishFacing.Left ? fishBubbleL : fishBubbleR;
                    frame = FishArt.OnceFrameAt(fishOnceClock, FishArt.BubbleSeconds);
                    if (fishOnceClock >= FishArt.BubbleTotalSeconds)
                    {
                        fishIdleAnim = FishArt.IdleFrameStart(FishArt.BubbleReturnIdleFrame);
                        fishOnceActive = false;
                        ResetHallFishOnce();
                    }
                }
                else
                {
                    fishIdleAnim += dt;
                    frame = FishArt.IdleFrameAt(fishIdleAnim);
                    set = fishFacing == FishFacing.Left ? fishIdleL : fishIdleR;
                    fishOnceWait -= dt;
                    // Start only on idle frame 0: bubble_0 is that exact pose.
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
                set = fishFacing == FishFacing.Left ? fishSwimL : fishSwimR;
            }

            if (set == null || set.Length == 0) return;
            var sprite = set[Mathf.Clamp(frame, 0, set.Length - 1)];
            channelFish.sprite = sprite;
            if (Room != null && Room.Fish != null) Room.Fish.sprite = sprite;
        }

        /// <summary>3–5 s between bubbles while the hall fish hovers.</summary>
        void ResetHallFishOnce()
        {
            fishOnceWait = UnityEngine.Random.Range(3f, 5f);
        }

        IEnumerator SwimChannel(Vector2Int destination)
        {
            busy = true;
            Vector2 from = channelFish.transform.localPosition;
            float duration = Mathf.Clamp(Vector2.Distance(from, destination) * .105f, .105f, .48f);
            if (destination.x != channelCell.x) channelFish.flipX = destination.x < channelCell.x;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                channelFish.transform.localPosition = Vector2.Lerp(from, destination, t / duration);
                yield return null;
            }
            channelCell = destination;
            channelFish.transform.localPosition = (Vector2)destination;
            busy = false;
            DescribeChannel();
        }

        void SetWorldAngle(float angle)
        {
            Quaternion rotation = Quaternion.Euler(0, 0, angle);
            world.localRotation = rotation;
            world.localPosition = (Vector3)MapCenter - rotation * (Vector3)MapCenter;
        }

        IEnumerator RotateWorld(Move move)
        {
            float start = -90 * worldTurn;
            float delta = move == Move.Turn ? -90 : 90;
            for (float elapsed = 0; elapsed < TurnTime; elapsed += Time.unscaledDeltaTime)
            {
                SetWorldAngle(start + delta * Mathf.SmoothStep(0, 1, elapsed / TurnTime));
                yield return null;
            }
            worldTurn = (worldTurn + (move == Move.Turn ? 1 : 3)) % 4;
            SetWorldAngle(-90 * worldTurn);
        }

        IEnumerator TurnWaterway(Move move)
        {
            busy = true;
            yield return RotateWorld(move);
            Vector2Int gravity = SwimDirections[(6 - worldTurn) % 4];
            Vector2Int landing = channelCell;
            while (channels.Contains(landing + gravity)) landing += gravity;
            if (landing != channelCell) yield return SwimChannel(landing);
            int chapter = AtDock();
            int seal = Array.IndexOf(SealCells, channelCell);
            bool charged = seal >= 0 && SealFlow[seal] == gravity && ChargeSeal(seal);
            if (chapter >= 0 && gravity == -GateOut[chapter] && CanVisit(chapter))
            {
                yield return TraversePassage(chapter, true);
                yield break;
            }
            busy = false;
            DescribeChannel();
            if (charged) status.text = "潮印已点亮。相同徽记的宫门正在响应。";
        }

        bool SealReady(int index)
        {
            int chapter = SealChapter[index];
            int earlier = GateSeals[chapter] & ((1 << index) - 1);
            return GameSession.HasChapterKnowledge(chapter - 1) && (chargedSeals & earlier) == earlier;
        }

        bool ChargeSeal(int index)
        {
            int bit = 1 << index;
            if (!SealReady(index) || (chargedSeals & bit) != 0) return false;
            chargedSeals |= bit;
            PlayerPrefs.SetInt(SealsKey, chargedSeals);
            PlayerPrefs.Save();
            return true;
        }

        void DescribeChannel()
        {
            int chapter = AtDock();
            int seal = Array.IndexOf(SealCells, channelCell);
            title.text = chapter >= 0 ? PalaceSigil(chapter) + "  水下宫门" : seal >= 0 ? "潮印" : "";
            goal.text = chapter >= 0 || seal >= 0 ? "" : stage > 0 && !CanVisit(stage)
                ? "已点亮的潮印会引向下一个。留意岩壁上的 " + PalaceSigil(stage) + "。" : "";
            if (channelCell == ArrivalPool) goal.text = "方向键游动。青色落水口只能靠旋转通过。";
            status.text = "";
            if (chapter >= 0)
            {
                int turns = (EntryTurn(chapter) - worldTurn + 4) % 4;
                status.text = chapter > 0 && !GameSession.HasChapterKnowledge(chapter - 1) ? "上一座宫殿的知识锁还未解开。" :
                    !CanVisit(chapter) ? "找到相同徽记的潮印，按亮起的顺序让水压住它们。" : turns switch
                {
                    1 => "按 E，把宫门转到水块下方。",
                    3 => "按 Q，把宫门转到水块下方。",
                    _ => "用 Q / E 转动地图，让水块沿重力流进宫门。"
                };
            }
            else if (seal >= 0)
                status.text = (chargedSeals & (1 << seal)) != 0 ? "潮印已点亮。" :
                    "这枚潮印尚未响应。先找同一徽记下发光的潮印。";
            RefreshHud();
        }

        Vector2 CameraTarget() => passageFocus ?? (inChamber
            ? Vector2.Lerp(Room.Root.position, Room.Fish.transform.position, .43f)
            : (Vector2)channelFish.transform.position);

        void ToggleOverview()
        {
            if (busy || WaterFx.Busy) return;
            overview = !overview;
            ForgeUi.SetLabel(overviewButton, overview ? "返回水路 · Tab" : "潮汐图 · Tab");
        }

        void LateUpdate()
        {
            if (view == null || channelFish == null) return;
            FocusCamera(Vector2.SmoothDamp(view.transform.position, overview ? MapCenter : CameraTarget(), ref cameraVelocity,
                .15f, Mathf.Infinity, Time.unscaledDeltaTime));
            rideWater.enabled = channelFish.enabled;
            rideWater.transform.localPosition = channelFish.transform.localPosition;
            var fishTint = channelFish.color;
            rideWater.color = new Color(1, 1, 1, fishTint.a);
            float zoom = overview ? Mathf.Max(20f, 30f / view.aspect) : Mathf.Max(8.9f, 13.3f / view.aspect);
            zoom *= Mathf.Lerp(1f, .71f, cinematic);
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, zoom, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            if (backdrop == null) return;
            Vector2 area = 2 * view.orthographicSize * new Vector2(view.aspect, 1);
            Vector2 art = backdrop.sprite.bounds.size;
            float scale = Mathf.Max(area.x / art.x, area.y / art.y);
            backdrop.transform.localScale = new Vector3(scale, scale, 1);
            backdrop.transform.localPosition = new Vector3(0, 0, 24);
        }

        void FocusCamera(Vector2 point) => view.transform.position = new Vector3(point.x, point.y, -12);

        void DescribeRoom()
        {
            title.text = Room.Level.Name;
            goal.text = Room.Level.Hint;
            status.text = Puzzle.Won(Room.Level, Room.State) ? "已抵达出口。" :
                GameSession.HasChapterKnowledge(active) ? "章节入口已解锁。可重新挑战此处水路。" :
                "抵达黑色出口，解开本章知识锁。";
            RefreshHud();
        }

        void RefreshHud()
        {
            for (int i = 0; i < mouths.Length; i++)
                mouths[i].color = CanVisit(i) ? Aqua : Muted;
            for (int i = 0; i < seals.Length; i++)
            {
                bool lit = (chargedSeals & (1 << i)) != 0;
                seals[i].color = lit ? Aqua : SealReady(i) ? PalaceStone[SealChapter[i]] : new Color32(72, 92, 96, 255);
                Size(seals[i], lit || SealReady(i) ? .52f : .34f);
            }
            int dock = inChamber ? active : AtDock();
            objective.rectTransform.sizeDelta = new Vector2(278, inChamber ? 366 : 228);
            goal.rectTransform.anchoredPosition = new Vector2(44, inChamber ? -194 : -182);
            status.rectTransform.anchoredPosition = new Vector2(44, inChamber ? -321 : -248);
            objective.enabled = inChamber || title.text.Length > 0 || goal.text.Length > 0 || status.text.Length > 0;
            bool unlocked = inChamber && GameSession.HasChapterKnowledge(active);
            entrances.enabled = inChamber;
            clearance.enabled = inChamber;
            clearance.text = unlocked ? "关卡入口" : "关卡入口 · 知识锁";
            int first = Mathf.Max(0, dock) * Campaign.LevelsPerChapter;
            for (int i = 0; i < levelButtons.Length; i++)
            {
                int level = first + i;
                ForgeUi.SetLabel(levelButtons[i], $"{level + 1:00}  {Campaign.Levels[level].Name}");
                levelButtons[i].gameObject.SetActive(unlocked);
                levelButtons[i].interactable = unlocked && GameSession.LevelsCleared >= level;
            }
            dockAction.gameObject.SetActive(inChamber);
            hidden.gameObject.SetActive(inChamber && active == rooms.Length - 1);
            hidden.interactable = unlocked && GameSession.HiddenUnlocked;
            undo.interactable = inChamber && Room.History.Count > 0;
            hint.interactable = inChamber && !Room.Dead && !Puzzle.Won(Room.Level, Room.State);
            steps.text = !inChamber ? "" : $"步数 {Room.History.Count}" +
                (Room.Level.Latch >= 0 || Room.Level.Sensor >= 0 || Room.Level.Plates.Length != 0
                    ? (Room.State.Gate ? "   ·   闸门开启" : "   ·   闸门关闭") : "") +
                (Room.Level.Pearl >= 0 ? (Room.State.Pearl ? "   ·   已取珠" : "   ·   待取珠") : "");
        }

        void EnterLevel(int offset)
        {
            int level = active * Campaign.LevelsPerChapter + offset;
            if (inChamber && !busy && GameSession.HasChapterKnowledge(active) && level <= GameSession.LevelsCleared)
                StartCoroutine(EnterLevelScene(level));
        }

        IEnumerator EnterLevelScene(int level)
        {
            if (busy || WaterFx.Busy) yield break;
            busy = true;
            overview = false;
            hudGroup.interactable = false;
            var room = Room;
            SpriteRenderer riderWater = room.Water[room.State.Rider];
            Vector2 from = CameraTarget();
            Vector2 fishAt = room.Fish.transform.position;
            Vector2 exitAt = room.Root.TransformPoint(room.Cell(room.Level.Exit));
            Color fishColor = room.Fish.color;
            sceneTitle.enabled = true;
            sceneTitle.text = Campaign.Levels[level].Name;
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
                yield return null;
            }
            WaterFx.GoToLevel(level);
        }

        public void DebugTravelTo(int level) => WaterFx.GoToLevel(level);

        void Update()
        {
            if (channelFish == null) return;
            foreach (var room in rooms)
                foreach (int cell in room.PortalCells)
                    room.Mechanisms[cell].sprite = WaterGame.PortalIdleFrame();

            AnimateHallFish(Time.unscaledDeltaTime);

            var keys = Keyboard.current;
            if (keys == null || busy || WaterFx.Busy) return;
            if (keys.tabKey.wasPressedThisFrame)
            {
                ToggleOverview();
                return;
            }
            if (overview) return;
            if (keys.fKey.wasPressedThisFrame)
            {
                UseDock();
                return;
            }
            if (!inChamber)
            {
                if (keys.qKey.wasPressedThisFrame) Play(Move.TurnLeft);
                else if (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Play(Move.Turn);
                else if (keys.upArrowKey.isPressed || keys.wKey.isPressed) Play(Move.Up);
                else if (keys.rightArrowKey.isPressed || keys.dKey.isPressed) Play(Move.Right);
                else if (keys.downArrowKey.isPressed || keys.sKey.isPressed) Play(Move.Down);
                else if (keys.leftArrowKey.isPressed || keys.aKey.isPressed) Play(Move.Left);
                return;
            }
            if (keys.zKey.wasPressedThisFrame)
            {
                Undo();
                nextUndo = Time.unscaledTime + .35f;
            }
            else if (keys.zKey.isPressed && Time.unscaledTime >= nextUndo)
            {
                Undo();
                nextUndo = Time.unscaledTime + .12f;
            }
            else if (keys.rKey.wasPressedThisFrame) ResetRoom();
            else if (keys.hKey.wasPressedThisFrame) Hint();
            else if (keys.qKey.wasPressedThisFrame) Play(Move.TurnLeft);
            else if (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) Play(Move.Turn);
            else if (keys.upArrowKey.wasPressedThisFrame || keys.wKey.wasPressedThisFrame) Play(Move.Up);
            else if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame) Play(Move.Right);
            else if (keys.downArrowKey.wasPressedThisFrame || keys.sKey.wasPressedThisFrame) Play(Move.Down);
            else if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame) Play(Move.Left);
        }

        void Play(Move move)
        {
            if (busy || overview || WaterFx.Busy) return;
            if (!inChamber)
            {
                if (move == Move.Turn || move == Move.TurnLeft)
                {
                    StartCoroutine(TurnWaterway(move));
                    return;
                }
                Vector2Int destination = channelCell + SwimDirections[((int)move - worldTurn + 4) % 4];
                if (channels.Contains(destination) && !currentOnly.Contains(destination)) StartCoroutine(SwimChannel(destination));
                else if (currentOnly.Contains(destination)) status.text = "游不过这道落水口。旋转地图，让水块滑过去。";
                return;
            }
            if (Room.Dead || Puzzle.Won(Room.Level, Room.State)) return;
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
            Room.History.Push(room.State);
            StartCoroutine(AnimateMove(room, move, next, fatal, paths, boxTransit));
        }

        IEnumerator AnimateMove(Chamber room, Move move, Position next, bool fatal,
            List<PortalTransit>[] paths, BoxTransit? boxTransit)
        {
            busy = true;
            Position start = room.State;
            if (move == Move.Turn || move == Move.TurnLeft)
                yield return RotateWorld(move);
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
                        Size(room.Boxes[i], .88f * size);
                    }
                    else
                        room.Boxes[i].transform.localPosition = Vector2.Lerp(room.Cell(from), room.Cell(to), t);
                }
                yield return null;
            }
            room.State = next;
            room.Dead = fatal || Puzzle.OnGate(room.Level, next);
            DrawState(room, next);
            busy = false;
            if (room.Dead)
                status.text = "小鱼碰到了危险机关。按 Z 撤销，或按 R 重置。";
            else if (Puzzle.Won(room.Level, next))
            {
                GameSession.RecordChapterKnowledge(active);
                status.text = active + 1 < rooms.Length ? "知识锁已解开。可进入本章关卡，或按 F 返回水道。" :
                    "五章水路已贯通。本章入口已开启。";
            }
            else if (room.Level.Pearl >= 0 && next.Fish == room.Level.Exit)
                status.text = "先取珍珠，再回到出口。";
            else if (!start.Pearl && next.Pearl)
                status.text = "珍珠已取到。现在返回出口。";
            else if (start.Gate != next.Gate)
                status.text = next.Gate ? "闸门已打开。观察载鱼水块能否通过。" : "感应格失去压力，闸门关闭。";
            else
                status.text = "";
            RefreshHud();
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
            room.Root.localRotation = Quaternion.Euler(0, 0, 90 * room.WorldOffset);
            for (int i = 0; i < room.Water.Length; i++)
            {
                room.Water[i].transform.localPosition = room.Cell(state.Water[i]);
                Size(room.Water[i], 1.015f);
            }
            for (int i = 0; i < room.Boxes.Length; i++)
            {
                room.Boxes[i].transform.localPosition = room.Cell(state.Boxes[i]);
                Size(room.Boxes[i], .88f);
            }
            room.Fish.color = room.Dead ? Warning : Paper;
            FaceFish(room, room.Cell(state.Fish), .83f);
            for (int i = 0; i < room.Mechanisms.Length; i++)
            {
                var token = room.Mechanisms[i];
                if (token == null) continue;
                switch (room.Level.Tiles[i])
                {
                    case 'D':
                    case 'd': token.color = state.Gate ? new Color32(211, 181, 134, 155) : Paper; break;
                    case 'S':
                    case 's': token.color = Array.IndexOf(state.Water, i) >= 0 ? Aqua : Warning; break;
                    case 'X': token.color = state.HasBox(i) ? Aqua : Warning; break;
                    case 'K': token.enabled = !state.Pearl; break;
                }
            }
        }

        static void FaceFish(Chamber room, Vector2 at, float scale)
        {
            var tr = room.Fish.transform;
            Vector3 delta = (Vector3)at - tr.localPosition;
            if (Mathf.Abs(delta.x) > .001f) room.Fish.flipX = delta.x < 0;
            tr.localPosition = at;
            tr.localRotation = Quaternion.identity;
            Size(room.Fish, scale);
        }

        void Undo()
        {
            if (!inChamber || busy || WaterFx.Busy || Room.History.Count == 0) return;
            Room.State = Room.History.Pop();
            Room.Dead = false;
            worldTurn = (Room.WorldOffset + Room.State.Turn) % 4;
            SetWorldAngle(-90 * worldTurn);
            DrawState(Room, Room.State);
            status.text = "已退回上一步。";
            RefreshHud();
        }

        void ResetRoom()
        {
            if (!inChamber || busy || WaterFx.Busy) return;
            Room.State = Puzzle.Begin(Room.Level);
            Room.History.Clear();
            Room.Dead = false;
            worldTurn = Room.WorldOffset;
            SetWorldAngle(-90 * worldTurn);
            DrawState(Room, Room.State);
            DescribeRoom();
        }

        void Hint()
        {
            if (!inChamber || busy || Room.Dead) return;
            string route = Puzzle.Solve(Room.Level, Room.State);
            string[] actions = { "向上游", "向右游", "向下游", "向左游", "顺时针转", "逆时针转" };
            status.text = string.IsNullOrEmpty(route) ? "这条水路走不通了。试着撤销几步。" :
                "从当前局面，可先" + actions[route[0] - '0'] + "。";
        }

        static Level BoardFor(int chapter)
        {
            switch (chapter)
            {
                case 0:
                    return new Level("断层水道", "把鱼送到黑色出口。鱼只能在水中换位。旋转前先找墙边能接住载鱼水块的凹槽。",
                        "#######", "#....##", "#.~#..#", "#E#~~##", "##.#~P#", "#.#.~##", "#######");
                case 1:
                    return new Level("双门回流", "石墙把水道隔成两边。先让载鱼水块穿门，出门时水还会沿重力继续流动。",
                        "#########", "#~..#..##", "#~1##..E#", "#P..#...#", "#...#.2##", "#~..#..~#", "#########");
                case 2:
                    return new Level("隔膜换乘", "薄膜只让鱼通过。让两池的水同时贴到膜两侧，再横穿薄膜换乘。",
                        "#######", "#..#E##", "#.##..#", "#..M.~#", "#~.##~#", "#P~#.~#", "#######");
                case 3:
                    return new Level("余水控闸", "远处的水要一直压住按钮，闸门才会保持开启。鱼碰到闸门会受伤，先安排好两股水。",
                        "########", "#.~..#E#", "#.#..#.#", "###s~#~#", "#.#..D.#", "#P.~#..#", "########");
                default:
                    return new Level("回声潮锁", "用空水压住按钮，避开地刺并顺着单向阀过闸。先到右下取珠，再找回到上方出口的水路。",
                        "#########", "##.####E#", "##..#.#.#", "#.P#.>D.#", "#~#G.~#.#", "#~.#~####", "##s#....#", "##.B~~#K#", "#########");
            }
        }
    }
}
