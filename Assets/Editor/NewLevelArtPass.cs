using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// 给「构建器生成的新关」补一遍手工风格的美术（素材：Resources/PunyDungeon 图集）。
    ///
    /// 墙体是**两层 Image**：外层 <c>Tile_Wall</c> + 子物体 <c>Rock</c>。手工关里两层都挂了
    /// 同一块砖的精灵、颜色 (1,1,1)、外层尺寸 cell+1、Rock 尺寸 0（铺满父级）。
    /// 只刷外层的话 Rock 会留着预制体默认的 wall_tile 把砖盖住，看起来就不是 PunyDungeon 了。
    ///
    /// 选砖规则来自 21 个手工关的统计（样本 800+ 块，一致率 97%–100%），
    /// 只看「下方有没有墙 + 左右通不通」，上方是否相邻不影响：
    ///
    /// <code>
    /// 条件                     出现次数   砖块
    /// 下方不是墙                 —       主砖 -5555972504869420778
    /// 下方是墙、左右都通         40      2921777881939758227
    /// 下方是墙、只有左边通       96      7023207376607897737
    /// 下方是墙、只有右边通      101      8676511518069586933
    /// 下方是墙、左右都不通      ~700     主砖
    /// </code>
    ///
    /// 地板：构建器写的是 cell-2，手工关都是贴满 cell；颜色 (0.85, 0.81, 0.74)。
    /// </summary>
    public static class NewLevelArtPass
    {
        const string Atlas = "Assets/Resources/PunyDungeon/punyworld-dungeon-tileset.png";

        const long WallPlain = -5555972504869420778L;
        const long WallOpenRight = 8676511518069586933L;   // 右边是通的
        const long WallOpenLeft = 7023207376607897737L;    // 左边是通的
        const long WallVertical = 2921777881939758227L;    // 左右都通
        const long FloorTile = -2683533541935687579L;
        const long PortalSprite = 2886974934954737696L;
        const float PortalScale = .86f;   // 手工关里门 = 格子 × 0.86

        static readonly Color FloorTint = new Color(.85f, .81f, .74f, 1f);
        static readonly Color WallTint = Color.white;

        /// <summary>本次要补美术的 5 个新关（0 基索引）。</summary>
        static readonly int[] Fresh = { 2, 8, 14, 17, 18 };

        [MenuItem("WaterTurn/Style New Level Scenes", false, 41)]
        public static void Run()
        {
            Dictionary<long, Sprite> sprites = LoadSprites();
            if (sprites.Count == 0)
            {
                Debug.LogError("WaterTurn: 读不到图集精灵 " + Atlas);
                return;
            }

            foreach (int index in Fresh)
            {
                string path = "Assets/Scenes/Level_" + (index + 1).ToString("00") + ".unity";
                if (!File.Exists(path))
                {
                    Debug.LogWarning("WaterTurn: 跳过，场景不存在 " + path);
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                int walls = 0, floors = 0;
                LevelDefinition definition = null;
                LevelBoard board = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (definition == null) definition = root.GetComponentInChildren<LevelDefinition>(true);
                    if (board == null) board = root.GetComponentInChildren<LevelBoard>(true);
                }

                if (definition == null || board == null || board.room == null)
                {
                    Debug.LogWarning("WaterTurn: 跳过，场景结构不对 " + path);
                    EditorSceneManager.CloseScene(scene, true);
                    continue;
                }

                Apply(definition.levelIndex, board, sprites, out walls, out floors);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
                Debug.Log($"WaterTurn: 美术补齐 {path}  墙 {walls} / 地 {floors}   {Campaign.Levels[index].Name}");
            }

            AssetDatabase.Refresh();
        }

        /// <summary>
        /// 传送门不是运行时生成的：<see cref="LevelBoard.portals"/> 要在场景里挂 Image，
        /// 构建器不会建，所以新关的 1/2 门是隐形的。这里按手工关的规格补出来。
        /// </summary>
        [MenuItem("WaterTurn/Build Missing Portal Views", false, 42)]
        public static void BuildPortals()
        {
            Sprite portal = LoadSprites().TryGetValue(PortalSprite, out Sprite s) ? s : null;
            if (portal == null)
            {
                Debug.LogError("WaterTurn: 图集里找不到传送门精灵");
                return;
            }

            int[] all = new int[Campaign.Levels.Length];
            for (int i = 0; i < all.Length; i++) all[i] = i;

            foreach (int index in all)
            {
                var level = Campaign.Levels[index];
                if (level.Tiles.IndexOfAny(new[] { '1', '2' }) < 0) continue;

                string path = "Assets/Scenes/Level_" + (index + 1).ToString("00") + ".unity";
                if (!File.Exists(path)) continue;

                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                LevelBoard board = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                    if (board == null) board = root.GetComponentInChildren<LevelBoard>(true);

                if (board == null || board.room == null)
                {
                    EditorSceneManager.CloseScene(scene, true);
                    continue;
                }

                if (board.portals != null && board.portals.Length > 0)
                {
                    EditorSceneManager.CloseScene(scene, true);
                    continue;
                }

                int w = level.Width, h = level.Height;
                var cells = new List<int>();
                for (int p = 0; p < level.Tiles.Length; p++)
                    if (level.Tiles[p] == '1' || level.Tiles[p] == '2') cells.Add(p);
                cells.Sort();   // 从左到右、从上到下，和 Position.Portal 的顺序一致

                var images = new List<Image>();
                for (int i = 0; i < cells.Count; i++)
                {
                    int p = cells[i];
                    int col = p % w, row = p / w;
                    var go = new GameObject("Portal " + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var rect = (RectTransform) go.transform;
                    rect.SetParent(board.room, false);
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.sizeDelta = Vector2.one * (board.cell * PortalScale);
                    rect.anchoredPosition = new Vector2(
                        (col - (w - 1) * .5f) * board.cell,
                        ((h - 1) * .5f - row) * board.cell);

                    var image = go.GetComponent<Image>();
                    image.sprite = portal;
                    image.color = Color.white;
                    image.raycastTarget = false;
                    images.Add(image);
                }

                board.portals = images.ToArray();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
                Debug.Log($"WaterTurn: 补传送门 {path}  ×{images.Count}  {level.Name}");
            }

            AssetDatabase.Refresh();
        }

        public static void Apply(int levelIndex, LevelBoard board, Dictionary<long, Sprite> sprites,
            out int walls, out int floors)
        {
            walls = floors = 0;
            var level = Campaign.Levels[levelIndex];
            int w = level.Width, h = level.Height;
            string tiles = level.Tiles;
            float cell = board.cell;

            for (int i = 0; i < board.room.childCount; i++)
            {
                Transform child = board.room.GetChild(i);
                var image = child.GetComponent<Image>();
                if (image == null) continue;
                RectTransform rect = image.rectTransform;

                if (child.name.StartsWith("Wall "))
                {
                    int p = int.Parse(child.name.Substring(5));
                    Sprite sprite = sprites[WallSpriteFor(tiles, w, h, p)];

                    image.sprite = sprite;
                    image.color = WallTint;
                    rect.sizeDelta = new Vector2(cell + 1f, cell + 1f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(image);

                    // Rock 是盖在外层上面的第二层 Image，不刷它就会露出预制体默认的 wall_tile
                    Transform rock = child.Find("Rock");
                    var rockRect = rock as RectTransform;
                    var rockImage = rockRect != null ? rockRect.GetComponent<Image>() : null;
                    if (rockImage != null)
                    {
                        rockImage.sprite = sprite;
                        rockImage.color = WallTint;
                        rockRect.sizeDelta = Vector2.zero;      // 铺满父级，和手工关一致
                        PrefabUtility.RecordPrefabInstancePropertyModifications(rockRect);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(rockImage);
                    }

                    walls++;
                }
                else if (child.name.StartsWith("Floor "))
                {
                    image.sprite = sprites[FloorTile];
                    image.color = FloorTint;
                    image.rectTransform.sizeDelta = new Vector2(cell, cell);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                    floors++;
                }
            }
        }

        /// <summary>按下方/左右邻居挑砖块：规则取自手工关的统计结果。</summary>
        public static long WallSpriteFor(string tiles, int w, int h, int p)
        {
            int r = p / w, c = p % w;

            bool Solid(int rr, int cc)
            {
                if (rr < 0 || rr >= h || cc < 0 || cc >= w) return true;   // 盘外按墙算
                return tiles[rr * w + cc] == '#';
            }

            bool down = Solid(r + 1, c);
            bool left = Solid(r, c - 1), right = Solid(r, c + 1);
            if (!down) return WallPlain;                                    // 下方没墙，走主砖

            if (!left && !right) return WallVertical;                       // 左右都通
            if (!left) return WallOpenLeft;
            if (!right) return WallOpenRight;
            return WallPlain;
        }

        public static Dictionary<long, Sprite> LoadSprites()
        {
            var map = new Dictionary<long, Sprite>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(Atlas))
            {
                if (!(asset is Sprite sprite)) continue;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out _, out long localId);
                map[localId] = sprite;
            }
            return map;
        }
    }
}
