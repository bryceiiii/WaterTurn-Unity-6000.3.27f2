using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using WeChatWASM;

namespace WaterTurn.Editor
{
    /// <summary>
    /// One-click WeChat MiniGame configurator and exporter for WaterTurn (《转潮》).
    /// Outputs into Builds/WeChatMiniGame (gitignored) ready to open or upload in WeChat DevTools.
    /// Keeps itch.io WebGL PlayerSettings intact by restoring them after WXConvertCore export.
    /// </summary>
    public static class WeChatBuildTools
    {
        public const string OutputDirectory = "Builds/WeChatMiniGame";
        public const string AppId = "wxf0caa3a605fde2c4";
        public const string ProjectName = "转潮";
        const long MainPackageLimitBytes = 4L * 1024L * 1024L;
        const long TotalPackageLimitBytes = 30L * 1024L * 1024L;

        [MenuItem("WaterTurn/微信小游戏/1. 应用微信小游戏配置与资源瘦身", priority = 20)]
        public static void ConfigureWeChatMenu()
        {
            ApplyMiniGameConfig();
            var stats = WebGLBuildTools.ApplyWebGLAssetOverrides();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WeChatBuildTools] 配置与资源瘦身完成：音频覆盖 {stats.audioUpdated} 项，大贴图覆盖 {stats.textureUpdated} 项。");
            EditorUtility.DisplayDialog(
                "微信小游戏配置完成",
                $"已完成《{ProjectName}》微信小游戏配置（AppID: {AppId}，横屏，WebGL 2，小游戏分包 + Brotli 压缩）：\n\n" +
                $"• 音频 Vorbis 压缩覆盖：{stats.audioUpdated} 项\n" +
                $"• 大尺寸非像素贴图压缩覆盖：{stats.textureUpdated} 项\n\n" +
                "接下来可执行「WaterTurn → 微信小游戏 → 2. 一键导出微信小游戏工程」。",
                "好的");
        }

        [MenuItem("WaterTurn/微信小游戏/2. 一键导出微信小游戏工程", priority = 21)]
        public static void BuildWeChatMenu()
        {
            if (!BuildWeChat(interactive: true))
                Debug.LogError("[WeChatBuildTools] 微信小游戏导出未完成，请查看上方日志。");
        }

        [MenuItem("WaterTurn/微信小游戏/3. 打开微信小游戏输出目录", priority = 22)]
        public static void OpenOutputFolder()
        {
            string fullPath = Path.GetFullPath(Path.Combine(OutputDirectory, "minigame"));
            if (!Directory.Exists(fullPath))
                fullPath = Path.GetFullPath(OutputDirectory);
            if (!Directory.Exists(fullPath))
                Directory.CreateDirectory(fullPath);
            EditorUtility.RevealInFinder(fullPath);
        }

