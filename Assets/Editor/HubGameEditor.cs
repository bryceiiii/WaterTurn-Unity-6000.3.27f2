using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using WaterTurn;

[CustomEditor(typeof(HubGame))]
public sealed class HubGameEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space(10);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField("隐藏关调试（EX · 金色海草）", EditorStyles.boldLabel);

        bool unlocked = GameSession.HiddenUnlocked;
        EditorGUILayout.LabelField("当前状态", unlocked ? "已解锁（觉醒态）" : "未解锁（沉睡态）");

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("解锁隐藏关", GUILayout.Height(28)))
        {
            ApplyHiddenDebugState(true);
        }
        if (GUILayout.Button("恢复锁定", GUILayout.Height(28)))
        {
            ApplyHiddenDebugState(false);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.HelpBox(
            Application.isPlaying
                ? "运行中点击会立即重载当前大厅场景，直接预览金色海草的沉睡/觉醒效果。"
                : "编辑模式下点击会写入本地调试状态，下次运行大厅时立即生效。",
            MessageType.Info);
        EditorGUILayout.EndVertical();
    }

    static void ApplyHiddenDebugState(bool unlocked)
    {
        GameSession.DebugSetHiddenUnlocked(unlocked);
        if (Application.isPlaying)
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
}
