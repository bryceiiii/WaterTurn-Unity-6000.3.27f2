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
    /// 第二章「开关」（06–10，0 基索引 5–9）的场景原地重建与盘面校验。
    /// 原地打开已有场景重建 <c>Room</c> 棋盘并完整套用 PunyDungeon 2.5D 墙砖、石闸外框、
    /// 时效按钮与出口漩涡贴图，保留场景 GUID、.meta、Camera 与 HUD 预制体引用不变。
    /// </summary>
    public static class Chapter02SceneBuilder
    {
        const string FramePath = "Assets/Resources/Art/Ground/sensor_gate_frame.png";
        const string TimedButtonPath = "Assets/Resources/Art/Ground/timed_sensor_button.png";

        static readonly int[] Chapter = { 5, 6, 7, 8, 9 };
        static readonly int[] ReworkedLevels = { 5, 6, 7 };

        [MenuItem("WaterTurn/第二章/原地重建并校验 06-08 场景")]
        public static void RebuildAndVerifyLevels6To8()
        {
            RebuildInPlace(ReworkedLevels);
            Verify(ReworkedLevels);
        }

        [MenuItem("WaterTurn/第二章/校验 06-10 盘面")]
        public static void Verify() => Verify(Chapter);

        public static void RebuildInPlace(int[] indices)
        {
            var floor = Load("Assets/Prefabs/Board/Tile_Floor.prefab");
            var wall = Load("Assets/Prefabs/Board/Tile_Wall.prefab");
            var water = Load("Assets/Prefabs/Board/Effect_Water.prefab");
            var foam = Load("Assets/Prefabs/Board/Effect_Foam.prefab");
            var player = Load("Assets/Prefabs/Board/Player_Fish.prefab");
            var grate = Load("Assets/Prefabs/Board/Obstacle_Grate.prefab");
            var gate = Load("Assets/Prefabs/Board/Mechanism_Gate.prefab");
            var exit = Load("Assets/Prefabs/Board/Prop_Exit.prefab");

            Dictionary<long, Sprite> atlasSprites = NewLevelArtPass.LoadSprites();
            var namedAtlas = atlasSprites.Values.ToDictionary(s => s.name);
            Sprite gateSprite = namedAtlas.TryGetValue("T17_17", out var gs) ? gs : null;
            Sprite grateSprite = namedAtlas.TryGetValue("T19_7", out var grs) ? grs : null;
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            Sprite timedButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TimedButtonPath);
            Sprite exitSprite = Resources.Load<Sprite>("Art/Exit/exit_1");

            foreach (int index in indices)
            {
                Level level = Campaign.Levels[index];
                Position begin = Puzzle.Begin(level);
                if (begin == null)
                    throw new InvalidOperationException($"第 {index + 1:00} 关「{level.Name}」起点无效。");

                string path = $"Assets/Scenes/Level_{index + 1:00}.unity";
                if (!File.Exists(path))
                    throw new FileNotFoundException("找不到已有场景文件: " + path);

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var roots = scene.GetRootGameObjects();
                var definition = roots.Select(r => r.GetComponentInChildren<LevelDefinition>(true))
                    .FirstOrDefault(c => c != null);
                var manager = roots.Select(r => r.GetComponentInChildren<LevelManager>(true))
                    .FirstOrDefault(c => c != null);
                var board = roots.Select(r => r.GetComponentInChildren<LevelBoard>(true))
                    .FirstOrDefault(c => c != null);

                if (definition == null || board == null || board.room == null)
                    throw new InvalidOperationException($"场景缺少 LevelDefinition 或 LevelBoard.room: {path}");

                definition.levelIndex = index;
                definition.levelName = level.Name;
                definition.hint = level.Hint;
                definition.rows = Enumerable.Range(0, level.Height)
                    .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();

                if (manager != null)
                {
                    manager.levelIndex = index;
                    EditorUtility.SetDirty(manager);
                }

                RectTransform room = board.room;
                for (int i = room.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(room.GetChild(i).gameObject);

                float cell = Mathf.Min(100f,
                    510f / Mathf.Sqrt(level.Width * level.Width + level.Height * level.Height));
                board.cell = cell;

                Vector2 Point(int p) => new Vector2(
                    (p % level.Width - (level.Width - 1) * .5f) * cell,
                    ((level.Height - 1) * .5f - p / level.Width) * cell);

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

                var playerView = Instance(player, room, Point(begin.Fish),
                    new Vector2(cell * .68f, cell * .68f), "Player");

                board.player = playerView;
                board.crate = null;
                board.crates = Array.Empty<RectTransform>();
                board.portals = Array.Empty<Image>();
                board.membranes = Array.Empty<Image>();
                board.gate = gateView != null ? gateView.GetComponent<Image>() : null;
                board.gateFrame = null;
                board.sensor = null;
                board.timedSensorButton = timedButtonView;
                board.pearl = null;
                board.water = waters;
                board.foam = foams;

                NewLevelArtPass.Apply(level, board, atlasSprites, out int walls, out int floors);

                if (board.gate != null && gateSprite != null && frameSprite != null)
                {
                    Chapter03MechanismSkin.Apply(board, level, gateSprite, grateSprite, frameSprite,
                        out _, out _, out _);
                }

                EditorUtility.SetDirty(definition);
                EditorUtility.SetDirty(board);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Debug.Log($"WaterTurn: 原地重建 {path}  「{level.Name}」  {level.Width}×{level.Height}  " +
                          $"水 {begin.Water.Length}  墙 {walls} / 地 {floors}  cell {cell:0.##}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            const string hub = "Assets/Scenes/WaterTurnHub.unity";
            if (File.Exists(hub))
                EditorSceneManager.OpenScene(hub, OpenSceneMode.Single);
        }

        public static void Verify(int[] indices)
        {
            foreach (int index in indices)
            {
                Level level = Campaign.Levels[index];
                Position begin = Puzzle.Begin(level);
                if (begin == null)
                    throw new InvalidOperationException($"第 {index + 1:00} 关「{level.Name}」起点即死。");

                string route = Puzzle.Solve(level, begin);
                if (string.IsNullOrEmpty(route))
                    throw new InvalidOperationException($"第 {index + 1:00} 关「{level.Name}」无解。");

                int turns = route.Count(c => c == '4' || c == '5');
                int steps = route.Length - turns;
                string pretty = string.Join(" ", route.Select(c => "↑→↓←RQ"[c - '0'].ToString()));
                Debug.Log($"校验 {index + 1:00} 「{level.Name}」  {turns} 转 / {steps} 步  总 {route.Length} 步   路线: {pretty}");
            }
        }

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new FileNotFoundException("缺少预制体: " + path);
            return asset;
        }

        static RectTransform Instance(GameObject prefab, Transform parent, Vector2 position,
            Vector2 size, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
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
