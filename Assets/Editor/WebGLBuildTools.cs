using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WaterTurn.Editor
{
    /// <summary>
    /// One-click WebGL asset optimizer, project configurator, and builder for WaterTurn.
    /// Outputs into Builds/WebGL (gitignored) with EdgeOne Pages / Cloudflare Pages header configs.
    /// </summary>
    public static class WebGLBuildTools
    {
        public const string OutputDirectory = "Builds/WebGL";
        const string WebGLPlatformName = "WebGL";
        const string TemplateName = "PROJECT:WaterTurn";
        const long SingleFileWarnBytes = 25L * 1024L * 1024L;

        [MenuItem("WaterTurn/WebGL/1. 应用 WebGL 配置与资源瘦身", priority = 10)]
        public static void OptimizeForWebGLMenu()
        {
            ApplyProjectSettings();
            var stats = ApplyWebGLAssetOverrides();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WebGLBuildTools] 配置与资源瘦身完成：音频覆盖 {stats.audioUpdated} 项，大贴图覆盖 {stats.textureUpdated} 项。");
            EditorUtility.DisplayDialog(
                "WebGL 配置与瘦身完成",
                $"已完成 WebGL 平台配置（模板 WaterTurn、Brotli + Decompression Fallback、文件哈希防缓存）：\n\n" +
                $"• WebGL 音频 Vorbis 压缩覆盖：{stats.audioUpdated} 项（不影响 Windows 桌面端）\n" +
                $"• WebGL 大尺寸非像素贴图压缩覆盖：{stats.textureUpdated} 项\n\n" +
                "接下来可执行「WaterTurn → WebGL → 2. 一键构建 WebGL 发布包」。",
                "好的");
        }

        [MenuItem("WaterTurn/WebGL/2. 一键构建 WebGL 发布包", priority = 11)]
        public static void BuildWebGLMenu()
        {
            if (!BuildWebGL(interactive: true))
                Debug.LogError("[WebGLBuildTools] WebGL 构建未完成，请查看上方日志。");
        }

        [MenuItem("WaterTurn/WebGL/3. 打开 WebGL 输出目录", priority = 12)]
        public static void OpenOutputFolder()
        {
            string fullPath = Path.GetFullPath(OutputDirectory);
            if (!Directory.Exists(fullPath))
                Directory.CreateDirectory(fullPath);
            EditorUtility.RevealInFinder(fullPath);
        }

        /// <summary>Batchmode entrypoint for Tools/WebGL/build-and-preview.ps1.</summary>
        public static void BuildWebGLBatch()
        {
            bool ok = BuildWebGL(interactive: false);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static void ApplyProjectSettings()
        {
            PlayerSettings.companyName = "WaterTurn";
            PlayerSettings.productName = "WaterTurn";
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.runInBackground = true;

            PlayerSettings.WebGL.template = TemplateName;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.WebGL.powerPreference = WebGLPowerPreference.HighPerformance;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
        }

        internal static (int audioUpdated, int textureUpdated) ApplyWebGLAssetOverrides()
        {
            int audioUpdated = 0;
            int textureUpdated = 0;

            try
            {
                AssetDatabase.StartAssetEditing();

                string[] audioGuids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Audio" });
                foreach (string guid in audioGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (importer == null) continue;

                    long fileBytes = File.Exists(path) ? new FileInfo(path).Length : 0L;
                    bool isMusic = fileBytes >= 400L * 1024L ||
                        path.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("Aquaria", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        path.IndexOf("Pad", StringComparison.OrdinalIgnoreCase) >= 0;

                    var desired = new AudioImporterSampleSettings
                    {
                        loadType = isMusic ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad,
                        compressionFormat = AudioCompressionFormat.Vorbis,
                        quality = isMusic ? 0.45f : 0.65f,
                        sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate,
                        preloadAudioData = true
                    };

                    var current = importer.GetOverrideSampleSettings(WebGLPlatformName);
                    bool alreadyOverridden = importer.ContainsSampleSettingsOverride(WebGLPlatformName);
                    if (!alreadyOverridden ||
                        current.loadType != desired.loadType ||
                        current.compressionFormat != desired.compressionFormat ||
                        Mathf.Abs(current.quality - desired.quality) > 0.02f)
                    {
                        importer.SetOverrideSampleSettings(WebGLPlatformName, desired);
                        importer.SaveAndReimport();
                        audioUpdated++;
                    }
                }

                string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources" });
                foreach (string guid in texGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    // Keep crisp pixel art (FilterMode.Point) completely untouched.
                    if (importer.filterMode == FilterMode.Point) continue;

                    long fileBytes = File.Exists(path) ? new FileInfo(path).Length : 0L;
                    if (fileBytes < 150L * 1024L) continue;

                    var platform = importer.GetPlatformTextureSettings(WebGLPlatformName);
                    if (!platform.overridden || !platform.crunchedCompression || platform.compressionQuality != 75)
                    {
                        platform.name = WebGLPlatformName;
                        platform.overridden = true;
                        platform.maxTextureSize = Mathf.Min(importer.maxTextureSize, 2048);
                        platform.format = TextureImporterFormat.Automatic;
                        platform.textureCompression = TextureImporterCompression.Compressed;
                        platform.crunchedCompression = true;
                        platform.compressionQuality = 75;
                        importer.SetPlatformTextureSettings(platform);
                        importer.SaveAndReimport();
                        textureUpdated++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            return (audioUpdated, textureUpdated);
        }

        public static bool BuildWebGL(bool interactive)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                string msg =
                    "当前 Unity 6000.3.27f2 尚未安装「Web Build Support」模块。\n\n" +
                    "请打开 Unity Hub → 安装 → 找到 6000.3.27f2 → 添加模块 → 勾选「Web Build Support」安装完成后重启 Unity 再试。";
                Debug.LogError("[WebGLBuildTools] " + msg);
                if (interactive) EditorUtility.DisplayDialog("缺少 WebGL 模块", msg, "知道了");
                return false;
            }

            ApplyProjectSettings();
            ApplyWebGLAssetOverrides();
            AssetDatabase.SaveAssets();

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[WebGLBuildTools] EditorBuildSettings 中没有启用任何场景！");
                return false;
            }

            string fullOutput = Path.GetFullPath(OutputDirectory);
            if (Directory.Exists(fullOutput))
                Directory.Delete(fullOutput, true);
            Directory.CreateDirectory(fullOutput);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDirectory,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };

            Debug.Log($"[WebGLBuildTools] 开始构建 WebGL（共 {scenes.Length} 个场景）-> {fullOutput}");
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[WebGLBuildTools] 构建失败：{summary.result}（错误数：{summary.totalErrors}）");
                return false;
            }

            WriteHostingConfigs(fullOutput);
            string sizeReport = FormatBuildSizeReport(fullOutput, out bool hasOversizedFile);
            Debug.Log($"[WebGLBuildTools] WebGL 构建成功！耗时 {summary.totalTime.TotalSeconds:F1}s\n{sizeReport}");

            if (interactive)
            {
                string extra = hasOversizedFile
                    ? "\n\n注意：检测到单个文件超过 25 MB，部分免费托管平台可能限制单文件体积，请查看 Console 详情。"
                    : "\n\n接下来可运行 node Tools/WebGL/preview-webgl.mjs 本地预览，或运行 .\\Tools\\WebGL\\deploy-edgeone.ps1 一键上线。";
                EditorUtility.DisplayDialog("WebGL 构建成功", sizeReport + extra, "好的");
            }
            return true;
        }

        static void WriteHostingConfigs(string outputRoot)
        {
            // EdgeOne Pages header configuration (also guarantees noindex + long cache on hashed Build/* files)
            const string edgeOneJson = @"{
  ""headers"": [
    {
      ""source"": ""/*"",
      ""headers"": [
        { ""key"": ""X-Robots-Tag"", ""value"": ""noindex, nofollow"" }
      ]
    },
    {
      ""source"": ""/index.html"",
      ""headers"": [
        { ""key"": ""Cache-Control"", ""value"": ""no-cache, no-store, must-revalidate"" }
      ]
    },
    {
      ""source"": ""/Build/*"",
      ""headers"": [
        { ""key"": ""Cache-Control"", ""value"": ""public, max-age=31536000, immutable"" }
      ]
    },
    {
      ""source"": ""/Build/*.wasm"",
      ""headers"": [
        { ""key"": ""Content-Type"", ""value"": ""application/wasm"" }
      ]
    },
    {
      ""source"": ""/Build/*.wasm.br"",
      ""headers"": [
        { ""key"": ""Content-Type"", ""value"": ""application/wasm"" },
        { ""key"": ""Content-Encoding"", ""value"": ""br"" }
      ]
    },
    {
      ""source"": ""/Build/*.data.br"",
      ""headers"": [
        { ""key"": ""Content-Encoding"", ""value"": ""br"" }
      ]
    },
    {
      ""source"": ""/Build/*.js.br"",
      ""headers"": [
        { ""key"": ""Content-Type"", ""value"": ""application/javascript"" },
        { ""key"": ""Content-Encoding"", ""value"": ""br"" }
      ]
    },
    {
      ""source"": ""/StreamingAssets/*"",
      ""headers"": [
        { ""key"": ""Cache-Control"", ""value"": ""public, max-age=604800"" }
      ]
    }
  ]
}
";
            File.WriteAllText(Path.Combine(outputRoot, "edgeone.json"), edgeOneJson, new UTF8Encoding(false));

            // Bonus _headers file (Cloudflare Pages / Netlify compatible if ever mirrored)
            const string genericHeaders = @"/*
  X-Robots-Tag: noindex, nofollow

/index.html
  Cache-Control: no-cache, no-store, must-revalidate

/Build/*
  Cache-Control: public, max-age=31536000, immutable

/Build/*.wasm
  Content-Type: application/wasm

/Build/*.wasm.br
  Content-Type: application/wasm
  Content-Encoding: br

/Build/*.data.br
  Content-Encoding: br

/Build/*.js.br
  Content-Type: application/javascript
  Content-Encoding: br
";
            File.WriteAllText(Path.Combine(outputRoot, "_headers"), genericHeaders, new UTF8Encoding(false));
        }

        static string FormatBuildSizeReport(string outputRoot, out bool hasOversizedFile)
        {
            hasOversizedFile = false;
            var sb = new StringBuilder();
            long total = 0;

            var files = Directory.GetFiles(outputRoot, "*", SearchOption.AllDirectories)
                .Select(p => new FileInfo(p))
                .OrderByDescending(f => f.Length)
                .ToArray();

            foreach (var f in files)
            {
                total += f.Length;
                if (f.Length > SingleFileWarnBytes) hasOversizedFile = true;
            }

            sb.AppendLine($"输出目录：{outputRoot}");
            sb.AppendLine($"总包体：{total / (1024.0 * 1024.0):F2} MB（共 {files.Length} 个文件）");
            sb.AppendLine("最大文件：");
            foreach (var f in files.Take(8))
            {
                string rel = Path.GetRelativePath(outputRoot, f.FullName).Replace('\\', '/');
                string warn = f.Length > SingleFileWarnBytes ? " [>25MB]" : "";
                sb.AppendLine($"  - {rel}: {f.Length / (1024.0 * 1024.0):F2} MB{warn}");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
