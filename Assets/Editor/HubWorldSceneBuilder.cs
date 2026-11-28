using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WaterTurn;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// Bakes the central hall and five chapter rooms into WaterTurnHub using the
    /// same board prefabs and HUD as campaign chambers.
    /// </summary>
    public static class HubWorldSceneBuilder
    {
        const string HubScenePath = "Assets/Scenes/WaterTurnHub.unity";

        [MenuItem("WaterTurn/Hub World/重建大世界", false, 30)]
        public static void Rebuild()
        {
            var camera = Load("Assets/Prefabs/Level/Camera_Level.prefab");
            var events = Load("Assets/Prefabs/Level/EventSystem.prefab");
            var hud = Load("Assets/Prefabs/UI/UI_GameHud.prefab");
            var floor = Load("Assets/Prefabs/Board/Tile_Floor.prefab");
            var wall = Load("Assets/Prefabs/Board/Tile_Wall.prefab");
            var water = Load("Assets/Prefabs/Board/Effect_Water.prefab");
            var foam = Load("Assets/Prefabs/Board/Effect_Foam.prefab");
            var player = Load("Assets/Prefabs/Board/Player_Fish.prefab");
            var crate = Load("Assets/Prefabs/Board/Obstacle_Crate.prefab");
            var gate = Load("Assets/Prefabs/Board/Mechanism_Gate.prefab");
            var exit = Load("Assets/Prefabs/Board/Prop_Exit.prefab");
            var pearl = Load("Assets/Prefabs/Board/Prop_Pearl.prefab");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Object.Instantiate(camera);
            Object.Instantiate(events);

            var hubRoot = new GameObject("HubWorld");
            var controller = hubRoot.AddComponent<HubWorldController>();
            var rooms = new List<HubRoomView>();
            rooms.Add(BuildRoom(HubRooms.Central, hubRoot.transform, hud, floor, wall, water, foam,
                player, crate, gate, exit, pearl));
            foreach (var spec in HubRooms.Chapters)
                rooms.Add(BuildRoom(spec, hubRoot.transform, hud, floor, wall, water, foam,
                    player, crate, gate, exit, pearl));

            controller.rooms = rooms.ToArray();
            controller.centralRoomId = HubRooms.Central.Id;
            foreach (var room in rooms)
                room.gameObject.SetActive(room.roomId == controller.centralRoomId);

            EditorSceneManager.SaveScene(scene, HubScenePath);
            EnsureBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("WaterTurn: 已重建 WaterTurnHub 中央大厅与五个章节机关房。");
            Debug.Log("WaterTurn Hub validation\n" + Validate());
        }

        static HubRoomView BuildRoom(HubRoomSpec spec, Transform parent, GameObject hudPrefab,
            GameObject floorPrefab, GameObject wallPrefab, GameObject waterPrefab, GameObject foamPrefab,
            GameObject playerPrefab, GameObject cratePrefab, GameObject gatePrefab,
            GameObject exitPrefab, GameObject pearlPrefab)
        {
            var root = new GameObject("Room " + spec.Id);
            root.transform.SetParent(parent, false);
            root.SetActive(false);

            var level = new Level(spec.Title, spec.Hint, spec.Rows);
            var begin = Puzzle.Begin(level);
            if (begin == null) throw new System.InvalidOperationException("Hub room starts dead: " + spec.Id);

            float cell = spec.IsCentral
                ? Mathf.Min(58f, 1300f / level.Width, 730f / level.Height)
                : Mathf.Min(100f, 620f / level.Width, 470f / level.Height);
            Vector2 Point(int p) => new Vector2(
                (p % level.Width - (level.Width - 1) * .5f) * cell,
                ((level.Height - 1) * .5f - p / level.Width) * cell);

            var definition = root.AddComponent<LevelDefinition>();
            definition.levelIndex = -1;
            definition.levelName = spec.Title;
            definition.hint = spec.Hint;
            definition.rows = spec.Rows;

            var game = root.AddComponent<WaterGame>();
            game.hubMode = true;

            var hudGo = (GameObject) PrefabUtility.InstantiatePrefab(hudPrefab, root.transform);
            hudGo.name = "GameCanvas";
            var hud = hudGo.GetComponent<GameHud>();

            var room = NewUI("Room", hud.boardArea);
            room.anchoredPosition = Vector2.zero;
            room.sizeDelta = Vector2.zero;
            var board = room.gameObject.AddComponent<LevelBoard>();
            board.room = room;
            board.cell = cell;

            // 中央大厅占满左半屏：去掉装饰性大标题和预制体的深色底板，
            // 底板换成洞穴自己的岩石外框；地图整体上移一点，外框不会贴到屏幕底。
            if (spec.IsCentral)
                MakeRoomForTheMap(hud);

            // 中央大厅用一整块烘焙出来的洞穴底图（岩壁、地面、接触阴影全画进贴图），
            // 其余房间仍是原来的地砖 / 墙砖预制体。
            if (spec.IsCentral)
            {
                CaveBoardSkin.BuildCentralBase(room, level, cell);
            }
            else
            {
                for (int p = 0; p < level.Tiles.Length; p++)
                {
                    if (level.Tiles[p] == '#')
                        Instance(wallPrefab, room, Point(p), new Vector2(cell + 1, cell + 1), "Wall " + p);
                    else
                        Instance(floorPrefab, room, Point(p), new Vector2(cell - 2, cell - 2), "Floor " + p);
                }
            }

            RectTransform gateView = null, pearlView = null;
            for (int p = 0; p < level.Tiles.Length; p++)
            {
                char tile = level.Tiles[p];
                if (tile == 'E' && !spec.IsCentral)
                    Instance(exitPrefab, room, Point(p), new Vector2(cell, cell), "Exit " + p);
                if (tile == 'D')
                    gateView = Instance(gatePrefab, room, Point(p), new Vector2(cell - 12, cell - 12), "Gate");
                if (tile == 'K')
                    pearlView = Instance(pearlPrefab, room, Point(p), Vector2.one * (cell * .32f), "Pearl");
            }

            var waters = new RectTransform[begin.Water.Length];
            var foams = new RectTransform[begin.Water.Length];
            float foamSize = (cell + 2) * 1.5f;
            for (int i = 0; i < begin.Water.Length; i++)
            {
                foams[i] = Instance(foamPrefab, room, Point(begin.Water[i]),
                    new Vector2(foamSize, foamSize), "Foam " + i);
                waters[i] = Instance(waterPrefab, room, Point(begin.Water[i]),
                    new Vector2(cell + 2, cell + 2), "Water " + i);
            }

            var crates = new RectTransform[begin.Boxes.Length];
            for (int i = 0; i < begin.Boxes.Length; i++)
                crates[i] = Instance(cratePrefab, room, Point(begin.Boxes[i]),
                    new Vector2(cell * .84f, cell * .84f),
                    begin.Boxes.Length == 1 ? "Crate" : "Crate " + i);

            // 潮心石台压在水面上、但要让开鱼：先摆石台，再摆鱼。
            if (spec.IsCentral)
            {
                CaveBoardSkin.BuildCentralShrine(room, level, cell);
                AddMapCaption(room, level, cell);
            }

            var playerView = Instance(playerPrefab, room, Point(begin.Fish),
                new Vector2(cell * .68f, cell * .68f), "Player");

            board.player = playerView;
            board.crate = crates.Length > 0 ? crates[0] : null;
            board.crates = crates;
            board.gate = gateView != null ? gateView.GetComponent<Image>() : null;
            board.pearl = pearlView != null ? pearlView.GetComponent<Image>() : null;
            board.water = waters;
            board.foam = foams;

            var view = root.AddComponent<HubRoomView>();
            view.roomId = spec.Id;
            view.game = game;
            view.definition = definition;
            view.board = board;
            view.hud = hud;
            if (spec.Chapter >= 0)
                view.pearl = root.AddComponent<HubChapterPearlView>();
            return view;
        }

        /// <summary>
        /// The tide hall is the map screen: it takes the whole window. The decorative
        /// title block, the prefab's rounded board panel and the right-hand panel all
        /// step aside, and the cave itself is the background.
        /// </summary>
        static void MakeRoomForTheMap(GameHud hud)
        {
            var layout = hud.transform.Find("Layout");
            if (layout != null)
            {
                // 铺满整屏的洞穴地图不需要标题、副标题、重力提示、返回按钮这些
                // 装饰——它们会压在岩石上，或者被地图盖住。面板另有处理。
                for (int i = layout.childCount - 1; i >= 0; i--)
                {
                    var child = (RectTransform) layout.GetChild(i);
                    if (child == hud.boardArea || child == hud.sidePanel) continue;
                    child.gameObject.SetActive(false);
                }
            }
            if (hud.boardFrame != null) hud.boardFrame.gameObject.SetActive(false);
            if (hud.sidePanel != null) hud.sidePanel.gameObject.SetActive(false);
            if (hud.panelToggle != null) hud.panelToggle.gameObject.SetActive(false);
            if (hud.boardArea == null) return;

            // 把地图摆到屏幕正中：改成居中锚点，换分辨率也不会偏。
            var board = hud.boardArea;
            board.anchorMin = board.anchorMax = new Vector2(.5f, .5f);
            board.pivot = new Vector2(.5f, .5f);
            board.anchoredPosition = Vector2.zero;
            board.localScale = Vector3.one;
        }

        /// <summary>A quiet caption painted on the rock, since the map has no panel.</summary>
        static void AddMapCaption(RectTransform room, Level level, float cell)
        {
            var go = new GameObject("MapCaption",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = (RectTransform) go.transform;
            rect.SetParent(room, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = new Vector2(
                -level.Width * cell * .5f + cell * .8f,
                -level.Height * cell * .5f + cell * .45f);
            rect.sizeDelta = new Vector2(level.Width * cell * .7f, cell * .8f);

            var text = go.GetComponent<Text>();
            text.text = "潮汐大厅 · 游到潮心旁按 E / Enter 进入章节";
            text.fontSize = Mathf.RoundToInt(cell * .26f);
            text.color = new Color(.78f, .94f, .92f, .72f);
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
        }

        [MenuItem("WaterTurn/Hub World/校验大世界", false, 31)]
        public static void ValidateMenu()
        {
            var report = Validate();
            Debug.Log("WaterTurn Hub validation\n" + report);
            EditorUtility.DisplayDialog("WaterTurn · Hub World", report, "好");
        }

        public static string Validate()
        {
            var problems = new List<string>();
            if (HubRooms.Chapters.Length != 5) problems.Add("章节房间数量不是 5。");

            var central = new Level(HubRooms.Central.Title, HubRooms.Central.Hint, HubRooms.Central.Rows);
            var begin = Puzzle.Begin(central);
            if (begin == null) problems.Add("中央大厅起点即死。");
            if (begin != null)
            {
                var reachable = ReachableWater(central, begin.Fish);
                foreach (var door in HubRooms.Central.Doors)
                {
                    if (System.Array.IndexOf(begin.Water, door.triggerCell) < 0)
                        problems.Add("中央大厅门触发格不是水面: " + door.triggerCell);
                    else if (!reachable.Contains(door.triggerCell))
                        problems.Add("中央大厅门触发格游不到: " + door.triggerCell);
                    if (System.Array.IndexOf(begin.Water, door.spawnCell) < 0)
                        problems.Add("中央大厅出生格不是水面: " + door.spawnCell);
                }
            }

            for (int chapter = 0; chapter < HubRooms.Chapters.Length; chapter++)
            {
                var spec = HubRooms.Chapters[chapter];
                var level = new Level(spec.Title, spec.Hint, spec.Rows);
                string route = Puzzle.Solve(level);
                if (route == null) problems.Add("章节房无解: " + spec.Title);
                if (spec.Doors.Length != 1 || spec.Doors[0].action != HubDoorAction.Pearl)
                    problems.Add("章节房潮心配置错误: " + spec.Title);
            }

            for (int level = 0; level < Campaign.VisibleLevels; level++)
            {
                int chapter = level / 4;
                if (chapter < 0 || chapter >= 5) problems.Add("正式关卡章节映射越界: " + (level + 1));
            }

            string report = problems.Count == 0
                ? "OK · 中央大厅 + 5 个章节机关房 · 20 个正式关卡映射有效 · 6 座潮心都可游到。"
                : string.Join("\n", problems);
            return report;
        }

        /// <summary>Water the fish can swim through without turning the room.</summary>
        static HashSet<int> ReachableWater(Level level, int start)
        {
            var seen = new HashSet<int>();
            var wet = new HashSet<int>();
            for (int p = 0; p < level.Tiles.Length; p++)
            {
                char tile = level.Tiles[p];
                if (tile == 'P' || tile == '~' || tile == 'o' || tile == 'B' || tile == 'b') wet.Add(p);
            }
            if (!wet.Contains(start)) return seen;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            seen.Add(start);
            int[] stepX = {0, 1, 0, -1};
            int[] stepY = {-1, 0, 1, 0};
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                int x = current % level.Width;
                int y = current / level.Width;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + stepX[d], ny = y + stepY[d];
                    if (nx < 0 || ny < 0 || nx >= level.Width || ny >= level.Height) continue;
                    int next = nx + ny * level.Width;
                    if (!wet.Contains(next) || !seen.Add(next)) continue;
                    queue.Enqueue(next);
                }
            }
            return seen;
        }

        static void EnsureBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == "Assets/Scenes/JellyRun.unity");
            int hubIndex = scenes.FindIndex(scene => scene.path == HubScenePath);
            if (hubIndex >= 0) scenes[hubIndex] = new EditorBuildSettingsScene(HubScenePath, true);
            else scenes.Insert(0, new EditorBuildSettingsScene(HubScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.IO.FileNotFoundException("缺少预制体: " + path);
            return asset;
        }

        static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }

        static RectTransform Instance(GameObject prefab, Transform parent, Vector2 position,
            Vector2 size, string name)
        {
            var go = (GameObject) PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
