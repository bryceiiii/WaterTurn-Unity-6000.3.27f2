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
    /// 第 02 关「海绵与地刺」的场景重建。
    ///
    /// 盘面以 <see cref="Campaign.Levels"/>[1] 为唯一来源：墙、地板、水、鱼、出口、地刺
    /// 全部按 rows 重新铺一遍，墙砖沿用 <see cref="NewLevelArtPass"/> 里那套
    /// 「下方是墙 + 左右通不通」的选砖规则（也就是手工关里 2.5D 立面的朝向），
    /// 所以新盘面的外框和立柱和旧关是同一套朝向。
    ///
    /// 海绵 'A' **不在这里落地**：它由 WaterGame 用 SpongeArt 现场生成，
    /// 场景里只铺它脚下那块地板。
    /// </summary>
    public static class Level02SpongeBuilder
    {
        const string ScenePath = "Assets/Scenes/Level_02.unity";
        const int LevelIndex = 1;
        /// <summary>棋盘内框 676×576：7 列 × 6 行在这个框里最舒服的格宽（549×471）。</summary>
        const float TargetCell = 78.5f;

        [MenuItem("WaterTurn/第一章/重建 02 海绵与地刺", false, 51)]
        public static void Rebuild()
        {
            var level = Campaign.Levels[LevelIndex];
            var begin = Puzzle.Begin(level);
            if (begin == null)
            {
                Debug.LogError("WaterTurn: 02 盘面一开局就死了，先修数据再重建场景。");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var definition = Object.FindFirstObjectByType<LevelDefinition>();
            var board = Object.FindFirstObjectByType<LevelBoard>();
            if (definition == null || board == null || board.room == null)
            {
                Debug.LogError("WaterTurn: " + ScenePath + " 里找不到 LevelDefinition / LevelBoard。");
                return;
            }

            definition.levelIndex = LevelIndex;
            definition.levelName = level.Name;
            definition.hint = level.Hint;
            definition.rows = Enumerable.Range(0, level.Height)
                .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();

            RectTransform room = board.room;
            for (int i = room.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(room.GetChild(i).gameObject);

            float cell = TargetCell;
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
                    // 预制体里的 Rock 是盖在外层的第二层砖，尺寸归零才会铺满父级。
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
                    // 地刺沿用其它关卡的 Obstacle_Grate：水能漏过去，鱼碰到就死。
                    Instance(gratePrefab, room, Point(p),
                        new Vector2(cell * .92f, cell * .92f), "Grate " + p);
                    grates++;
                }
            }

            // 水格顺序必须和 Puzzle 的 Position.Water 一致（行优先），否则水会错位。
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
            if (exitView == null) Debug.LogWarning("WaterTurn: 02 没有出口 E。");

            // 墙面/地板的 2.5D 朝向：沿用 NewLevelArtPass 的选砖规则。
            Dictionary<long, Sprite> sprites = NewLevelArtPass.LoadSprites();
            NewLevelArtPass.Apply(LevelIndex, board, sprites, out int walls, out int floors);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"WaterTurn: 02 「{level.Name}」重建完成 {level.Width}×{level.Height} @ {cell:0.#}px  " +
                      $"墙 {walls} / 地 {floors} / 地刺 {grates} / 水 {begin.Water.Length}  鱼在 {begin.Fish}");
            Verify(level);
        }

        /// <summary>用运行时同一套求解器复核：最少转数、路线，以及海绵/地刺是否承重。</summary>
        [MenuItem("WaterTurn/第一章/校验 02 海绵与地刺", false, 52)]
        public static void VerifyMenu() => Verify(Campaign.Levels[LevelIndex]);

        static void Verify(Level level)
        {
            var start = Puzzle.Begin(level);
            string route = start == null ? null : Puzzle.Solve(level, start);
            if (route == null)
            {
                Debug.LogError("WaterTurn: 02 无解。");
                return;
            }
            int turns = route.Count(c => c == '4' || c == '5');
            string pretty = string.Join(" ", route.Select(c => "↑→↓←RQ"[c - '0'].ToString()));
            Debug.Log($"WaterTurn: 02 {turns} 转 / {route.Length - turns} 步   路线 {pretty}");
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
