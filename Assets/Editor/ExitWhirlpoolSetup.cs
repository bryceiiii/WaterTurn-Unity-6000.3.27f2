using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace WaterTurn.EditorTools
{
    public static class ExitWhirlpoolSetup
    {
        const string PrefabPath = "Assets/Prefabs/Board/Prop_Exit.prefab";
        const string FirstFramePath = "Assets/Resources/Art/Exit/exit_1.png";

        [MenuItem("WaterTurn/Apply Exit Whirlpool Prefab", false, 45)]
        public static void Apply()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset("Assets/Resources/Art/Exit",
                ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(FirstFramePath);
            if (sprite == null)
            {
                Debug.LogError("WaterTurn: 找不到出口首帧精灵 " + FirstFramePath);
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var image = root.GetComponent<Image>();
                if (image != null)
                {
                    image.sprite = sprite;
                    image.color = ExitWhirlpoolView.BoardTint;
                    image.preserveAspect = true;
                }

                if (root.GetComponent<ExitWhirlpoolView>() == null)
                    root.AddComponent<ExitWhirlpoolView>();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("WaterTurn: 已更新 Prop_Exit.prefab 为无边框漩涡动画。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
