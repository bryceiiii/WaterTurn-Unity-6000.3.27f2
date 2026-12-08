using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WaterTurn;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// 按 <see cref="Campaign.Tutorials"/> 生成/原地重建并校验开局教程场景（Tutorial / Tutorial_02..04）。
    /// 已存在的场景采用原地打开更新，保留场景 GUID、摄像机与 HUD 配置。
    /// </summary>
    public static class TutorialSceneBuilder
    {
        const string Atlas = "Assets/Resources/PunyDungeon/punyworld-dungeon-tileset.png";
        const string FramePath = "Assets/Resources/Art/Ground/sensor_gate_frame.png";
        const string TimedButtonPath = "Assets/Resources/Art/Ground/timed_sensor_button.png";
        const long PortalSpriteId = 2886974934954737696L;
        const float PortalScale = .86f;

        [MenuItem("WaterTurn/Build Tutorial Scenes (1-4)", false, 2)]
        public static void BuildAndVerifyAll()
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
            var grate = Load("Assets/Prefabs/Board/Obstacle_Grate.prefab");
            var gate = Load("Assets/Prefabs/Board/Mechanism_Gate.prefab");
            var exit = Load("Assets/Prefabs/Board/Prop_Exit.prefab");

            Dictionary<long, Sprite> atlasSprites = NewLevelArtPass.LoadSprites();
            var namedAtlas = atlasSprites.Values.ToDictionary(s => s.name);
            Sprite gateSprite = namedAtlas.TryGetValue("T17_17", out var gs) ? gs : null;
            Sprite grateSprite = namedAtlas.TryGetValue("T19_7", out var grs) ? grs : null;
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            Sprite timedButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TimedButtonPath);
            Sprite portalSprite = atlasSprites.TryGetValue(PortalSpriteId, out var ps) ? ps : null;
            Sprite exitSprite = Resources.Load<Sprite>("Art/Exit/exit_1");

            var generatedPaths = new List<string>();
            for (int step = 0; step < Campaign.Tutorials.Length; step++)
            {
                Level level = Campaign.Tutorials[step];
                Position begin = Puzzle.Begin(level);
                if (begin == null)
                    throw new InvalidOperationException($"教程 {step + 1} 「{level.Name}」盘面起点无效。");

                int levelIndex = GameSession.TutorialLevelIndexAt(step);
                float cell = Mathf.Min(100f,
                    510f / Mathf.Sqrt(level.Width * level.Width + level.Height * level.Height));
                Vector2 Point(int p) => new Vector2(
                    (p % level.Width - (level.Width - 1) * .5f) * cell,
                    ((level.Height - 1) * .5f - p / level.Width) * cell);

                string scenePath = "Assets/Scenes/" + GameSession.TutorialSceneName(step) + ".unity";
                UnityEngine.SceneManagement.Scene scene;
                LevelDefinition definition;
                LevelManager manager;
                LevelBoard board;
                RectTransform room;

                if (File.Exists(scenePath))
                {
                    scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                    definition = UnityEngine.Object.FindFirstObjectByType<LevelDefinition>();
                    manager = UnityEngine.Object.FindFirstObjectByType<LevelManager>();
                    var hudView = UnityEngine.Object.FindFirstObjectByType<GameHud>();
                    board = UnityEngine.Object.FindFirstObjectByType<LevelBoard>();
                    if (definition == null || manager == null || hudView == null || board == null)
                        throw new InvalidOperationException($"场景 {scenePath} 缺少必需组件，无法原地重建。");

                    room = board.room != null ? board.room : (RectTransform)board.transform;
                    for (int i = room.childCount - 1; i >= 0; i--)
                        UnityEngine.Object.DestroyImmediate(room.GetChild(i).gameObject);

                    board.player = null;
                    board.crate = null;
                    board.crates = Array.Empty<RectTransform>();
                    board.gate = null;
                    board.gateFrame = null;
                    board.sensor = null;
                    board.timedSensorButton = null;
                    board.pearl = null;
                    board.portals = Array.Empty<Image>();
                    board.membranes = Array.Empty<Image>();
                    board.water = Array.Empty<RectTransform>();
                    board.foam = Array.Empty<RectTransform>();
                }
                else
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    UnityEngine.Object.Instantiate(camera);
                    UnityEngine.Object.Instantiate(events);

                    var root = new GameObject("GameRoot");
                    definition = root.AddComponent<LevelDefinition>();
                    manager = root.AddComponent<LevelManager>();
                    manager.game = root.AddComponent<WaterGame>();

                    var hudGo = (GameObject)PrefabUtility.InstantiatePrefab(hud, root.transform);
                    hudGo.name = "GameCanvas";
                    var hudView = hudGo.GetComponent<GameHud>();

                    room = NewUI("Room", hudView.boardArea);
                    room.anchoredPosition = Vector2.zero;
                    room.sizeDelta = Vector2.zero;
                    board = room.gameObject.AddComponent<LevelBoard>();
                }

                definition.levelIndex = levelIndex;
                definition.levelName = level.Name;
                definition.hint = level.Hint;
                definition.rows = Enumerable.Range(0, level.Height)
                    .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();
                manager.levelIndex = levelIndex;
                board.room = room;
                board.cell = cell;

                RectTransform gateView = null, exitView = null;
                for (int p = 0; p < level.Tiles.Length; p++)
                {
                    char tile = level.Tiles[p];
                    if (tile == '#')
                        Instance(wall, room, Point(p), new Vector2(cell + 1f, cell + 1f), "Wall " + p);
                    else
                        Instance(floor, room, Point(p), new Vector2(cell + 1f, cell + 1f), "Floor " + p);

                    if (tile == 'E')
                        exitView = Instance(exit, room, Point(p), new Vector2(cell, cell), "Exit");
                    else if (tile == 'D')
                        gateView = Instance(gate, room, Point(p), new Vector2(cell - 12f, cell - 12f), "Gate");
                    else if (tile == 'G')
                        Instance(grate, room, Point(p), new Vector2(cell * .92f, cell * .92f), "Grate " + p);
                }

                if (exitView != null && exitSprite != null)
                {
                    var exitImg = exitView.GetComponent<Image>();
                    exitImg.sprite = exitSprite;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(exitImg);
                }

                Image timedButtonView = null;
                if (level.Latch >= 0 && timedButtonSprite != null)
                {
                    timedButtonView = CreateUiSprite("Timed Sensor Button", room, Point(level.Latch),
                        Vector2.one * (cell * .85f), timedButtonSprite, new Color32(255, 188, 112, 255));
                }

                var portalImages = new List<Image>();
                if (level.HasPortal && portalSprite != null)
                {
                    var portalCells = new List<int>();
                    for (int p = 0; p < level.Portal.Length; p++)
                        if (level.Portal[p] >= 0) portalCells.Add(p);
                    portalCells.Sort();
                    for (int i = 0; i < portalCells.Count; i++)
                    {
                        var img = CreateUiSprite("Portal " + (i + 1), room, Point(portalCells[i]),
                            Vector2.one * (cell * PortalScale), portalSprite, Color.white);
                        portalImages.Add(img);
                    }
                }

                var waters = new RectTransform[begin.Water.Length];
                var foams = new RectTransform[begin.Water.Length];
                float foamSize = (cell + 2f) * 1.5f;
                for (int i = 0; i < begin.Water.Length; i++)
                {
                    foams[i] = Instance(foam, room, Point(begin.Water[i]),
                        new Vector2(foamSize, foamSize), "Foam " + i);
                    waters[i] = Instance(water, room, Point(begin.Water[i]),
                        new Vector2(cell + 2f, cell + 2f), "Water " + i);
                }

                var crates = new RectTransform[begin.Boxes.Length];
                for (int i = 0; i < begin.Boxes.Length; i++)
                    crates[i] = Instance(crate, room, Point(begin.Boxes[i]),
                        new Vector2(cell * .84f, cell * .84f),
                        begin.Boxes.Length == 1 ? "Crate" : "Crate " + i);

                var playerView = Instance(player, room, Point(begin.Fish),
                    new Vector2(cell * .68f, cell * .68f), "Player");

                board.player = playerView;
                board.crate = crates.Length > 0 ? crates[0] : null;
                board.crates = crates;
                board.gate = gateView != null ? gateView.GetComponent<Image>() : null;
                board.timedSensorButton = timedButtonView;
                board.portals = portalImages.ToArray();
                board.water = waters;
                board.foam = foams;

                NewLevelArtPass.Apply(level, board, atlasSprites, out _, out _);

                if (board.gate != null && gateSprite != null && frameSprite != null)
                {
                    // Tutorial 3 & 5 use Spike prefabs (none) + Gate D; grateSprite is unused here.
                    Chapter03MechanismSkin.Apply(board, level, gateSprite, grateSprite, frameSprite,
                        out _, out _, out _);
                }

                EditorUtility.SetDirty(definition);
                EditorUtility.SetDirty(board);
                EditorUtility.SetDirty(manager);

                EditorSceneManager.SaveScene(scene, scenePath);
                generatedPaths.Add(scenePath);
                Debug.Log($"WaterTurn: 重建教程场景 {scenePath}  「{level.Name}」  {level.Width}×{level.Height}  " +
                          $"水 {begin.Water.Length}  箱 {begin.Boxes.Length}  cell {cell:0.#}");
            }

            RegisterBuildSettings(generatedPaths);
            DeleteStaleTutorialScenes(generatedPaths);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            const string hub = "Assets/Scenes/WaterTurnHub.unity";
            if (File.Exists(hub))
                EditorSceneManager.OpenScene(hub, OpenSceneMode.Single);

            VerifyAll();
        }

        [MenuItem("WaterTurn/Verify All Tutorial Boards", false, 3)]
        public static void VerifyAll()
        {
            for (int step = 0; step < Campaign.Tutorials.Length; step++)
            {
                Level level = Campaign.Tutorials[step];
                Position begin = Puzzle.Begin(level);
                if (begin == null)
                    throw new InvalidOperationException($"教程 {step + 1} 「{level.Name}」起点即死。");

                string route = Puzzle.Solve(level, begin);
                if (string.IsNullOrEmpty(route))
                    throw new InvalidOperationException($"教程 {step + 1} 「{level.Name}」无解。");

                int turns = route.Count(c => c == '4' || c == '5');
                int steps = route.Length - turns;
                string pretty = string.Join(" ", route.Select(c => "↑→↓←EQ"[c - '0'].ToString()));
                Debug.Log($"教程 {step + 1:00}/{Campaign.Tutorials.Length:00} 「{level.Name}」  " +
                          $"{turns} 转 / {steps} 步  总 {route.Length} 步   路线: {pretty}");
            }
        }

        static void RegisterBuildSettings(IEnumerable<string> tutorialPaths)
        {
            var activeTutorials = new HashSet<string>(tutorialPaths);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s =>
                s.path.StartsWith("Assets/Scenes/Tutorial_", StringComparison.Ordinal) &&
                s.path.EndsWith(".unity", StringComparison.Ordinal) &&
                !activeTutorials.Contains(s.path));
            foreach (string path in tutorialPaths)
            {
                int idx = scenes.FindIndex(s => s.path == path);
                if (idx >= 0)
                    scenes[idx] = new EditorBuildSettingsScene(path, true);
                else
                    scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void DeleteStaleTutorialScenes(IEnumerable<string> activePaths)
        {
            var active = new HashSet<string>(activePaths);
            if (!Directory.Exists("Assets/Scenes")) return;
            foreach (string full in Directory.GetFiles("Assets/Scenes", "Tutorial_*.unity"))
            {
                string assetPath = full.Replace('\\', '/');
                if (active.Contains(assetPath)) continue;
                if (AssetDatabase.DeleteAsset(assetPath))
                    Debug.Log($"WaterTurn: 已清理多余教程场景 {assetPath}");
            }
        }

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new FileNotFoundException("缺少预制体: " + path);
            return asset;
        }

        static RectTransform NewUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = go.GetComponent<RectTransform>();
            if (parent != null) rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            return rect;
        }

        static RectTransform Instance(GameObject prefab, Transform parent, Vector2 position,
            Vector2 size, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static Image CreateUiSprite(string name, Transform parent, Vector2 position, Vector2 size,
            Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }
    }
}
