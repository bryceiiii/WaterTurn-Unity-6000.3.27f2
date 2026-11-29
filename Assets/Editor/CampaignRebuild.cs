using System.Collections.Generic;
using System.IO;
using UnityEditor;
using WaterTurn;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// 按 <see cref="Campaign.Levels"/> 的当前顺序处理关卡场景。
    ///
    /// 注意：<c>BoardSceneBuilder</c> 会用预制体默认值重新铺一遍盘面，
    /// 场景里手工调过的引用、格子尺寸、贴图覆盖都会丢。所以：
    /// <list type="bullet">
    /// <item>日常补关用 <see cref="BuildMissing"/>，只生成还没有场景文件的新关，不碰旧场景。</item>
    /// <item>只有确认要放弃手工调整时才用 <see cref="RebuildAll"/>。</item>
    /// </list>
    /// </summary>
    public static class CampaignRebuild
    {
        const string SceneFolder = "Assets/Scenes";

        static string ScenePath(int index) =>
            SceneFolder + "/Level_" + (index + 1).ToString("00") + ".unity";

        static int[] All()
        {
            var indices = new int[Campaign.Levels.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            return indices;
        }

        /// <summary>只生成缺少场景文件的关卡，已有场景一律不动。</summary>
        [MenuItem("WaterTurn/Build Missing Level Scenes", false, 1)]
        public static void BuildMissing()
        {
            var missing = new List<int>();
            foreach (int index in All())
                if (!File.Exists(ScenePath(index))) missing.Add(index);

            if (missing.Count == 0)
            {
                UnityEngine.Debug.Log("WaterTurn: 所有关卡都已有场景文件，无需生成。");
                return;
            }

            UnityEngine.Debug.Log($"WaterTurn: 补建 {missing.Count} 个缺失关卡场景");
            BoardSceneBuilder.Build(missing.ToArray());
            UnityEngine.Debug.Log($"WaterTurn: 补建完成，共 {missing.Count} 关");
        }

        /// <summary>危险操作：覆盖全部关卡场景，会丢弃场景里的手工调整。</summary>
        [MenuItem("WaterTurn/Rebuild All Level Scenes (Overwrites Art)", false, 11)]
        public static void RebuildAll()
        {
            int total = Campaign.Levels.Length;
            // 不弹确认框：MCP / 批处理调用时对话框会卡住编辑器。
            UnityEngine.Debug.Log($"WaterTurn: 重建全部 {total} 个关卡场景（覆盖手工调整）");
            BoardSceneBuilder.Build(All());
            UnityEngine.Debug.Log($"WaterTurn: 重建完成，共 {total} 关");
        }

        [MenuItem("WaterTurn/Verify All Level Boards", false, 21)]
        public static void VerifyAll() => BoardSceneBuilder.Verify(All());

        /// <summary>
        /// 场景文件按新顺序改名后，EditorBuildSettings 里的 path/guid 会错位，
        /// 打包后按名字载入会拿到别的关。这里按 Campaign 顺序重写关卡条目。
        /// </summary>
        [MenuItem("WaterTurn/Sync Build Settings", false, 31)]
        public static void SyncBuildSettings()
        {
            var existing = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var others = existing.FindAll(s => !s.path.Contains("/Level_"));
            var levels = new List<EditorBuildSettingsScene>();

            foreach (int index in All())
            {
                string path = ScenePath(index);
                string guid = AssetDatabase.AssetPathToGUID(path);
                if (string.IsNullOrEmpty(guid))
                {
                    UnityEngine.Debug.LogError("WaterTurn: 场景缺失 " + path);
                    continue;
                }
                levels.Add(new EditorBuildSettingsScene(path, true));
            }

            var ordered = new List<EditorBuildSettingsScene>();
            if (others.Count > 0)
            {
                ordered.Add(others[0]);          // 首场景（Hub）必须留在 0
                others.RemoveAt(0);
            }
            ordered.AddRange(levels);
            ordered.AddRange(others);

            EditorBuildSettings.scenes = ordered.ToArray();
            UnityEngine.Debug.Log($"WaterTurn: 构建场景清单已同步，共 {ordered.Count} 个场景。");
        }

    }
}
