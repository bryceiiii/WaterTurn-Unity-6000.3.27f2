using System;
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
    /// 第一章 03–05 关（一饮而尽 / 以水垫刺 / 借绵改道）的就地场景重建与全章校验。
    /// </summary>
    public static class Chapter01SceneBuilder
    {
        static readonly int[] Targets = { 2, 3, 4 };
        static readonly Dictionary<int, int> ExpectedSteps = new Dictionary<int, int>
        {
            { 2, 7 },
            { 3, 9 },
            { 4, 22 },
        };

        [MenuItem("WaterTurn/第一章/重建 03-05 海绵地刺三关", false, 53)]
        public static void RebuildAll()
        {
            foreach (int index in Targets)
                Rebuild(index);

            AssetDatabase.SaveAssets();
            VerifyChapter1();
        }

        public static void Rebuild(int levelIndex)
        {
            var level = Campaign.Levels[levelIndex];
            var begin = Puzzle.Begin(level);
            if (begin == null)
            {
                string msg = $"WaterTurn: {(levelIndex + 1):00} 「{level.Name}」盘面一开局就死了，先修数据再重建场景。";
                Debug.LogError(msg);
                throw new InvalidOperationException(msg);
            }

            string scenePath = "Assets/Scenes/Level_" + (levelIndex + 1).ToString("00") + ".unity";
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var definition = UnityEngine.Object.FindFirstObjectByType<LevelDefinition>();
            var board = UnityEngine.Object.FindFirstObjectByType<LevelBoard>();
            var manager = UnityEngine.Object.FindFirstObjectByType<LevelManager>();
            if (definition == null || board == null || board.room == null)
            {
                string msg = "WaterTurn: " + scenePath + " 里找不到 LevelDefinition / LevelBoard。";
                Debug.LogError(msg);
                throw new InvalidOperationException(msg);
            }

            definition.levelIndex = levelIndex;
            definition.levelName = level.Name;
            definition.hint = level.Hint;
            definition.rows = Enumerable.Range(0, level.Height)
                .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();
            if (manager != null)
                manager.levelIndex = levelIndex;

            RectTransform room = board.room;
            for (int i = room.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(room.GetChild(i).gameObject);

            float cell = Mathf.Min(78.5f,
                725f / Mathf.Sqrt(level.Width * level.Width + level.Height * level.Height));
            board.cell = cell;
            Vector2 Point(int p) => new Vector2(
                (p % level.Width - (level.Width - 1) * .5f) * cell,
                ((level.Height - 1) * .5f - p / level.Width) * cell);

            var floorPrefab = Load("Assets/Prefabs/Board/Tile_Floor.prefab");
            var wallPrefab = Load("Assets/Prefabs/Board/Tile_Wall.prefab");
            var waterPrefab = Load("Assets/Prefabs/Board/Effect_Water.prefab");
            var playerPrefab = Load("Assets/Prefabs/Board/Player_Fish.prefab");
            var exitPrefab = Load("Assets/Prefabs/Board/Prop_Exit.prefab");
            var gratePrefab = Load("Assets/Prefabs/Board/Obstacle_Grate.prefab");

            RectTransform exitView = null;
            int grates = 0;
            for (int p = 0; p < level.Tiles.Length; p++)
            {
                char tile = level.Tiles[p];
                if (tile == '#')
                {
                    var wall = Instance(wallPrefab, room, Point(p),
                        new Vector2(cell + 1f, cell + 1f), "Wall " + p);
                    var rock = wall.Find("Rock") as RectTransform;
                    if (rock != null) rock.sizeDelta = Vector2.zero;
                }
                else
                {
                    Instance(floorPrefab, room, Point(p), new Vector2(cell, cell), "Floor " + p);
                }

                if (tile == 'E')
                    exitView = Instance(exitPrefab, room, Point(p), new Vector2(cell, cell), "Exit");
                else if (tile == 'G')
                {
                    Instance(gratePrefab, room, Point(p),
                        new Vector2(cell * .92f, cell * .92f), "Grate " + p);
                    grates++;
                }
            }

            var waters = new RectTransform[begin.Water.Length];
            for (int i = 0; i < begin.Water.Length; i++)
                waters[i] = Instance(waterPrefab, room, Point(begin.Water[i]),
                    new Vector2(cell + 2f, cell + 2f), "Water " + i);

            var playerView = Instance(playerPrefab, room, Point(begin.Fish),
                new Vector2(cell * .68f, cell * .68f), "Player");

            board.player = playerView;
            board.water = waters;
            board.foam = new RectTransform[0];
            board.crate = null;
            board.crates = new RectTransform[0];
            board.gate = null;
            board.gateFrame = null;
            board.sensor = null;
            board.timedSensorButton = null;
            board.pearl = null;
            board.portals = new Image[0];
            board.membranes = new Image[0];
            if (exitView == null) Debug.LogWarning($"WaterTurn: {(levelIndex + 1):00} 没有出口 E。");

            Dictionary<long, Sprite> sprites = NewLevelArtPass.LoadSprites();
            NewLevelArtPass.Apply(levelIndex, board, sprites, out int walls, out int floors);

            EditorUtility.SetDirty(definition);
            EditorUtility.SetDirty(board);
            if (manager != null) EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"WaterTurn: {(levelIndex + 1):00} 「{level.Name}」重建完成 {level.Width}×{level.Height} @ {cell:0.#}px  " +
                      $"墙 {walls} / 地 {floors} / 地刺 {grates} / 水 {begin.Water.Length}  鱼在 {begin.Fish}");
        }

        [MenuItem("WaterTurn/第一章/校验 01-05 第一章全关", false, 54)]
        public static void VerifyChapter1()
        {
            for (int index = 0; index < 5; index++)
            {
                var level = Campaign.Levels[index];
                var begin = Puzzle.Begin(level);
                if (begin == null)
                    throw new InvalidOperationException($"WaterTurn: {(index + 1):00} 「{level.Name}」开局即死");

                bool settled = begin.Water.SequenceEqual(level.Start.Water);
                string route = Puzzle.Solve(level, begin);
                if (route == null)
                    throw new InvalidOperationException($"WaterTurn: {(index + 1):00} 「{level.Name}」无解");

                int turns = route.Count(c => c == '4' || c == '5');
                int swims = route.Length - turns;
                string pretty = string.Join(" ", route.Select(c => "↑→↓←RQ"[c - '0'].ToString()));
                Debug.Log($"WaterTurn: {(index + 1):00} 「{level.Name}」 settled={settled}  {route.Length} 步 ({turns} 转 / {swims} 游)  路线 {pretty}");

                if (ExpectedSteps.TryGetValue(index, out int expected))
                {
                    if (route.Length != expected)
                        throw new InvalidOperationException(
                            $"WaterTurn: {(index + 1):00} 「{level.Name}」预期 {expected} 步，实测 {route.Length} 步");

                    string ad = FormatOpt(SolveReplaced(level, 'A', '.'));
                    string aw = FormatOpt(SolveReplaced(level, 'A', '#'));
                    string gd = FormatOpt(SolveReplaced(level, 'G', '.'));
                    string gw = FormatOpt(SolveReplaced(level, 'G', '#'));
                    Debug.Log($"WaterTurn: {(index + 1):00} 承重校验  A->.={ad}  A->#={aw}  G->.={gd}  G->#={gw}");
                }
            }
        }

        static string FormatOpt(int? value) => value.HasValue ? value.Value.ToString() : "无解";

        static int? SolveReplaced(Level level, char from, char to)
        {
            string replaced = level.Tiles.Replace(from, to);
            var rows = Enumerable.Range(0, level.Height)
                .Select(y => replaced.Substring(y * level.Width, level.Width)).ToArray();
            var mod = new Level(level.Name, level.Hint, rows);
            var begin = Puzzle.Begin(mod);
            if (begin == null) return null;
            string route = Puzzle.Solve(mod, begin);
            return route?.Length;
        }

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new System.IO.FileNotFoundException("缺少预制体: " + path);
            return asset;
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
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            return rect;
        }
    }
}
