using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WaterTurn;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// 给构建器生成的新关补「闸门 + 栅栏」的手工风格素材（和 11/12/26 等手工关一致）。
    /// 构建器（BoardSceneBuilder）只铺白模预制体：闸门是默认 rounded + 没有 GateFrame，
    /// 栅栏 G 完全没建。这里按手工关规格补：
    ///   闸门本体  T17_17           sz/cell 0.69  色白
    ///   闸门外框  sensor_gate_frame sz/cell 0.94  色 (1, .757, .486)  → board.gateFrame
    ///   栅栏      T19_7            sz/cell 0.98  色白  命名 "Grate &lt;p&gt;"
    /// 只改素材与层级，不动盘面/索引/水鱼位置。
    /// </summary>
    public static class Chapter03MechanismSkin
    {
        const string Atlas = "Assets/Resources/PunyDungeon/punyworld-dungeon-tileset.png";
        const string FramePath = "Assets/Resources/Art/Ground/sensor_gate_frame.png";

        static readonly Color FrameTint = new Color(1f, .757f, .486f, 1f);

        /// <summary>本次补素材的关（0 基索引），13/14/15。</summary>
        static readonly int[] Targets = { 12, 13, 14 };

        [MenuItem("WaterTurn/Skin Mechanisms (13-15)", false, 43)]
        public static void Run()
        {
            var atlas = LoadSprite(Atlas, "T17_17");
            var grate = LoadSprite(Atlas, "T19_7");
            var frame = LoadSprite(FramePath, "sensor_gate_frame");
            if (atlas == null || grate == null || frame == null)
            {
                Debug.LogError("WaterTurn: 闸门/栅栏素材缺失，跳过补素材");
                return;
            }

            foreach (int index in Targets)
            {
                string path = "Assets/Scenes/Level_" + (index + 1).ToString("00") + ".unity";
                if (!System.IO.File.Exists(path))
                {
                    Debug.LogWarning("WaterTurn: 跳过，场景不存在 " + path);
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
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
                    continue;
                }

                int gates = 0, frames = 0, grates = 0;
                Apply(board, definition.levelIndex, atlas, grate, frame, out gates, out frames, out grates);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"WaterTurn: 机关素材补齐 {path}  闸门 {gates} / 外框 {frames} / 栅栏 {grates}  {definition.levelName}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene("Assets/Scenes/WaterTurnHub.unity", OpenSceneMode.Single);
        }

        /// <summary>对单个已打开的场景补素材，供 execute_code 直接调用。</summary>
        public static void Apply(LevelBoard board, int levelIndex, Sprite gateSprite, Sprite grateSprite,
            Sprite frameSprite, out int gates, out int frames, out int grates) =>
            Apply(board, Campaign.Levels[levelIndex], gateSprite, grateSprite, frameSprite, out gates, out frames, out grates);

        public static void Apply(LevelBoard board, Level level, Sprite gateSprite, Sprite grateSprite,
            Sprite frameSprite, out int gates, out int frames, out int grates)
        {
            gates = frames = grates = 0;
            int w = level.Width, h = level.Height;
            float cell = board.cell;

            // 1) 闸门：把白模 rounded 换成 T17_17，尺寸按 cell*0.69。
            Image gate = board.gate;
            if (gate != null)
            {
                gate.sprite = gateSprite;
                gate.color = Color.white;
                gate.rectTransform.sizeDelta = Vector2.one * (cell * .69f);
                // Gate 是 prefab 实例，必须显式记录 override，否则 SaveScene 时 sprite 会被还原成 rounded。
                PrefabUtility.RecordPrefabInstancePropertyModifications(gate);
                PrefabUtility.RecordPrefabInstancePropertyModifications(gate.rectTransform);
                gates++;
            }

            // 2) 闸门外框：手工关是个独立 Image "Sensor Gate Frame"，放同一格、在上层，
            //    并接到 board.gateFrame —— 运行时的开合动画靠它定位。
            if (gate != null)
            {
                Image frame = null;
                for (int i = 0; i < board.room.childCount; i++)
                {
                    var ch = board.room.GetChild(i);
                    if (ch.name == "Sensor Gate Frame") { frame = ch.GetComponent<Image>(); break; }
                }
                if (frame == null)
                {
                    var go = new GameObject("Sensor Gate Frame", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    var rect = (RectTransform) go.transform;
                    rect.SetParent(board.room, false);
                    frame = go.GetComponent<Image>();
                }
                var frameRect = frame.rectTransform;
                frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = new Vector2(.5f, .5f);
                frameRect.anchoredPosition = gate.rectTransform.anchoredPosition;
                frameRect.sizeDelta = Vector2.one * (cell * .94f);
                frame.sprite = frameSprite;
                frame.color = FrameTint;
                frame.raycastTarget = false;
                // 外框在闸门之后（上层），和手工关 sibling 顺序一致：Gate → Sensor Gate Frame。
                frameRect.SetSiblingIndex(gate.rectTransform.GetSiblingIndex() + 1);
                board.gateFrame = frame;
                frames++;
            }

            // 3) 栅栏 G：构建器没建，按手工关规格补 T19_7，命名 "Grate <p>"。
            //    先清旧的，避免重复补时叠加。
            for (int i = board.room.childCount - 1; i >= 0; i--)
                if (board.room.GetChild(i).name.StartsWith("Grate "))
                    Object.DestroyImmediate(board.room.GetChild(i).gameObject);

            for (int p = 0; p < level.Tiles.Length; p++)
            {
                if (level.Tiles[p] != 'G') continue;
                var go = new GameObject("Grate " + p, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rect = (RectTransform) go.transform;
                rect.SetParent(board.room, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = Vector2.one * (cell * .98f);
                rect.anchoredPosition = new Vector2(
                    (p % w - (w - 1) * .5f) * cell,
                    ((h - 1) * .5f - p / w) * cell);
                var image = go.GetComponent<Image>();
                image.sprite = grateSprite;
                image.color = Color.white;
                image.raycastTarget = false;
                grates++;
            }
        }

        static Sprite LoadSprite(string path, string name)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Sprite s && s.name == name) return s;
            return null;
        }
    }
}