        /// <summary>Headless batchmode entrypoint for automated WeChat MiniGame exports.</summary>
        public static void BuildWeChatBatch()
        {
            bool ok = BuildWeChat(interactive: false);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static WXEditorScriptObject ApplyMiniGameConfig()
        {
            string fullDst = Path.GetFullPath(OutputDirectory).Replace('\\', '/');
            Directory.CreateDirectory(fullDst);

            var config = WXConvertCore.config;
            config.ProjectConf.Appid = AppId;
            config.ProjectConf.projectName = ProjectName;
            config.ProjectConf.relativeDST = OutputDirectory;
            config.ProjectConf.DST = fullDst;
            config.ProjectConf.CDN = string.Empty;
            config.ProjectConf.assetLoadType = 1; // 小游戏分包加载，无需外部 CDN
            config.ProjectConf.compressDataPackage = true;
            config.ProjectConf.Orientation = (WXScreenOritation)1; // landscape
            config.ProjectConf.HideAfterCallMain = true;

            config.CompileOptions.Webgl2 = true;
            config.CompileOptions.Il2CppOptimizeSize = true;
            config.CompileOptions.profilingFuncs = false;
            config.CompileOptions.DevelopBuild = false;
            config.CompileOptions.AutoProfile = false;
            config.CompileOptions.DeleteStreamingAssets = true;
            config.CompileOptions.showMonitorSuggestModal = false;

            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            return config;
        }

        public static bool BuildWeChat(bool interactive)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                string msg = "当前 Unity 6000.3.27f2 尚未安装「Web Build Support」模块，无法导出微信小游戏。";
                Debug.LogError("[WeChatBuildTools] " + msg);
                if (interactive) EditorUtility.DisplayDialog("缺少 WebGL 模块", msg, "知道了");
                return false;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

            var config = ApplyMiniGameConfig();
            WebGLBuildTools.ApplyWebGLAssetOverrides();
            AssetDatabase.SaveAssets();

            // Snapshot WebGL PlayerSettings so itch.io WebGL builds are unaffected afterwards.
            string prevTemplate = PlayerSettings.WebGL.template;
            var prevCompression = PlayerSettings.WebGL.compressionFormat;
            bool prevFallback = PlayerSettings.WebGL.decompressionFallback;
            bool prevDataCaching = PlayerSettings.WebGL.dataCaching;
            bool prevHashNames = PlayerSettings.WebGL.nameFilesAsHashes;
            var prevDebugSymbols = PlayerSettings.WebGL.debugSymbolMode;
            var prevExceptions = PlayerSettings.WebGL.exceptionSupport;

            WXConvertCore.WXExportError result;
            try
            {
                // WXConvertCore expects uncompressed, non-hashed WebGL output + WXTemplate2022.
                PlayerSettings.WebGL.template = "PROJECT:WXTemplate2022";
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                PlayerSettings.WebGL.decompressionFallback = false;
                PlayerSettings.WebGL.dataCaching = false;
                PlayerSettings.WebGL.nameFilesAsHashes = false;
                PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;

                Debug.Log($"[WeChatBuildTools] 开始导出微信小游戏《{ProjectName}》({AppId}) -> {config.ProjectConf.DST}");
                result = WXConvertCore.DoExport(buildWebGL: true);
            }
            finally
            {
                PlayerSettings.WebGL.template = prevTemplate;
                PlayerSettings.WebGL.compressionFormat = prevCompression;
                PlayerSettings.WebGL.decompressionFallback = prevFallback;
                PlayerSettings.WebGL.dataCaching = prevDataCaching;
                PlayerSettings.WebGL.nameFilesAsHashes = prevHashNames;
                PlayerSettings.WebGL.debugSymbolMode = prevDebugSymbols;
                PlayerSettings.WebGL.exceptionSupport = prevExceptions;
            }

            if (result != WXConvertCore.WXExportError.SUCCEED)
            {
                Debug.LogError($"[WeChatBuildTools] 微信小游戏导出失败：{result}");
                if (interactive) EditorUtility.DisplayDialog("微信小游戏导出失败", $"导出错误码：{result}，请查看 Console 日志。", "知道了");
                return false;
            }

            string minigameDir = Path.Combine(config.ProjectConf.DST, "minigame");
            PostProcessMiniGameOutput(minigameDir);

            string sizeReport = FormatPackageSizeReport(minigameDir, out bool withinLimits);
            Debug.Log($"[WeChatBuildTools] 微信小游戏导出成功！\n{sizeReport}");

            if (interactive)
            {
                string tip = withinLimits
                    ? "\n\n所有包体指标均符合微信小游戏限制（主包 ≤ 4 MB，总包 ≤ 30 MB），可直接用微信开发者工具打开 Builds/WeChatMiniGame/minigame 进行预览、真机调试与上传。"
                    : "\n\n注意：检测到包体超出微信限制，请查看 Console 明细或配置远程 CDN。";
                EditorUtility.DisplayDialog("微信小游戏导出成功", sizeReport + tip, "好的");
            }
            return true;
        }

