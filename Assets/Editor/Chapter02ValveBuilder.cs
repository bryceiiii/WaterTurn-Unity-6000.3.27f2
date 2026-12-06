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
    /// 第 2 章后半（08 阀当地板 / 09 门环水仓 / 10 蛇形立交）的场景重建。
    ///
    /// 盘面以 <see cref="Campaign.Levels"/> 为唯一来源，素材全部沿用其它手工关那一套：
    /// <c>Tile_Wall</c> / <c>Tile_Floor</c> / <c>Effect_Water</c> / <c>Player_Fish</c> /
    /// <c>Prop_Exit</c>，砖块从 <c>PunyDungeon</c> 图集里按
    /// <see cref="NewLevelArtPass"/> 的「下方是墙 + 左右通不通」规则挑——
    /// 也就是其它关卡的 2.5D 立面朝向，新关的墙角和旧关一致。
    ///
    /// 传送门不是运行时生成的：<see cref="LevelBoard.portals"/> 要在场景里挂 Image，
    /// 这里按盘面里 1/2/3/4 从左到右、从上到下的顺序补出来（门环要用到两对）。
    /// 阀门、反向按钮、感应格等机关仍然由 <see cref="WaterGame"/> 现场画白模。
    /// </summary>
    public static class Chapter02ValveBuilder
    {
        /// <summary>07 / 08 / 09 / 10 的 0 基下标。</summary>
        static readonly int[] Targets = {6, 7, 8, 9};

        /// <summary>PunyDungeon 图集里传送门那一格（和 NewLevelArtPass.BuildPortals 一致）。</summary>
        const long PortalSpriteId = 2886974934954737696L;
        const float PortalScale = .86f;

        [MenuItem("WaterTurn/第二章/重建 07-10 传送门四关", false, 61)]
        public static void RebuildAll()
        {
            foreach (int index in Targets) Rebuild(index);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            VerifyCampaign();
        }

        [MenuItem("WaterTurn/第二章/仅重建 08 关", false, 63)]
        public static void RebuildLevel08Only()
        {
            Rebuild(7);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            VerifyCampaign();
        }

        [MenuItem("WaterTurn/第三章/仅重建 13 关", false, 64)]
        public static void RebuildLevel13Only()
        {
            Rebuild(12);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            VerifyCampaign();
        }

        [MenuItem("WaterTurn/第二章/校验全部关卡可解性", false, 62)]
        public static void VerifyCampaign()
        {
            int failed = 0;
            for (int i = 0; i < Campaign.Levels.Length; i++)
            {
                var lv = Campaign.Levels[i];
                string route = Puzzle.Solve(lv);
                if (route == null)
                {
                    Debug.LogError($"WaterTurn Verify FAIL: {(i + 1):00} 「{lv.Name}」无解！");
                    failed++;
                }
                else
                {
                    int turns = route.Count(c => c == '4' || c == '5');
                    int steps = route.Length - turns;
                    Debug.Log($"WaterTurn Verify OK: {(i + 1):00} 「{lv.Name}」 par={route.Length} ({turns}转/{steps}步)");
                }
            }
            if (failed > 0)
                throw new System.InvalidOperationException($"WaterTurn Verify: {failed} 关校验失败");
        }

        public static void Rebuild(int index)
        {
            string path = "Assets/Scenes/Level_" + (index + 1).ToString("00") + ".unity";
            if (!System.IO.File.Exists(path))
            {
                Debug.LogError("WaterTurn: 场景不存在 " + path);
                return;
            }

            var level = Campaign.Levels[index];
            var begin = Puzzle.Begin(level);
            if (begin == null)
            {
                Debug.LogError($"WaterTurn: {(index + 1):00} 开局即死，先修盘面再重建。");
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var definition = Object.FindFirstObjectByType<LevelDefinition>();
            var board = Object.FindFirstObjectByType<LevelBoard>();
            if (definition == null || board == null || board.room == null)
            {
                Debug.LogError("WaterTurn: " + path + " 里找不到 LevelDefinition / LevelBoard。");
                return;
            }

            definition.levelIndex = index;
            definition.levelName = level.Name;
            definition.hint = level.Hint;
            definition.rows = Enumerable.Range(0, level.Height)
                .Select(y => level.Tiles.Substring(y * level.Width, level.Width)).ToArray();

            RectTransform room = board.room;
            for (int i = room.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(room.GetChild(i).gameObject);

            float cell = Mathf.Min(100f,
                510f / Mathf.Sqrt(level.Width * level.Width + level.Height * level.Height));
            board.cell = cell;
            Vector2 Point(int p) => new Vector2(
                (p % level.Width - (level.Width - 1) * .5f) * cell,
                ((level.Height - 1) * .5f - p / level.Width) * cell);

            var floorPrefab = Load("Assets/Prefabs/Board/Tile_Floor.prefab");
            var wallPrefab = Load("Assets/Prefabs/Board/Tile_Wall.prefab");
            var waterPrefab = Load("Assets/Prefabs/Board/Effect_Water.prefab");
            var playerPrefab = Load("Assets/Prefabs/Board/Player_Fish.prefab");
            var exitPrefab = Load("Assets/Prefabs/Board/Prop_Exit.prefab");

            RectTransform exitView = null;
            for (int p = 0; p < level.Tiles.Length; p++)
            {
                char tile = level.Tiles[p];
                if (tile == '#')
                {
                    var wall = Instance(wallPrefab, room, Point(p),
                        new Vector2(cell + 1f, cell + 1f), "Wall " + p);
                    // 预制体里的 Rock 是盖在外层上面的第二层砖，尺寸归零才会铺满父级。
                    var rock = wall.Find("Rock") as RectTransform;
                    if (rock != null) rock.sizeDelta = Vector2.zero;
                }
                else
                {
                    Instance(floorPrefab, room, Point(p), new Vector2(cell, cell), "Floor " + p);
                }

                if (tile == 'E')
                    exitView = Instance(exitPrefab, room, Point(p), new Vector2(cell, cell), "Exit");
            }

            // 传送门视图：顺序必须和 Puzzle 的 Portal 扫描顺序一致（行优先）。
            Dictionary<long, Sprite> sprites = NewLevelArtPass.LoadSprites();
            var portals = new List<Image>();
            if (level.HasPortal)
            {
                sprites.TryGetValue(PortalSpriteId, out Sprite portalSprite);
                if (portalSprite == null) Debug.LogError("WaterTurn: 图集里找不到传送门精灵");
                for (int p = 0; p < level.Tiles.Length; p++)
                {
                    if (level.Portal[p] < 0) continue;
                    var go = new GameObject("Portal " + (portals.Count + 1),
                        typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var rect = (RectTransform) go.transform;
                    rect.SetParent(room, false);
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.sizeDelta = Vector2.one * (cell * PortalScale);
                    rect.anchoredPosition = Point(p);
                    var image = go.GetComponent<Image>();
                    image.sprite = portalSprite;
                    image.color = Color.white;
                    image.raycastTarget = false;
                    portals.Add(image);
                }
            }

            // 水格顺序必须和 Position.Water 一致（行优先），否则水会错位。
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
            board.membranes = new Image[0];
            board.portals = portals.ToArray();
            if (exitView == null) Debug.LogWarning($"WaterTurn: {(index + 1):00} 没有出口 E。");

            // 墙砖朝向沿用 NewLevelArtPass 的选砖规则，和其它手工关一致。
            NewLevelArtPass.Apply(index, board, sprites, out int walls, out int floors);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"WaterTurn: {(index + 1):00} 「{level.Name}」重建完成 " +
                      $"{level.Width}×{level.Height} @ {cell:0.#}px  墙 {walls} / 地 {floors} / " +
                      $"水 {begin.Water.Length} / 门 {portals.Count}  鱼在 {begin.Fish}");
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
