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
        const int LakeLeft = -9, LakeTop = 15, LakeWidth = 60, LakeHeight = 44;
        static readonly Vector2 MapCenter = new Vector2(19, -7);

        static readonly Vector2[] BasinCenters =
        {
            new Vector2(0, 0), new Vector2(16, 8), new Vector2(34, 3),
            new Vector2(29, -17), new Vector2(8, -21), new Vector2(44, -15)
        };
        static readonly Vector2Int[] Landings =
        {
            new Vector2Int(6, 0), new Vector2Int(16, 2), new Vector2Int(28, 3),
            new Vector2Int(29, -11), new Vector2Int(8, -15), new Vector2Int(39, -15)
        };
        static readonly Vector2Int ExpeditionStart = new Vector2Int(10, -3);
        static readonly Vector2Int[] ApproachStarts =
        {
            new Vector2Int(6, 0), new Vector2Int(11, 5), new Vector2Int(28, 3),
            new Vector2Int(26, -21), new Vector2Int(3, -20), new Vector2Int(47, -12)
        };
        static readonly Vector2Int[] ApproachMouths =
        {
            new Vector2Int(3, 0), new Vector2Int(11, 8), new Vector2Int(30, 1),
            new Vector2Int(29, -21), new Vector2Int(3, -23), new Vector2Int(47, -15)
        };
        static readonly Level[] BasinBoards =
        {
            new Level("初潮岩廊", "先换到旁边的活水，再旋转，让载鱼水块流进石门。",
                "#####", "#E.~#", "###P#", "#####"),
            new Level("双门回廊", "找到正对传送门的水块，再把它转到下游。",
                "#########", "#~..#..##", "#~1.#..E#", "#P..#...#", "#~..#.2.#", "#~..#...#", "#########"),
            new Level("薄膜回廊", "两边都有水时，鱼才能穿过薄膜换乘。",
                "#######", "#.##E##", "#.##..#", "#..M.~#", "#~.#.~#", "#P~#.~#", "#######"),
            new Level("感应水廊", "用另一股水压住感应板，载鱼的水就能越过闸口。",
                "###########", "#.........#", "#.........#", "#s~.#.....#", "###......##", "#.###P..DE#", "###########"),
            new Level("旧箱回廊", "推动木箱改变水路，再转向石门。",
                "#########", "####E####", "#.##.#..#", "#.##.#2.#", "#.##.#..#", "#PB~~1..#", "#########"),
            new Level("回声暗门", "先换到相邻水块，再把这股水送入暗门。",
                "#####", "#E.~#", "###P#", "#####"),
        };

        static readonly Color[] PalaceStone =
        {
            new Color32(164, 185, 146, 255), new Color32(130, 171, 195, 255),
            new Color32(176, 152, 200, 255), new Color32(201, 173, 131, 255),
            new Color32(187, 139, 146, 255), new Color32(203, 174, 132, 255)
        };

        static readonly Color Ink = new Color32(12, 23, 37, 245);
        static readonly Color Glass = new Color32(10, 24, 32, 165);
        static readonly Color Control = new Color32(32, 55, 73, 255);
        static readonly Color Paper = new Color32(235, 244, 248, 255);
        static readonly Color Muted = new Color32(161, 185, 201, 255);
        static readonly Color Aqua = new Color32(103, 225, 203, 255);
        static readonly Color CaveWall = new Color32(99, 132, 139, 255);
        static readonly Color CaveFloor = new Color32(152, 167, 154, 255);

        sealed class Basin
        {
            public int Index;
            public Level Level;
            public Transform Root;
            public Position State, Initial;
            public SpriteRenderer Fish, Gate;
            public SpriteRenderer[] Water, Boxes, Tokens;
            public readonly Stack<Position> History = new Stack<Position>();

            public Vector2 Cell(int cell) => new Vector2(cell % Level.Width - (Level.Width - 1) * .5f,
                (Level.Height - 1) * .5f - cell / Level.Width);
        }

        Basin activeBasin;
        Camera view;
<<<<<<< HEAD
        Sprite water, fish, pearl, sensor, membrane;
        Sprite boulder, rubble;