        static void PostProcessMiniGameOutput(string minigameDir)
        {
            if (!Directory.Exists(minigameDir)) return;

            var utf8NoBom = new UTF8Encoding(false);

            // 1. Remove large WebGL debug symbol files not needed for MiniGame runtime/upload.
            foreach (string sym in Directory.GetFiles(minigameDir, "*.symbols.unityweb*"))
                File.Delete(sym);

            // 2. Ensure game.json uses landscape orientation.
            string gameJsonPath = Path.Combine(minigameDir, "game.json");
            if (File.Exists(gameJsonPath))
            {
                string gj = File.ReadAllText(gameJsonPath, Encoding.UTF8);
                gj = gj.Replace("\"deviceOrientation\" : \"portrait\"", "\"deviceOrientation\" : \"landscape\"")
                       .Replace("\"deviceOrientation\":\"portrait\"", "\"deviceOrientation\":\"landscape\"");
                File.WriteAllText(gameJsonPath, gj, utf8NoBom);
            }

            // 3. Ensure game.js exposes WXWebAssembly in UnityPlugin customEnv (Unity 6 + UnityPlugin 1.3.14)
            //    and uses WebGL 2 contextType: 2.
            string gameJsPath = Path.Combine(minigameDir, "game.js");
            if (File.Exists(gameJsPath))
            {
                string gjs = File.ReadAllText(gameJsPath, Encoding.UTF8);
                if (!gjs.Contains("WXWebAssembly: GameGlobal.WXWebAssembly"))
                {
                    gjs = gjs.Replace(
                        "customEnv: {",
                        "customEnv: {\n                    WXWebAssembly: GameGlobal.WXWebAssembly,");
                }
                gjs = gjs.Replace("contextType: 1,", "contextType: 2,");
                File.WriteAllText(gameJsPath, gjs, utf8NoBom);
            }

            // 4. Write project.private.config.json with ignoreDevUnusedFiles=false so DevTools
            //    never omits .wasm.br / .bin.br subpackage payloads.
            string privateCfgPath = Path.Combine(minigameDir, "project.private.config.json");
            if (!File.Exists(privateCfgPath))
            {
                string privateJson = @"{
  ""libVersion"": ""latest"",
  ""projectname"": ""%E8%BD%AC%E6%BD%AE"",
  ""condition"": {},
  ""setting"": {
    ""urlCheck"": false,
    ""coverView"": true,
    ""preloadBackgroundData"": false,
    ""autoAudits"": false,
    ""useApiHook"": false,
    ""showShadowRootInWxmlPanel"": true,
    ""compileHotReLoad"": false,
    ""checkInvalidKey"": true,
    ""ignoreDevUnusedFiles"": false,
    ""bigPackageSizeSupport"": false,
    ""useIsolateContext"": true
  }
}
";
                File.WriteAllText(privateCfgPath, privateJson, utf8NoBom);
            }
            else
            {
                string pc = File.ReadAllText(privateCfgPath, Encoding.UTF8);
                pc = pc.Replace("\"ignoreDevUnusedFiles\": true", "\"ignoreDevUnusedFiles\": false");
                File.WriteAllText(privateCfgPath, pc, utf8NoBom);
            }
        }

        static string FormatPackageSizeReport(string minigameDir, out bool withinLimits)
        {
            long wasmBytes = DirSize(Path.Combine(minigameDir, "wasmcode"));
            long dataBytes = DirSize(Path.Combine(minigameDir, "data-package"));
            long totalBytes = DirSize(minigameDir);
            long mainBytes = Math.Max(0L, totalBytes - wasmBytes - dataBytes);

            bool mainOk = mainBytes <= MainPackageLimitBytes;
            bool totalOk = totalBytes <= TotalPackageLimitBytes;
            withinLimits = mainOk && totalOk;

            var sb = new StringBuilder();
            sb.AppendLine($"输出目录：{minigameDir}");
            sb.AppendLine($"• 主包体积：{FormatMb(mainBytes)}（上限 4.00 MB — {(mainOk ? "通过" : "超限")}）");
            sb.AppendLine($"• 代码分包 (wasmcode)：{FormatMb(wasmBytes)}");
            sb.AppendLine($"• 资源分包 (data-package)：{FormatMb(dataBytes)}");
            sb.AppendLine($"• 总包体积：{FormatMb(totalBytes)}（上限 30.00 MB — {(totalOk ? "通过" : "超限")}）");
            return sb.ToString().TrimEnd();
        }

        static long DirSize(string dir)
        {
            if (!Directory.Exists(dir)) return 0L;
            return Directory.GetFiles(dir, "*", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith(".symbols.unityweb", StringComparison.OrdinalIgnoreCase) &&
                            !f.EndsWith(".symbols.unityweb.br", StringComparison.OrdinalIgnoreCase))
                .Sum(f => new FileInfo(f).Length);
        }

        static string FormatMb(long bytes) => $"{bytes / (1024d * 1024d):F2} MB";
    }
}
