using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WaterTurn;
using Debug = UnityEngine.Debug;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// 第 26 关隐藏关「叠锁回声」（0 基索引 25）的原地重建与全机制消融校验。
    /// 原地打开已有 Level_26.unity，保留场景 GUID、.meta、Camera 与 HUD 预制体引用，
    /// 重建 Room 棋盘（墙/地/出口/石闸/地刺/时效按钮/水/泡沫/双木箱/鱼）并套用 PunyDungeon 2.5D 美术。
    /// </summary>
    public static class HiddenLevelSceneBuilder
    {
        const int HiddenIndex = 25;
        const string FramePath = "Assets/Resources/Art/Ground/sensor_gate_frame.png";
        const string TimedButtonPath = "Assets/Resources/Art/Ground/timed_sensor_button.png";

        [MenuItem("WaterTurn/隐藏关/原地重建并校验 Level_26", false, 51)]
        public static void RebuildAndVerify()
        {
            RebuildInPlace();
            VerifyAndAblate();
        }

        [MenuItem("WaterTurn/隐藏关/校验 Level_26 与消融回归", false, 52)]
        public static void VerifyAndAblate()
        {
            Level level = Campaign.Levels[HiddenIndex];
            Position begin = Puzzle.Begin(level);
            if (begin == null)
                throw new InvalidOperationException("Level_26 起点即死！");

            var sw = Stopwatch.StartNew();
            string route = Puzzle.Solve(level, begin);
            sw.Stop();
            if (route == null)
                throw new InvalidOperationException("Level_26 无解！");

            int turns = route.Count(c => c == '4' || c == '5');
            int swims = route.Length - turns;
            string pretty = string.Join(" ", route.Select(c => "↑→↓←RQ"[c - '0'].ToString()));
            Debug.Log($"[HiddenLevelVerify] 26 「{level.Name}」 {level.Width}x{level.Height} | " +
                      $"par={route.Length} ({turns}转/{swims}游) | C# BFS={sw.ElapsedMilliseconds}ms | 路线: {pretty}");

            string[] baseRows = Enumerable.Range(0, level.Height)
                .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();

            string CheckMutation(string label, Func<char[][], string[]> mutate)
            {
                char[][] grid = baseRows.Select(r => r.ToCharArray()).ToArray();
                string[] rows = mutate(grid);
                var lv = new Level(label, "", rows);
                string sol = Puzzle.Solve(lv);
                return sol == null ? "None" : sol.Length.ToString();
            }

            var report = new List<string>
            {
                "no_box1(5,3)=" + CheckMutation("no_box1", g => { g[3][5] = '~'; return g.Select(r => new string(r)).ToArray(); }),
                "no_box2(6,5)=" + CheckMutation("no_box2", g => { g[5][6] = 'o'; return g.Select(r => new string(r)).ToArray(); }),
                "no_spring(6,3)->.=" + CheckMutation("no_o_dot", g => { g[3][6] = '.'; return g.Select(r => new string(r)).ToArray(); }),
                "no_spring(6,3)->#=" + CheckMutation("no_o_wall", g => { g[3][6] = '#'; return g.Select(r => new string(r)).ToArray(); }),
                "no_sensor=" + CheckMutation("no_s", g => { g[6][5] = '.'; return g.Select(r => new string(r)).ToArray(); }),
                "no_gate=" + CheckMutation("no_D", g => { g[2][8] = '.'; return g.Select(r => new string(r)).ToArray(); }),
                "G(3,5)->#=" + CheckMutation("no_G35", g => { g[5][3] = '#'; return g.Select(r => new string(r)).ToArray(); }),
                "all_G->#=" + CheckMutation("all_G_wall", g => g.Select(r => new string(r).Replace('G', '#')).ToArray()),
                "all_G->.=" + CheckMutation("all_G_dot", g => g.Select(r => new string(r).Replace('G', '.')).ToArray()),
                "A(2,6)->#=" + CheckMutation("no_A", g => { g[6][2] = '#'; return g.Select(r => new string(r)).ToArray(); }),
            };

            Debug.Log("[HiddenLevelVerify] 消融检验: " + string.Join(" | ", report));
        }

        public static void RebuildInPlace()
        {
            var floor = Load("Assets/Prefabs/Board/Tile_Floor.prefab");
            var wall = Load("Assets/Prefabs/Board/Tile_Wall.prefab");
            var water = Load("Assets/Prefabs/Board/Effect_Water.prefab");
            var foam = Load("Assets/Prefabs/Board/Effect_Foam.prefab");
            var player = Load("Assets/Prefabs/Board/Player_Fish.prefab");
            var crate = Load("Assets/Prefabs/Board/Obstacle_Crate.prefab");
            var gate = Load("Assets/Prefabs/Board/Mechanism_Gate.prefab");
            var exit = Load("Assets/Prefabs/Board/Prop_Exit.prefab");

            Dictionary<long, Sprite> atlasSprites = NewLevelArtPass.LoadSprites();
            var namedAtlas = atlasSprites.Values.ToDictionary(s => s.name);
            Sprite gateSprite = namedAtlas.TryGetValue("T17_17", out var gs) ? gs : null;
            Sprite grateSprite = namedAtlas.TryGetValue("T19_7", out var grs) ? grs : null;
            Sprite frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            Sprite timedButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(TimedButtonPath);
            Sprite exitSprite = Resources.Load<Sprite>("Art/Exit/exit_1");

            Level level = Campaign.Levels[HiddenIndex];
            Position begin = Puzzle.Begin(level);
            if (begin == null)
                throw new InvalidOperationException($"第 26 关「{level.Name}」起点无效。");

            const string path = "Assets/Scenes/Level_26.unity";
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

            definition.levelIndex = HiddenIndex;
            definition.levelName = level.Name;
            definition.hint = level.Hint;
            definition.rows = Enumerable.Range(0, level.Height)
                .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();

            if (manager != null)
            {
                manager.levelIndex = HiddenIndex;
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

            // Keep grates under water/crates/player for clean readability.
            int firstWaterSibling = waters.Length > 0 ? foams[0].GetSiblingIndex() : playerView.GetSiblingIndex();
            for (int i = 0; i < room.childCount; i++)
            {
                var ch = room.GetChild(i);
                if (ch.name.StartsWith("Grate ") && ch.GetSiblingIndex() > firstWaterSibling)
                    ch.SetSiblingIndex(firstWaterSibling);
            }

            EditorUtility.SetDirty(definition);
            EditorUtility.SetDirty(board);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[HiddenLevelBuilder] 原地重建 {path} 「{level.Name}」 {level.Width}x{level.Height} | " +
                      $"水 {begin.Water.Length} / 箱 {begin.Boxes.Length} / 墙 {walls} / 地 {floors} / cell {cell:0.##}");
        }

        static GameObject Load(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null) throw new FileNotFoundException("找不到预制体: " + path);
            return asset;
        }

        static RectTransform Instance(GameObject prefab, Transform parent, Vector2 position, Vector2 size, string name)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        static Image CreateUiSprite(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = tint;
            image.raycastTarget = false;
            return image;
        }
    }
}