=======
        Sprite water, crate, fish, pearl, gate, sensor, membrane;
        SpriteRenderer channelFish, rideWater;
        Sprite[] fishSwimR, fishSwimL, fishIdleR, fishIdleL, fishBubbleR, fishBubbleL;
        float fishAnim, fishIdleAnim, fishOnceClock, fishOnceWait;
        bool fishIdle, fishOnceActive;
        FishFacing fishFacing = FishFacing.Right;
<<<<<<< Updated upstream
=======
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50
>>>>>>> Stashed changes
        Transform world;
        [SerializeField, HideInInspector] SpriteRenderer backdrop;
        [SerializeField, HideInInspector] Transform generated;
        [SerializeField, HideInInspector] Sprite solid;
        Image objective;
        Button overviewButton;
        Text title, goal, status;
        int worldTurn;
        int currentPalace = -1;
        int openLanding = -1;
        Image upperMatte, lowerMatte;
        Text sceneTitle;
        CanvasGroup hudGroup;
        float cinematic;
        float nextUndo;
        readonly List<SpriteRenderer> guideLights = new List<SpriteRenderer>();
        bool busy, overview;
        Vector2? passageFocus;
        Vector2? rotationFocus;
        Vector2 cameraVelocity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (SceneManager.GetActiveScene().name == GameSession.HubScene &&
                FindFirstObjectByType<HubGame>() == null)
                new GameObject("WaterTurn Map").AddComponent<HubGame>();
        }

        void OnEnable()
        {
            if (activeBasin != null) return;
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
            currentPalace = GameSession.CurrentPalace;
            openLanding = currentPalace >= 0 ? currentPalace : CanEnterHidden() ? BasinBoards.Length - 1 : -1;
            LoadArt();
            BuildWorld(returned);
            BuildHud();
            title.text = "潮汐洞穴";
            RefreshGuidance();
            FocusCamera(CameraTarget());
            if (currentPalace > 0 && returned == currentPalace * Campaign.LevelsPerChapter - 1)
                StartCoroutine(RevealPalace(activeBasin));
        }
        void LoadArt()
        {
            solid = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, Texture2D.whiteTexture.width,
                Texture2D.whiteTexture.height), Vector2.one * .5f, 1);
            water = ForgeBoard.BrushSprite('~');
            fish = ForgeBoard.BrushSprite('P');
            sensor = Resources.Load<Sprite>("Art/Ground/timed_sensor_button");
            pearl = Resources.Load<Sprite>("Art/Ground/pearl_pixel");
            membrane = Resources.Load<Sprite>("Art/Ground/membrane_bridge");
<<<<<<< Updated upstream
=======
<<<<<<< HEAD
            boulder = Resources.Load<Sprite>("Art/Props/rock_boulder_00");
            rubble = Resources.Load<Sprite>("Art/Props/rock_debris_02");
=======
>>>>>>> Stashed changes
            // The hall fish used to be one static swim frame; give it the same
            // swim / idle / bubble sets the other hosts use. It stays side-on and
            // mirrored with flipX, so only the left/right sets are needed.
            fishSwimR = FishArt.Swim(FishFacing.Right);
            fishSwimL = FishArt.Swim(FishFacing.Left);
            fishIdleR = FishArt.Idle(FishFacing.Right);
            fishIdleL = FishArt.Idle(FishFacing.Left);
            fishBubbleR = FishArt.Bubble(FishFacing.Right);
            fishBubbleL = FishArt.Bubble(FishFacing.Left);
