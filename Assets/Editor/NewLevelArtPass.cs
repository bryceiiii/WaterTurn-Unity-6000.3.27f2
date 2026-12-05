using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// 地板：构建器写的是 cell-2，手工关都是贴满 cell；颜色 (0.85, 0.81, 0.74)。
    /// </summary>
    public static class NewLevelArtPass
    {
        const string Atlas = "Assets/Resources/PunyDungeon/punyworld-dungeon-tileset.png";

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
                if (!level.HasPortal) continue;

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
                    if (level.Portal[p] >= 0) cells.Add(p);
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
            out int walls, out int floors) =>
            Apply(Campaign.Levels[levelIndex], board, sprites, out walls, out floors);

        public static void Apply(Level level, LevelBoard board, Dictionary<long, Sprite> sprites,
            out int walls, out int floors)
        {
            walls = floors = 0;
            int w = level.Width, h = level.Height;
            string tiles = level.Tiles;
            float cell = board.cell;
            var wallSprites = sprites.Values.ToDictionary(sprite => sprite.name);

            for (int i = 0; i < board.room.childCount; i++)
            {
                Transform child = board.room.GetChild(i);
                var image = child.GetComponent<Image>();
                if (image == null) continue;
                RectTransform rect = image.rectTransform;

                if (TryGetWallPosition(child, out int p))
                {
                    Sprite sprite = wallSprites[WallSpriteFor(tiles, w, h, p)];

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
                    image.rectTransform.sizeDelta = new Vector2(cell + 1f, cell + 1f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(image);
                    floors++;
                }
            }
        }

        [MenuItem("WaterTurn/Refresh All Level Wall Sprites", false, 43)]
        public static void RefreshAllWalls()
        {
            var wallSprites = LoadSprites().Values.ToDictionary(sprite => sprite.name);
            for (int index = 0; index < Campaign.Levels.Length; index++)
            {
                string path = $"Assets/Scenes/Level_{index + 1:00}.unity";
                Scene scene = SceneManager.GetSceneByPath(path);
                bool openedHere = !scene.isLoaded;
                if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    if (scene.isDirty)
                        throw new System.InvalidOperationException($"Save the open scene before refreshing its walls: {path}");

                    var roots = scene.GetRootGameObjects();
                    var definition = roots.Select(root => root.GetComponentInChildren<LevelDefinition>(true))
                        .FirstOrDefault(component => component != null);
                    var board = roots.Select(root => root.GetComponentInChildren<LevelBoard>(true))
                        .FirstOrDefault(component => component != null);
                    if (definition == null || board == null || board.room == null)
                        throw new System.InvalidOperationException($"Missing level board or definition: {path}");

                    Level level = definition.ToLevel();
                    var walls = new List<(Image tile, Image rock, Sprite sprite)>();
                    foreach (Transform child in board.room)
                    {
                        if (!TryGetWallPosition(child, out int p)) continue;
                        if (p < 0 || p >= level.Tiles.Length || level.Tiles[p] != '#')
                            throw new System.InvalidOperationException($"Unexpected wall {child.name}: {path}");

                        var tile = child.GetComponent<Image>();
                        var rock = child.Find("Rock")?.GetComponent<Image>();
                        if (tile == null || rock == null)
                            throw new System.InvalidOperationException($"Missing wall Image on {child.name}: {path}");

                        walls.Add((tile, rock, wallSprites[WallSpriteFor(level.Tiles, level.Width, level.Height, p)]));
                    }

                    if (walls.Count != level.Tiles.Count(tile => tile == '#'))
                        throw new System.InvalidOperationException($"Incomplete wall views: {path}");

                    bool changed = false;
                    foreach (var wall in walls)
                    {
                        changed |= SetWallSprite(wall.tile, wall.sprite);
                        changed |= SetWallSprite(wall.rock, wall.sprite);
                    }

                    if (changed && (!EditorSceneManager.MarkSceneDirty(scene) || !EditorSceneManager.SaveScene(scene)))
                        throw new System.InvalidOperationException($"Could not save wall sprites: {path}");
                }
                finally
                {
                    if (openedHere) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        static bool TryGetWallPosition(Transform child, out int position)
        {
            position = -1;
            return child.name.StartsWith("Wall ", System.StringComparison.Ordinal) &&
                int.TryParse(child.name.Substring(5), out position);
        }

        static bool SetWallSprite(Image image, Sprite sprite)
        {
            if (image.sprite == sprite) return false;
            image.sprite = sprite;
            PrefabUtility.RecordPrefabInstancePropertyModifications(image);
            return true;
        }

        public static string WallSpriteFor(string tiles, int w, int h, int p) =>
            DungeonWallTiles.SpriteName(p % w, p / w, (x, y) =>
                x < 0 || x >= w || y < 0 || y >= h || tiles[y * w + x] == '#');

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
