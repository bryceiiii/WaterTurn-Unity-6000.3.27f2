using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterTurn.EditorTools
{
    /// <summary>
    /// Bakes the 21x17 Tidal Hall, 5 palace gates, mechanisms, water blocks, crates,
    /// and fish into WaterTurnHub.unity's Hierarchy so designers can inspect and tune
    /// objects directly in the Scene view.
    /// </summary>
    public static class HubSceneBaker
    {
        const string HubScenePath = "Assets/Scenes/WaterTurnHub.unity";
        const string WhitePngPath = "Assets/Resources/Art/Hub/hub_white.png";
        const string WaterTempleSlicedDir = "Assets/Resources/Art/Hub/Tiles/Sliced";
        static readonly string[] ChapterPortalDirs =
        {
            "Assets/Resources/Art/Hub/Portal/SeaweedPortal",
            "Assets/Resources/Art/Hub/Portal/TideShellPortal",
            "Assets/Resources/Art/Hub/Portal/AmethystRunePortal",
            "Assets/Resources/Art/Hub/Portal/BronzeGearPortal",
            "Assets/Resources/Art/Hub/Portal/CoralArchPortal",
        };
        const string UnderwaterLayersDir = "Assets/Resources/Art/Hub/Background/underwater-fantasy-files/underwater-fantasy-files/Assets/PNG/layers";
        const string TheDrownedDir = "Assets/Resources/Art/Hub/Background/the_drowned/the_drowned/1x";

        [MenuItem("WaterTurn/Hub/烘焙潮汐大厅到场景", false, 24)]
        public static void BakeToScene()
        {
            var whiteSprite = EnsureWhiteSprite();
            EnsureHubArtImporters();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HubScenePath && File.Exists(HubScenePath))
                scene = EditorSceneManager.OpenScene(HubScenePath, OpenSceneMode.Single);

            var hub = Object.FindFirstObjectByType<HubGame>();
            if (hub == null)
            {
                var go = new GameObject("Tidal Map");
                hub = go.AddComponent<HubGame>();
            }

            var oldEntrances = hub.transform.Find("Level Entrances");
            if (oldEntrances != null) Object.DestroyImmediate(oldEntrances.gameObject);
            foreach (var anchor in Object.FindObjectsByType<HubPortalAnchor>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (anchor != null) Object.DestroyImmediate(anchor.gameObject);
            }

            EnsureCamera();
            hub.BakeHierarchyInEditor(whiteSprite);
            EditorUtility.SetDirty(hub);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            string report = HubAuthoringTools.ValidateHubPuzzles();
            Debug.Log("WaterTurn: 已将潮汐大厅完整烘焙至 WaterTurnHub Hierarchy。\n" + report);
            EditorUtility.DisplayDialog("WaterTurn · 烘焙完成",
                "已将潮汐大厅与五座宫殿烘焙到 WaterTurnHub.unity。\n\n" + report, "好");
        }

        static Sprite EnsureWhiteSprite()
        {
            if (!File.Exists(WhitePngPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(WhitePngPath));
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                tex.SetPixels32(px);
                tex.Apply();
                File.WriteAllBytes(WhitePngPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(WhitePngPath, ImportAssetOptions.ForceUpdate);
            }

            var importer = AssetImporter.GetAtPath(WhitePngPath) as TextureImporter;
            if (importer != null && (importer.textureType != TextureImporterType.Sprite ||
                                     importer.spritePixelsPerUnit != 16f ||
                                     importer.filterMode != FilterMode.Point))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(WhitePngPath);
        }

        static void EnsureHubArtImporters()
        {
            AssetDatabase.Refresh();
            ConfigureSpriteFolder(WaterTempleSlicedDir, 16f);
            foreach (var portalDir in ChapterPortalDirs)
            {
                ConfigureSpriteFolder(portalDir + "/idle", 16f);
                ConfigureSpriteFolder(portalDir + "/cleared", 16f);
            }
            ConfigureSpriteFolder(UnderwaterLayersDir, 16f);
            ConfigureSpriteFolder(TheDrownedDir, 16f);
        }

        static void ConfigureSpriteFolder(string folder, float ppu)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder, "*.png"))
            {
                string assetPath = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.Default);
                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;
                if (importer.textureType == TextureImporterType.Sprite &&
                    importer.spriteImportMode == SpriteImportMode.Single &&
                    Mathf.Approximately(importer.spritePixelsPerUnit, ppu) &&
                    importer.filterMode == FilterMode.Point &&
                    importer.textureCompression == TextureImporterCompression.Uncompressed)
                    continue;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = ppu;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
        }

        static void EnsureCamera()
        {
            var cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.transform.position = new Vector3(0, 0, -12);
            cam.transform.rotation = Quaternion.identity;
        }
    }
}