<<<<<<< Updated upstream
=======
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50
>>>>>>> Stashed changes
        }

        void OnDestroy()
        {
            if (backdrop != null) Destroy(backdrop.gameObject);
            if (solid != null) Destroy(solid);
        }

        void BuildWorld(int returned)
        {
            view = Camera.main;
            if (view == null) view = new GameObject("Map Camera").AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = CloseZoom();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Ink;
            view.transform.rotation = Quaternion.identity;
            Sprite bg = Resources.Load<Sprite>("Art/Background/bg_board");
            if (bg != null) backdrop = SpriteAt(view.transform, "Cave backdrop", bg, Vector2.zero, 1,
                new Color32(53, 67, 76, 255), -98);

            BuildCavern();
            BuildBasin();
        }
        void BuildCavern()
        {
            // This is the dry cave rock underneath all six pools, not a walkable floor.
            for (int y = -28; y <= 14; y += 2)
                for (int x = -8; x <= 50; x += 2)
                {
                    var cell = new Vector2(x, y);
                    float nearest = float.MaxValue;
                    foreach (Vector2 center in BasinCenters)
                        nearest = Mathf.Min(nearest, Vector2.Distance(cell, center));
                    float edge = 8.2f + .8f * Mathf.Sin(x * .72f + y * .47f);
                    float cave = Mathf.Clamp01(1 - nearest / edge) * .24f;
                    bool shelf = Mathf.Abs(x - 15) < 3 && Mathf.Abs(y + 7) < 5;
                    if (nearest >= edge && !shelf) continue;
                    SpriteAt(world, "Cavern bedrock", shelf ? boulder : ForgeTerrain.WallPreview, cell,
                        shelf ? 2.6f : 2.03f, Color.Lerp(Ink, CaveWall, shelf ? .62f : cave), -9);
                }
        }

        static int MapIndex(Vector2Int at) => (LakeTop - at.y) * LakeWidth + at.x - LakeLeft;

        static void CutSpring(char[] cells, params (int x, int y)[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var at = new Vector2Int(points[i - 1].x, points[i - 1].y);
                var end = new Vector2Int(points[i].x, points[i].y);
                var step = new Vector2Int(Math.Sign(end.x - at.x), Math.Sign(end.y - at.y));
                for (; at != end; at += step) cells[MapIndex(at)] = 'o';
                cells[MapIndex(end)] = 'o';
            }
        }

        static Level BuildMapLevel(int chapter)
        {
            char[] cells = new char[LakeWidth * LakeHeight];
            for (int i = 0; i < cells.Length; i++) cells[i] = '#';
            CutSpring(cells, (6, 0), (6, -3), (12, -3), (12, 1), (20, 1), (20, -3), (25, -3), (25, 3), (28, 3));
            CutSpring(cells, (16, 1), (16, 2));
            CutSpring(cells, (25, -3), (25, -8), (29, -8), (29, -11));
            CutSpring(cells, (12, -3), (12, -8), (8, -8), (8, -15));
            CutSpring(cells, (8, -12), (19, -12), (19, -8), (25, -8));
            CutSpring(cells, (29, -8), (35, -8), (35, -15), (39, -15));
            CutSpring(cells, (10, -4), (12, -4));
            CutSpring(cells, (11, 0), (13, 0));
            CutSpring(cells, (20, -4), (23, -4), (23, -3));
            CutSpring(cells, (32, -7), (35, -7));
            CutSpring(cells, (8, -14), (10, -14), (10, -13));
            cells[MapIndex(new Vector2Int(10, -13))] = 'G';
            cells[MapIndex(new Vector2Int(34, -7))] = 'G';
            cells[MapIndex(new Vector2Int(22, -4))] = 'G';

            if (chapter < 0)
            {
                cells[0] = 'P';
                cells[LakeWidth - 1] = 'E';
            }
            else
            {
                switch (chapter)
                {
                    case 0: CutSpring(cells, (6, 0), (3, 0)); break;
                    case 1: CutSpring(cells, (16, 2), (11, 2), (11, 8)); break;
                    case 2: CutSpring(cells, (28, 3), (28, 1), (30, 1)); break;
                    case 3: CutSpring(cells, (29, -11), (23, -11), (23, -21), (29, -21)); break;
                    case 4: CutSpring(cells, (8, -15), (3, -15), (3, -23)); break;
                    case 5: CutSpring(cells, (39, -15), (39, -11), (47, -11), (47, -15)); break;
                }
                Level approach = BasinBoards[chapter];
                Vector2 center = BasinCenters[chapter];
                int left = (int)center.x - approach.Width / 2;
                int top = (int)center.y + approach.Height / 2;
                for (int y = 0; y < approach.Height; y++)
                    for (int x = 0; x < approach.Width; x++)
                        cells[MapIndex(new Vector2Int(left + x, top - y))] = approach.Tiles[y * approach.Width + x];
                switch (chapter)
                {
                    case 0: cells[MapIndex(new Vector2Int(2, 0))] = 'M'; break;
                    case 1: cells[MapIndex(new Vector2Int(12, 8))] = 'M'; break;
                    case 2: cells[MapIndex(new Vector2Int(31, 1))] = 'M'; break;
                    case 3: cells[MapIndex(new Vector2Int(29, -20))] = 'M'; break;
                    case 4:
                        cells[MapIndex(new Vector2Int(4, -23))] = 'M';
                        break;
                    case 5: cells[MapIndex(new Vector2Int(46, -15))] = 'M'; break;
                }
            }
            var rows = new string[LakeHeight];
            for (int y = 0; y < LakeHeight; y++) rows[y] = new string(cells, y * LakeWidth, LakeWidth);
            string hint = chapter >= 0 ? BasinBoards[chapter].Hint : "五座宫殿已通关。";
            return new Level("潮汐洞穴", hint, rows);
        }

        static Position MapStart(Level level, int chapter)
        {
            Position settled = Puzzle.Begin(level);
            int start = MapIndex(chapter >= 0 ? ApproachStarts[chapter] : ExpeditionStart);
            return new Position(settled.Water, Array.IndexOf(settled.Water, start), settled.Boxes, settled.Turn,
                settled.Gate, settled.Pearl);
        }

        void BuildBasin()
        {
            int index = openLanding;
            Level level = BuildMapLevel(index);
            Position initial = MapStart(level, index);
            var root = new GameObject(level.Name).transform;
            root.SetParent(world, false);
            root.localPosition = new Vector2(LakeLeft + (LakeWidth - 1) * .5f, LakeTop - (LakeHeight - 1) * .5f);
            var basin = new Basin
            {
                Index = index, Level = level, Root = root, State = initial, Initial = initial,
                Water = new SpriteRenderer[level.Start.Water.Length], Boxes = new SpriteRenderer[level.Start.Boxes.Length],
                Tokens = new SpriteRenderer[level.Tiles.Length],
                Fish = SpriteAt(root, "Basin fish", fish, Vector2.zero, .85f, Paper, 9)
            };
            activeBasin = basin;
            var rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++) rows[y] = level.Tiles.Substring(y * level.Width, level.Width);
            for (int i = 0; i < level.Tiles.Length; i++)
            {
                char tile = level.Tiles[i];
                Vector2 at = basin.Cell(i);
                int x = i % level.Width, y = i / level.Width;
                if (tile == '#' && (x == 0 || x == level.Width - 1 || y == 0 || y == level.Height - 1 ||
                    (rows[y][x - 1] == '#' && rows[y][x + 1] == '#' && rows[y - 1][x] == '#' && rows[y + 1][x] == '#')))
                    continue;
                Sprite ground = tile == '#' ? ForgeTerrain.Wall(rows, i % level.Width, i / level.Width) : ForgeTerrain.Floor;
                SpriteAt(root, "Open cave masonry", ground, at, 1.02f, tile == '#' ? CaveWall : CaveFloor, 0);
                Sprite token = tile switch
                {
                    'S' or 's' or 'X' or 'D' or 'd' => sensor,
                    'M' or 'G' => membrane,
                    'K' => pearl,
                    '1' or '2' => WaterGame.PortalSprite,
                    _ => null
                };
                if (token != null)
                    basin.Tokens[i] = SpriteAt(root, "Basin mechanism", token, at, .80f,
                        tile == 'G' ? new Color32(179, 119, 104, 255) : Paper, 5);
                if (tile == 'G') Mark(root, at, "╫", new Color32(221, 162, 142, 255));
                if (tile == '>') Mark(root, at, "→", Aqua);
                if (tile == 'o' && (x * 31 + y * 17) % 7 == 0)
                    BuildCaveFringe(root, at);
            }
            for (int i = 0; i < basin.Water.Length; i++)
                basin.Water[i] = SpriteAt(root, "Water block", water, Vector2.zero, 1.02f, Paper, 3);
            for (int i = 0; i < basin.Boxes.Length; i++)
                basin.Boxes[i] = SpriteAt(root, "Crate", ForgeBoard.BrushSprite('B'), Vector2.zero, .87f, Paper, 6);
            DrawBasin(basin);
            if (index >= 0)
            {
                BuildPalaceGate(basin);
                BuildApproachLights(basin);
            }
        }

        void BuildApproachLights(Basin basin)
        {
            Vector2Int start = ApproachStarts[basin.Index];
            Vector2Int target = ApproachMouths[basin.Index];
            var queue = new Queue<Vector2Int>();
            var parent = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            queue.Enqueue(start);
            Vector2Int[] offsets = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            while (queue.Count > 0 && !parent.ContainsKey(target))
            {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int offset in offsets)
                {
                    Vector2Int next = cell + offset;
                    int index = MapIndex(next);
                    if (index < 0 || index >= basin.Level.Tiles.Length || basin.Level.Tiles[index] != 'o' ||
                        parent.ContainsKey(next)) continue;
                    parent[next] = cell;
                    queue.Enqueue(next);
                }
            }
            if (!parent.ContainsKey(target)) return;
            for (Vector2Int cell = target; cell != start; cell = parent[cell])
            {
                Vector2 point = basin.Cell(MapIndex(cell)) + new Vector2(.29f, .29f);
                bool atMouth = cell == target;
                guideLights.Add(SpriteAt(basin.Root, "Trail lantern", pearl, point, atMouth ? .39f : .23f,
                    PalaceStone[basin.Index], 6));
            }
            Mark(basin.Root, basin.Cell(MapIndex(target)) + new Vector2(0, .52f), PalaceSigil(basin.Index), Paper, 7);
        }

        void RefreshGuidance()
        {
            var basin = activeBasin;
            if (basin.Index < 0)
            {
                goal.text = basin.Level.Hint;
                return;
            }
            float distance = Vector2.Distance(basin.Cell(basin.State.Fish), basin.Cell(MapIndex(ApproachMouths[basin.Index])));
            bool near = basin.Level.Tiles[basin.State.Fish] != 'o' || distance <= 1.5f;
            goal.text = near ? basin.Level.Hint : "沿岩边的小灯，找到通往宫门的水路。";
        }

        void DrawBasin(Basin basin)
        {
            for (int i = 0; i < basin.Water.Length; i++)
            {
                basin.Water[i].transform.localPosition = basin.Cell(basin.State.Water[i]);
                basin.Water[i].color = basin.Level.Tiles[basin.State.Water[i]] == 'o' ?
                    new Color32(102, 159, 164, 152) : Paper;
                Size(basin.Water[i], 1.02f);
            }
            for (int i = 0; i < basin.Boxes.Length; i++)
                basin.Boxes[i].transform.localPosition = basin.Cell(basin.State.Boxes[i]);
            basin.Fish.transform.localPosition = basin.Cell(basin.State.Fish);
            Size(basin.Fish, .85f);
            for (int i = 0; i < basin.Tokens.Length; i++)
            {
                var token = basin.Tokens[i];
                if (token == null) continue;
                char tile = basin.Level.Tiles[i];
                if (tile == 'K') token.enabled = !basin.State.Pearl;
                if (tile == 'D' || tile == 'd') token.color = basin.State.Gate ? Aqua : Muted;
                if (tile == 'S' || tile == 's') token.color = Array.IndexOf(basin.State.Water, i) >= 0 ? Aqua : Paper;
                if (tile == '1' || tile == '2') token.sprite = WaterGame.PortalSprite;
            }
        }

        void BuildCaveFringe(Transform root, Vector2 at)
        {
            SpriteAt(root, "Spring bank pebbles", rubble, at + new Vector2(.27f, -.3f), .38f,
                new Color32(108, 145, 124, 255), 4);
            SpriteAt(root, "Spring bud", pearl, at + new Vector2(.32f, -.19f), .12f,
                new Color32(128, 217, 172, 210), 4);
        }

        void ResetBasin()
        {
            var basin = activeBasin;
            if (busy || overview) return;
            basin.State = basin.Initial;
            basin.History.Clear();
            worldTurn = 0;
            world.localRotation = Quaternion.identity;
            world.localPosition = Vector3.zero;
            basin.Root.localRotation = Quaternion.identity;
            DrawBasin(basin);
            RefreshGuidance();
            status.text = "已回到洞穴起点。";
        }

        void UndoBasin()
        {
            if (busy || overview || WaterFx.Busy || activeBasin.History.Count == 0) return;
            var basin = activeBasin;
            Position previous = basin.History.Pop();
            Vector3 screenFocus = basin.Fish.transform.position;
            Vector3 pivot = world.InverseTransformPoint(basin.Root.TransformPoint(basin.Cell(previous.Fish)));
            worldTurn = previous.Turn;
            RotateAround(-90 * worldTurn, pivot, screenFocus);
            basin.State = previous;
            DrawBasin(basin);
            RefreshGuidance();
            status.text = "已撤回一步";
        }
        IEnumerator PlayBasin(Basin basin, Move move, Position next, List<PortalTransit>[] paths)
        {
            busy = true;
            Position from = basin.State;
            basin.History.Push(from);
            if (move == Move.Turn || move == Move.TurnLeft) yield return RotateWorld(move);
            const float settleTime = .17f;
            for (float elapsed = 0; elapsed < settleTime; elapsed += Time.unscaledDeltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, elapsed / settleTime);
                for (int i = 0; i < basin.Water.Length; i++)
                {
                    if (from.Water[i] == next.Water[i] && i != next.Rider) continue;
                    Vector2 a = basin.Cell(from.Water[i]);
                    Vector2 b = basin.Cell(next.Water[i]);
                    var path = paths?[i];
                    Vector2 point = Vector2.Lerp(a, b, t);
                    float scale = 1;
                    if (path != null && path.Count > 0)
                    {
                        float leg = t * (path.Count + 1);
                        int segment = Mathf.Min((int)leg, path.Count);
                        float u = leg - segment;
                        if (segment > 0) a = basin.Cell(path[segment - 1].Exit);
                        if (segment < path.Count) b = basin.Cell(path[segment].Entrance);
                        point = Vector2.Lerp(a, b, u);
                        if (segment > 0) scale = Mathf.Min(scale, .08f + u * 3);
                        if (segment < path.Count) scale = Mathf.Min(scale, .08f + (1 - u) * 3);
                    }
                    basin.Water[i].transform.localPosition = point;
                    Size(basin.Water[i], 1.02f * scale);
                    if (i == next.Rider)
                    {
                        basin.Fish.transform.localPosition = from.Rider == next.Rider ? point :
                            Vector2.Lerp(basin.Cell(from.Fish), point, t);
                        Size(basin.Fish, .85f * scale);
                    }
                }
                yield return null;
            }
            basin.State = next;
            DrawBasin(basin);
            RefreshGuidance();
            busy = false;
            if (!Puzzle.Won(basin.Level, next)) yield break;
            if (basin.Index < 0) yield break;
            if (basin.Index < BasinBoards.Length - 1)
                GameSession.RecordChapterKnowledge(basin.Index);
            int level = basin.Index == BasinBoards.Length - 1 ? Campaign.VisibleLevels : GameSession.PalaceLevelsCleared;
            yield return EnterPalace(basin, level);
        }
        static string PalaceSigil(int chapter) => chapter switch
        {
            0 => "◇", 1 => "△", 2 => "◆", 3 => "✦", _ => "◎"
        };

        void BuildPalaceGate(Basin basin)
        {
            var facade = new GameObject("Palace gate " + (basin.Index + 1)).transform;
            facade.SetParent(basin.Root, false);
            facade.localPosition = basin.Cell(basin.Level.Exit);
            if (basin.Index == BasinBoards.Length - 1)
            {
                basin.Gate = SpriteAt(facade, "Echo seal", WaterGame.PortalSprite, Vector2.zero, .77f, PalaceStone[basin.Index], 6);
                return;
            }
            facade.localScale = Vector3.one * .58f;
            Color stone = PalaceStone[basin.Index];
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
            basin.Gate = SpriteAt(facade, "Tidal seal", WaterGame.PortalSprite,
                new Vector2(0, -.16f), .85f, Aqua, 6);
            Mark(facade, new Vector2(0, 1.23f), (basin.Index + 1).ToString("00"), Aqua, 7);
        }

        IEnumerator RevealPalace(Basin basin)
        {
            status.text = "下一座宫殿已出现，按 Tab 查看路线。";
            Transform arch = basin.Gate.transform.parent;
            Vector3 scale = arch.localScale;
            for (float elapsed = 0; elapsed < .68f; elapsed += Time.unscaledDeltaTime)
            {
                arch.localScale = scale * Mathf.SmoothStep(.1f, 1, elapsed / .68f);
                yield return null;
            }
            arch.localScale = scale;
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
            overviewButton = ActionButton(hud, "潮汐图 · Tab", 1098, 24, 148, ToggleOverview);
            var emblem = ForgeUi.Box(hud, "Progress pearl", Aqua, 34, 27, 20, 20);
            emblem.sprite = pearl;
            emblem.preserveAspect = true;
            string palaceLabel;
            if (currentPalace >= 0)
            {
                int first = currentPalace * Campaign.LevelsPerChapter + 1;
                palaceLabel = $"第 {currentPalace + 1} 座宫殿  ·  {first:00}–{first + Campaign.LevelsPerChapter - 1:00} 关";
            }
<<<<<<< HEAD
            else palaceLabel = openLanding >= 0 ? "五座已通关  ·  回声暗门" : "五座宫殿已通关";
            ForgeUi.Label(hud, palaceLabel, 18, Paper, TextAnchor.MiddleLeft, 64, 22, 270, 31);
            objective = ForgeUi.Box(hud, "Objective", Glass, 25, 69, 256, 132);
            title = ForgeUi.Label(hud, "", 23, Paper, TextAnchor.MiddleLeft, 36, 75, 234, 34);
            goal = ForgeUi.Label(hud, "", 15, Muted, TextAnchor.UpperLeft, 36, 113, 234, 48);
            status = ForgeUi.Label(hud, "", 15, Aqua, TextAnchor.UpperLeft, 36, 166, 234, 33);
            ActionButton(hud, "Q ↶", 31, 655, 69, () => Play(Move.TurnLeft));
            ActionButton(hud, "E ↷", 106, 655, 69, () => Play(Move.Turn));
            ActionButton(hud, "R 重置", 181, 655, 86, ResetBasin);
            ActionButton(hud, "Z 撤回", 273, 655, 88, UndoBasin);
            ActionButton(hud, "果冻潮池", 1108, 655, 138,
                () => { if (!busy) WaterFx.GoToJellyRun(-1); });
=======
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
<<<<<<< Updated upstream
=======
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50
>>>>>>> Stashed changes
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

        static bool CanEnterHidden() => GameSession.PalaceLevelsCleared >= Campaign.VisibleLevels &&
            GameSession.HiddenUnlocked && !GameSession.HiddenCleared;

<<<<<<< HEAD
=======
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
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50

        IEnumerator RotateWorld(Move move)
        {
            float start = -90 * worldTurn;
            float delta = move == Move.Turn ? -90 : 90;
            rotationFocus = CameraTarget();
            Vector3 focus = activeBasin.Fish.transform.position;
            Vector3 pivot = world.InverseTransformPoint(focus);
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

        Vector2 CameraTarget() => passageFocus ?? rotationFocus ?? (Vector2)activeBasin.Fish.transform.position;

        void ToggleOverview()
        {
            if (busy || WaterFx.Busy) return;
            overview = !overview;
            ForgeUi.SetLabel(overviewButton, overview ? "返回探索 · Tab" : "潮汐图 · Tab");
            title.text = overview ? "潮汐洞穴" : BasinBoards[Mathf.Max(0, openLanding)].Name;
            if (overview) goal.text = "看岩壁和水道的分岔，找通往宫门的路。";
            else RefreshGuidance();
            status.text = "";
        }
        float CloseZoom() => Mathf.Max(6.45f, 10.1f / view.aspect);
        float OverviewZoom() => Mathf.Max(33f, 44f / view.aspect);

        void LateUpdate()
        {
            if (view == null || activeBasin == null) return;
            for (int i = 0; i < guideLights.Count; i++)
            {
                var light = guideLights[i];
                Color color = light.color;
                color.a = .82f + .18f * Mathf.Sin(Time.unscaledTime * 2.2f + i * .38f);
                light.color = color;
            }
            Vector2 target = overview ? (Vector2)world.TransformPoint(MapCenter) : CameraTarget();
            FocusCamera(Vector2.SmoothDamp(view.transform.position, target, ref cameraVelocity,
                .28f, Mathf.Infinity, Time.unscaledDeltaTime));
            float zoom = overview ? OverviewZoom() : CloseZoom();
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

        IEnumerator EnterPalace(Basin basin, int level)
        {
            busy = true;
            hudGroup.interactable = false;
            var riderWater = basin.Water[basin.State.Rider];
            passageFocus = basin.Fish.transform.position;
            sceneTitle.text = Campaign.Levels[level].Name;
            sceneTitle.enabled = true;
            for (float elapsed = 0; elapsed < .74f; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / .74f;
                cinematic = Mathf.SmoothStep(0, 1, t);
                float pull = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.42f, .96f, t));
                Size(basin.Fish, Mathf.Lerp(.85f, .12f, pull));
                Size(riderWater, Mathf.Lerp(1.02f, .17f, pull));
                basin.Fish.color = new Color(Paper.r, Paper.g, Paper.b, 1 - pull);
                basin.Gate.sprite = WaterGame.PortalFlashFrame(t);
                upperMatte.rectTransform.sizeDelta = lowerMatte.rectTransform.sizeDelta = new Vector2(0, 110 * cinematic);
                hudGroup.alpha = 1 - Mathf.Clamp01(t * 4);
                sceneTitle.color = new Color(Paper.r, Paper.g, Paper.b, Mathf.Clamp01(t * 3 - .5f));
                yield return null;
            }
            GameSession.BeginPalaceRun(level);
            WaterFx.GoToLevel(level);
        }

        void Update()
        {
<<<<<<< HEAD
            if (activeBasin == null || busy || WaterFx.Busy) return;
=======
            if (channelFish == null) return;
            foreach (var room in rooms)
                foreach (int cell in room.PortalCells)
                    room.Mechanisms[cell].sprite = WaterGame.PortalIdleFrame();

            AnimateHallFish(Time.unscaledDeltaTime);

<<<<<<< Updated upstream
=======
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50
>>>>>>> Stashed changes
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.tabKey.wasPressedThisFrame) ToggleOverview();
            else if (keys.zKey.wasPressedThisFrame)
            {
                UndoBasin();
                nextUndo = Time.unscaledTime + .35f;
            }
            else if (keys.zKey.isPressed && Time.unscaledTime >= nextUndo)
            {
                UndoBasin();
                nextUndo = Time.unscaledTime + .12f;
            }
            else if (keys.rKey.wasPressedThisFrame) ResetBasin();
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
            var basin = activeBasin;
            var paths = basin.Level.HasPortal ? new List<PortalTransit>[basin.State.Water.Length] : null;
            Position next = Puzzle.Apply(basin.Level, basin.State, move, out Block block, paths, out _);
            if (next == null || Puzzle.OnGate(basin.Level, next))
            {
                status.text = block == Block.Grate || Puzzle.OnGate(basin.Level, next) ? "栅栏或闸门会伤到鱼。让空水先通过。" :
                    block == Block.Arrow ? "单向阀只允许顺着箭头通过。" : block == Block.Crate ? "箱子前方没有空位。" :
                    "这里没有可以换乘的水块。";
                return;
            }
            status.text = "";
            StartCoroutine(PlayBasin(basin, move, next, paths));
        }
        public void DebugTravelTo(int level) => WaterFx.GoToLevel(level);

    }
}
