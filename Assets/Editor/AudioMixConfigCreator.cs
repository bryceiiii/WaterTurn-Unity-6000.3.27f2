using System.IO;
using UnityEditor;
using UnityEngine;
using WaterTurn;

namespace WaterTurnEditor
{
    [InitializeOnLoad]
    internal static class AudioMixConfigCreator
    {
        const string AssetPath = "Assets/Resources/Audio/AudioMixConfig.asset";

        static AudioMixConfigCreator()
        {
            EditorApplication.delayCall += EnsureAssetExists;
        }

        static void EnsureAssetExists()
        {
            if (AssetDatabase.LoadAssetAtPath<AudioMixConfig>(AssetPath) != null)
                return;

            string dir = Path.GetDirectoryName(AssetPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var asset = ScriptableObject.CreateInstance<AudioMixConfig>();
            AssetDatabase.CreateAsset(asset, AssetPath);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("WaterTurn/Audio/Select Mix Config", false, 80)]
        public static void SelectMixConfig()
        {
            EnsureAssetExists();
            var asset = AssetDatabase.LoadAssetAtPath<AudioMixConfig>(AssetPath);
            if (asset == null) return;
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}
