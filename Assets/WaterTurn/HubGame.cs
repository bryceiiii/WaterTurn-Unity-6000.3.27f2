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
        static readonly Vector2 MapCenter = new Vector2(19, -8);
        static readonly Color[] PalaceStone =
        {
            new Color32(164, 185, 146, 255), new Color32(130, 171, 195, 255),
            new Color32(176, 152, 200, 255), new Color32(201, 173, 131, 255),
            new Color32(187, 139, 146, 255), new Color32(199, 168, 119, 255)
        };

        static readonly Color Ink = new Color32(12, 23, 37, 245);
        static readonly Color Glass = new Color32(10, 24, 32, 165);
        static readonly Color Control = new Color32(32, 55, 73, 255);
        static readonly Color Paper = new Color32(235, 244, 248, 255);
        static readonly Color Muted = new Color32(161, 185, 201, 255);
        static readonly Color Aqua = new Color32(103, 225, 203, 255);
        static readonly Color Warning = new Color32(255, 185, 133, 255);
        static readonly Color CaveFloor = new Color32(152, 167, 154, 255);

        sealed class Chamber
        {
            public readonly Level Level;
            public readonly Transform Root;
            public readonly Stack<Position> History = new Stack<Position>();
            public readonly List<int> PortalCells = new List<int>();
            public readonly SpriteRenderer[] Water, Boxes, Mechanisms;
            public readonly SpriteRenderer Fish;
            public Position State;
            public Position Initial;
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

        Chamber Room;
        readonly List<SpriteRenderer> guideLights = new List<SpriteRenderer>();
        SpriteRenderer palaceSeal;
        Camera view;
        Sprite water, crate, fish, pearl, gate, sensor, membrane;
        Sprite[] fishSwimR, fishSwimL, fishIdleR, fishIdleL, fishBubbleR, fishBubbleL;
        float fishAnim, fishIdleAnim, fishOnceClock, fishOnceWait;
        bool fishIdle, fishOnceActive;
        FishFacing fishFacing = FishFacing.Right;
        Transform world;
        [SerializeField, HideInInspector] SpriteRenderer backdrop;
        [SerializeField, HideInInspector] Transform generated;
        [SerializeField, HideInInspector] Sprite solid;
        Button overviewButton;
        Text title, goal, status, sceneTitle;
        int active, worldTurn;
        Vector2Int arrivalCell;
        bool returnedFromPalace;
        Image upperMatte, lowerMatte;
        CanvasGroup hudGroup;
        float cinematic, nextUndo, nextSwim;
        bool busy, overview;
        Vector2? passageFocus, rotationFocus;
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
            if (solid != null) Destroy(solid);
            generated = new GameObject("Tidal cave runtime").transform;
            generated.SetParent(transform, false);
            world = new GameObject("Rotating palace map").transform;
            world.SetParent(generated, false);
            int returned = GameSession.ReturnLevel;
            int lastCompleted = GameSession.LastCompletedLevel;
            GameSession.ReturnLevel = -1;
            GameSession.ConsumeReturnChapter();
            GameSession.LastCompletedLevel = -1;
            active = GameSession.CurrentPalace;
            returnedFromPalace = IsCompletedPalaceReturn(returned, lastCompleted, GameSession.PalaceLevelsCleared);
            arrivalCell = returnedFromPalace ? PalaceSite(Campaign.Chapter(returned)) :
                active >= 0 ? ApproachStarts[active] : ExpeditionStart;
            LoadArt();
            BuildWorld();
            BuildHud();
            RefreshGuidance();
            FocusCamera(CameraTarget());
            if (returnedFromPalace) StartCoroutine(DissolvePalace(Campaign.Chapter(returned)));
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

            Room = BuildChamber(BuildMapLevel(active));
            BuildLandmarks(Room);
            if (!returnedFromPalace) RevealCurrentPalace();
        }

        void RevealCurrentPalace()
        {
            if (active < 0) return;
            palaceSeal = BuildPalaceGate(Room, active, Room.Cell(Room.Level.Exit));
            BuildGuide();
        }

        IEnumerator DissolvePalace(int chapter)
        {
            busy = true;
            SpriteRenderer seal = BuildPalaceGate(Room, chapter, Room.Cell(MapIndex(arrivalCell)));
            Transform facade = seal.transform.parent;
            Vector3 origin = facade.localPosition;
            Vector3 scale = facade.localScale;
            SpriteRenderer[] pieces = facade.GetComponentsInChildren<SpriteRenderer>();
            var colors = new Color[pieces.Length];
            for (int i = 0; i < pieces.Length; i++) colors[i] = pieces[i].color;
            var number = facade.GetComponentInChildren<TextMesh>();
            Color numberColor = number.color;

            while (WaterFx.Busy || WaterFx.PendingIrisOpen) yield return null;
            yield return new WaitForSecondsRealtime(.12f);
            const float duration = 1.05f;
            for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / duration;
                float sink = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, 1, t));
                facade.localPosition = origin + Vector3.down * (.72f * sink);
                facade.localScale = Vector3.Scale(scale, new Vector3(1, 1 - .46f * sink, 1));
                for (int i = 0; i < pieces.Length; i++)
                {
                    Color color = colors[i];
                    color.a *= pieces[i] == seal ? 1 - Mathf.Clamp01(t * 2.6f) : 1 - sink;
                    pieces[i].color = color;
                }
                number.color = new Color(numberColor.r, numberColor.g, numberColor.b, numberColor.a * (1 - sink));
                seal.sprite = WaterGame.PortalFlashFrame(t);
                yield return null;
            }
            facade.gameObject.SetActive(false);
            Destroy(facade.gameObject);
            RevealCurrentPalace();
            RefreshGuidance();
            status.text = active >= 0 ? "旧门已沉寂。沿暖灯寻找下一座宫殿。" : "最后一座宫殿已沉入水中。";
            busy = false;
        }

        SpriteRenderer BuildPalaceGate(Chamber room, int chapter, Vector2 at)
        {
            var facade = new GameObject("Palace gate").transform;
            facade.SetParent(room.Root, false);
            facade.localPosition = at;
            facade.localScale = Vector3.one * .64f;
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
            var seal = SpriteAt(facade, "Tidal seal", WaterGame.PortalSprite,
                new Vector2(0, -.16f), .85f, Aqua, 6);
            Mark(facade, new Vector2(0, 1.23f), (chapter + 1).ToString("00"), Aqua, 7);
            return seal;
        }

        Chamber BuildChamber(Level level)
        {
            var root = new GameObject(level.Name).transform;
            root.SetParent(world, false);
            root.localPosition = new Vector2(LakeLeft + (LakeWidth - 1) * .5f, LakeTop - (LakeHeight - 1) * .5f);
            var mechanisms = new SpriteRenderer[level.Tiles.Length];
            var drops = new SpriteRenderer[level.Start.Water.Length];
            var boxes = new SpriteRenderer[level.Start.Boxes.Length];
            var room = new Chamber(level, root, drops, boxes, mechanisms,
                SpriteAt(root, "Fish", fish, Vector2.zero, .83f, Paper, 7));
            room.Initial = MapStart(level, arrivalCell);
            room.State = room.Initial;
            string[] rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++)
                rows[y] = level.Tiles.Substring(y * level.Width, level.Width);
            for (int i = 0; i < level.Tiles.Length; i++)
            {
                char type = level.Tiles[i];
                Vector2 at = room.Cell(i);
                int x = i % level.Width, y = i / level.Width;
                if (type == '#' && (x == 0 || y == 0 || x == level.Width - 1 || y == level.Height - 1 ||
                    (rows[y][x - 1] == '#' && rows[y][x + 1] == '#' && rows[y - 1][x] == '#' && rows[y + 1][x] == '#')))
                    continue;
                Sprite ground = type == '#' ? ForgeTerrain.Wall(rows, i % level.Width, i / level.Width) : ForgeTerrain.Floor;
                Color stone = type == '#' ? new Color32(84, 117, 119, 255) :
                    type == 'o' ? new Color32(83, 121, 115, 255) : CaveFloor;
                SpriteAt(root, "Masonry", ground, at, 1.015f, stone, 0);
                switch (type)
                {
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

        static void FaceFish(Chamber room, Vector2 at, float scale)
        {
            var tr = room.Fish.transform;
            Vector3 delta = (Vector3)at - tr.localPosition;
            if (Mathf.Abs(delta.x) > .001f) room.Fish.flipX = delta.x < 0;
            tr.localPosition = at;
            tr.localRotation = Quaternion.identity;
            Size(room.Fish, scale);
        }

        void ResetHallFishOnce()
        {
            fishOnceWait = UnityEngine.Random.Range(3f, 5f);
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
            if (GameSession.PalaceLevelsCleared > 0)
                ActionButton(hud, "从宫殿 1 开始", 1071, 29, 177, RestartPalaceRoute);

            ForgeUi.Box(hud, "Objective", Glass, 25, 91, 290, 132);
            title = ForgeUi.Label(hud, "", 23, Paper, TextAnchor.MiddleLeft, 41, 96, 253, 38);
            goal = ForgeUi.Label(hud, "", 16, Muted, TextAnchor.UpperLeft, 41, 140, 253, 43);
            status = ForgeUi.Label(hud, "", 15, Aqua, TextAnchor.MiddleLeft, 41, 187, 253, 30);
            ActionButton(hud, "Q 左转", 40, 650, 100, () => Play(Move.TurnLeft));
            ActionButton(hud, "E 右转", 146, 650, 100, () => Play(Move.Turn));
            ActionButton(hud, "H 提示", 252, 650, 93, Hint);
            ActionButton(hud, "Z 撤回", 351, 650, 93, Undo);
            ActionButton(hud, "R 重置", 450, 650, 93, ResetRoom);
            if (active < 0 && GameSession.HiddenUnlocked)
                ActionButton(hud, "回声暗门", 1098, 650, 148, () => WaterFx.GoToLevel(Campaign.VisibleLevels));
            upperMatte = BuildMatte(canvas.transform, true);
            lowerMatte = BuildMatte(canvas.transform, false);
            var titleFrame = ForgeUi.Node(canvas.transform, "Cinematic title");
            titleFrame.anchorMin = titleFrame.anchorMax = titleFrame.pivot = new Vector2(.5f, .5f);
            titleFrame.anchoredPosition = Vector2.zero;
            titleFrame.sizeDelta = scaler.referenceResolution;
            sceneTitle = ForgeUi.Label(titleFrame, "", 29, Paper, TextAnchor.MiddleCenter, 320, 543, 640, 50);
            sceneTitle.enabled = false;
        }

        void AnimateHallFish(float dt)
        {
            var visible = Room.Fish;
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
            if (Room != null && Room.Fish != null) Room.Fish.sprite = sprite;
        }

        void Play(Move move)
        {
            if (busy || overview || WaterFx.Busy) return;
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
                if (active < 0) yield break;
                GameSession.RecordChapterKnowledge(active);
                yield return EnterLevelScene(GameSession.PalaceLevelsCleared);
                yield break;
            }
            else if (!start.Pearl && next.Pearl)
                status.text = "珍珠已取到。现在返回出口。";
            else if (start.Gate != next.Gate)
                status.text = next.Gate ? "闸门已打开。观察载鱼水块能否通过。" : "感应格失去压力，闸门关闭。";
            else
                status.text = "";
            RefreshGuidance();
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
                room.Water[i].transform.localPosition = room.Cell(state.Water[i]);
                room.Water[i].color = room.Level.Tiles[state.Water[i]] == 'o' ? new Color32(106, 164, 169, 166) : Paper;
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
                if (palaceSeal != null) palaceSeal.sprite = WaterGame.PortalFlashFrame(cinematic);
                yield return null;
            }
            GameSession.BeginPalaceRun(level);
            WaterFx.GoToLevel(level);
        }


        void BuildGuide()
        {
            Vector2Int from = arrivalCell, target = ApproachMouths[active];
            Vector2Int[] steps = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            var frontier = new Queue<Vector2Int>();
            var parent = new Dictionary<Vector2Int, Vector2Int> { [from] = from };
            frontier.Enqueue(from);
            while (frontier.Count > 0 && !parent.ContainsKey(target))
            {
                Vector2Int cell = frontier.Dequeue();
                foreach (var step in steps)
                {
                    Vector2Int next = cell + step;
                    int index = MapIndex(next);
                    if (index < 0 || index >= Room.Level.Tiles.Length || Room.Level.Tiles[index] != 'o' ||
                        parent.ContainsKey(next)) continue;
                    parent[next] = cell;
                    frontier.Enqueue(next);
                }
            }
            if (!parent.ContainsKey(target)) return;
            Color light = Color.Lerp(PalaceStone[active], new Color32(255, 230, 156, 255), .65f);
            int distance = 0;
            for (Vector2Int cell = target; cell != from; cell = parent[cell], distance++)
            {
                if (distance > 5 && distance % 4 != 0) continue;
                Vector2 point = Room.Cell(MapIndex(cell));
                if (cell == target)
                {
                    GateStone(Room.Root, "Carved trail marker", ForgeTerrain.WallPreview,
                        point + new Vector2(.36f, .4f), new Vector2(.38f, .65f), PalaceStone[active], 4);
                }
                guideLights.Add(SpriteAt(Room.Root, "Amber trail lamp", pearl, point + new Vector2(.28f, .31f),
                    cell == target ? .45f : .27f, light, 6));
            }
        }

        void BuildLandmarks(Chamber room)
        {
            Sprite rock = Resources.Load<Sprite>("Art/Props/rock_boulder_00");
            Sprite rubble = Resources.Load<Sprite>("Art/Props/rock_debris_02");
            var sites = new[]
            {
                (new Vector2Int(-5, -10), new Color32(121, 184, 147, 255), "苔石井"),
                (new Vector2Int(4, 12), new Color32(132, 191, 201, 255), "悬泉"),
                (new Vector2Int(48, 1), new Color32(160, 158, 219, 255), "晶缝"),
                (new Vector2Int(17, -23), new Color32(204, 174, 124, 255), "沉钟潭"),
                (new Vector2Int(47, -13), new Color32(135, 186, 197, 255), "静水回湾")
            };
            foreach (var (cell, tint, name) in sites)
            {
                Vector2 at = room.Cell(MapIndex(cell));
                SpriteAt(room.Root, name + "岩脊", rock, at + new Vector2(-.57f, .54f), 1.40f, tint, 2);
                SpriteAt(room.Root, name + "碎岩", rubble, at + new Vector2(.43f, -.35f), .86f, tint, 4);
                SpriteAt(room.Root, name + "灯芯", pearl, at + new Vector2(-.39f, .35f), .26f, tint, 5);
                SpriteAt(room.Root, name + "余光", pearl, at + new Vector2(.44f, -.28f), .15f, tint, 5);
                Mark(room.Root, at + new Vector2(.58f, .65f), name, tint, 6);
            }
            int cleared = active < 0 ? BasinBoards.Length : active;
            for (int i = 0; i < cleared; i++)
            {
                Vector2 at = room.Cell(MapIndex(PalaceSite(i)));
                SpriteAt(room.Root, "Spent palace plinth", ForgeTerrain.WallPreview, at, .86f,
                    new Color32(76, 104, 99, 255), 1);
                SpriteAt(room.Root, "Fallen capstone", rubble, at + new Vector2(.31f, -.32f), .63f,
                    new Color32(128, 151, 135, 255), 4);
            }
        }

        void RefreshGuidance()
        {
            title.text = active < 0 ? "五座宫殿已通关" : $"宫殿 {active + 1} / {BasinBoards.Length}";
            if (active < 0)
            {
                goal.text = "可以继续探索洞穴。";
                return;
            }
            if (overview)
            {
                int first = active * Campaign.LevelsPerChapter + 1;
                goal.text = $"岩边暖灯通往第 {first:00}–{first + Campaign.LevelsPerChapter - 1:00} 关的宫门。";
                return;
            }
            float distance = Vector2.Distance(Room.Cell(Room.State.Fish), Room.Cell(MapIndex(ApproachMouths[active])));
            goal.text = Room.Level.Tiles[Room.State.Fish] == 'o' && distance > 1.1f
                ? "按住 WASD 或方向键，沿暖灯游向水路入口。"
                : Room.Level.Hint + "  H 提示";
        }

        void Update()
        {
            if (Room == null || busy || WaterFx.Busy) return;
            foreach (int cell in Room.PortalCells) Room.Mechanisms[cell].sprite = WaterGame.PortalIdleFrame();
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

            // Successful moves take longer than this. The interval limits retries against walls.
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
            for (int i = 0; i < guideLights.Count; i++)
            {
                var light = guideLights[i];
                Color tint = light.color;
                tint.a = .83f + .17f * Mathf.Sin(Time.unscaledTime * 2.5f + i * .5f);
                light.color = tint;
            }
            Vector2 target = overview ? (Vector2)world.TransformPoint(MapCenter) : CameraTarget();
            FocusCamera(Vector2.SmoothDamp(view.transform.position, target, ref cameraVelocity,
                .28f, Mathf.Infinity, Time.unscaledDeltaTime));
            float zoom = overview ? Mathf.Max(36f, 48f / view.aspect) : Mathf.Max(6.3f, 9.7f / view.aspect);
            zoom *= Mathf.Lerp(1f, .71f, cinematic);
            view.orthographicSize = Mathf.Lerp(view.orthographicSize, zoom, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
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
            if (busy || WaterFx.Busy) return;
            overview = !overview;
            ForgeUi.SetLabel(overviewButton, overview ? "返回探索 · Tab" : "潮汐图 · Tab");
            RefreshGuidance();
        }

        void RestartPalaceRoute()
        {
            if (busy || WaterFx.Busy) return;
            GameSession.RestartPalaceRoute();
            WaterFx.GoToHub(-1);
        }

        void Undo()
        {
            if (busy || overview || WaterFx.Busy || Room.History.Count == 0) return;
            Vector3 focus = Room.Fish.transform.position;
            Room.State = Room.History.Pop();
            Room.Dead = false;
            worldTurn = Room.State.Turn;
            Vector3 pivot = world.InverseTransformPoint(Room.Root.TransformPoint(Room.Cell(Room.State.Fish)));
            RotateAround(-90 * worldTurn, pivot, focus);
            DrawState(Room, Room.State);
            RefreshGuidance();
            status.text = "已回退一步。";
        }

        void ResetRoom()
        {
            if (busy || overview || WaterFx.Busy) return;
            Room.State = Room.Initial;
            Room.History.Clear();
            Room.Dead = false;
            worldTurn = 0;
            world.localPosition = Vector3.zero;
            world.localRotation = Quaternion.identity;
            DrawState(Room, Room.State);
            RefreshGuidance();
            status.text = "已回到水路起点。";
        }

        void Hint()
        {
            if (busy || overview || Room.Dead || active < 0) return;
            string route = Puzzle.Solve(Room.Level, Room.State);
            if (string.IsNullOrEmpty(route))
            {
                status.text = "这条水路走不通了。按 Z 回退。";
                return;
            }
            string[] keys = { "↑", "→", "↓", "←", "E 顺时针转", "Q 逆时针转" };
            status.text = "下一步可以按 " + keys[route[0] - '0'];
        }

        public void DebugTravelTo(int level) => WaterFx.GoToLevel(level);

        const int LakeLeft = -14, LakeTop = 21, LakeWidth = 76, LakeHeight = 58;
        static readonly Vector2[] BasinCenters =
        {
            new Vector2(0, 0), new Vector2(16, 8), new Vector2(34, 3),
            new Vector2(29, -17), new Vector2(8, -21)
        };
        static readonly Vector2Int ExpeditionStart = new Vector2Int(10, -3);
        static readonly Vector2Int[] ApproachStarts =
        {
            new Vector2Int(6, 0), new Vector2Int(11, 5), new Vector2Int(28, 3),
            new Vector2Int(26, -21), new Vector2Int(3, -20)
        };
        static readonly Vector2Int[] ApproachMouths =
        {
            new Vector2Int(3, 0), new Vector2Int(11, 8), new Vector2Int(30, 1),
            new Vector2Int(29, -21), new Vector2Int(3, -23)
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
        };
        static int MapIndex(Vector2Int at) => (LakeTop - at.y) * LakeWidth + at.x - LakeLeft;

        static bool IsCompletedPalaceReturn(int returned, int completed, int cleared) =>
            returned >= 0 && returned < Campaign.VisibleLevels && returned == completed &&
            (returned + 1) % Campaign.LevelsPerChapter == 0 && cleared >= returned + 1;

        static Vector2Int PalaceSite(int chapter)
        {
            Level room = BasinBoards[chapter];
            Vector2 center = BasinCenters[chapter];
            return new Vector2Int((int)center.x - room.Width / 2 + room.Exit % room.Width,
                (int)center.y + room.Height / 2 - room.Exit / room.Width);
        }

        static void FloodRuins(char[] cells, int chapter)
        {
            Vector2Int gate = PalaceSite(chapter);
            switch (chapter)
            {
                case 0: CutSpring(cells, (gate.x, gate.y), (gate.x, 0), (6, 0)); break;
                case 1: CutSpring(cells, (gate.x, gate.y), (11, gate.y), (11, 2), (16, 2)); break;
                case 2: CutSpring(cells, (gate.x, gate.y), (gate.x, 6), (28, 6), (28, 3)); break;
                case 3: CutSpring(cells, (gate.x, gate.y), (gate.x, -22), (23, -22), (23, -11), (29, -11)); break;
                case 4: CutSpring(cells, (gate.x, gate.y), (gate.x, -15), (8, -15)); break;
            }
        }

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
            CutSpring(cells, (6, -3), (2, -3), (2, -7), (-5, -7), (-5, -13), (2, -13), (2, -10), (8, -10));
            CutSpring(cells, (-5, -10), (-9, -10), (-9, -5), (-7, -5));
            CutSpring(cells, (12, 1), (9, 1), (9, 10), (4, 10), (4, 14), (19, 14), (19, 12), (24, 12), (24, 3), (25, 3));
            CutSpring(cells, (9, 7), (6, 7), (6, 10));
            CutSpring(cells, (35, -8), (39, -8), (39, -4), (46, -4), (46, 1), (52, 1), (52, -11), (47, -11), (47, -14), (39, -14));
            CutSpring(cells, (48, 1), (48, 5), (53, 5), (53, 3));
            CutSpring(cells, (8, -15), (12, -15), (12, -17), (17, -17), (17, -25), (22, -25), (22, -8), (25, -8));
            CutSpring(cells, (17, -23), (13, -23), (13, -28), (18, -28));
            cells[MapIndex(new Vector2Int(10, -13))] = 'G';
            cells[MapIndex(new Vector2Int(34, -7))] = 'G';
            cells[MapIndex(new Vector2Int(22, -4))] = 'G';
            int openedRuins = chapter < 0 ? BasinBoards.Length : chapter;
            for (int i = 0; i < openedRuins; i++) FloodRuins(cells, i);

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
                }
            }
            var rows = new string[LakeHeight];
            for (int y = 0; y < LakeHeight; y++) rows[y] = new string(cells, y * LakeWidth, LakeWidth);
            string hint = chapter >= 0 ? BasinBoards[chapter].Hint : "五座宫殿已通关。";
            return new Level("潮汐洞穴", hint, rows);
        }

        static Position MapStart(Level level, Vector2Int at)
        {
            Position settled = Puzzle.Begin(level);
            int start = MapIndex(at);
            return new Position(settled.Water, Array.IndexOf(settled.Water, start), settled.Boxes, settled.Turn,
                settled.Gate, settled.Pearl);
        }

    }
}
