using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using WaterTurn;

// Editor must already be playing. Replays actual WaterGame actions, without saving test progress.
public static class PlayChapter5
{
    const string ResultPath = "Temp/Chapter5Design/playmode-result.txt";
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly Dictionary<string, int?> Prefs = new Dictionary<string, int?>();
    static readonly List<string> Results = new List<string>();
    static int index, action, firstFrame;
    static string route;
    static double started;
    static bool sawPocket, sawClosed, sawReopened, sawAbsorption;

    public static string Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode first");
        EditorApplication.update -= Tick;
        Results.Clear();
        Prefs.Clear();
        foreach (string key in new[] { "WaterTurn.ChapterProgress.v1", GameSession.ProgressKey,
            "WaterTurn.ChapterClearedMask.v1", "WaterTurn.ChapterKnowledge.v2",
            GameSession.HiddenUnlockedKey, GameSession.HiddenClearedKey, GameSession.HubPearlKey })
            Prefs[key] = PlayerPrefs.HasKey(key) ? (int?)PlayerPrefs.GetInt(key) : null;
        Directory.CreateDirectory(Path.GetDirectoryName(ResultPath));
        File.WriteAllText(ResultPath, "RUNNING\n");
        started = EditorApplication.timeSinceStartup;
        firstFrame = Time.frameCount;
        index = 22;
        Load();
        EditorApplication.update += Tick;
        return "Replaying scenes 23-25; progress will be restored; result: " + ResultPath;
    }

    static void Load()
    {
        action = 0;
        sawPocket = sawClosed = sawReopened = sawAbsorption = false;
        route = Puzzle.Solve(Campaign.Levels[index]);
        SceneManager.LoadScene(LevelManager.SceneName(index));
    }

    static void Tick()
    {
        try
        {
            if (!Application.isPlaying) throw new InvalidOperationException("Play Mode stopped before replay completed");
            if (EditorApplication.timeSinceStartup - started > 90) throw new TimeoutException("Runtime replay did not finish in 90s");
            var definition = UnityEngine.Object.FindFirstObjectByType<LevelDefinition>();
            var game = UnityEngine.Object.FindFirstObjectByType<WaterGame>();
            if (game == null || definition == null || definition.levelIndex != index) return;
            var level = Campaign.Levels[index];
            if (string.Concat(definition.rows) != level.Tiles || definition.levelName != level.Name || definition.hint != level.Hint)
                throw new InvalidOperationException("Scene definition differs from Campaign: " + index);
            var state = (Position)typeof(WaterGame).GetField("position", Private).GetValue(game);
            if (state == null) return;
            if ((bool)typeof(WaterGame).GetField("dying", Private).GetValue(game))
                throw new InvalidOperationException("Fish died in scene " + (index + 1));
            int pocket = index == 24 ? 5 * level.Width + 8 : (index == 21 ? level.Width + 4 : -1);
            if (pocket >= 0) sawPocket |= state.Water.Contains(pocket);
            sawClosed |= !state.Gate;
            sawReopened |= sawClosed && state.Gate;
            sawAbsorption |= state.Water.Any(w => w < 0);
            if ((bool)typeof(WaterGame).GetField("won", Private).GetValue(game))
            {
                game.StopAllCoroutines(); // Keep the clear card from navigating before the probe records the result.
                if (action != route.Length || !Puzzle.Won(level, state))
                    throw new InvalidOperationException("Incomplete route in scene " + (index + 1));
                if (pocket >= 0 && !sawPocket)
                    throw new InvalidOperationException("Missing pocket use in scene " + (index + 1));
                if (index >= 23 && (!sawClosed || !sawReopened))
                    throw new InvalidOperationException("Gate did not close and reopen");
                if (index >= 23 && !sawAbsorption)
                    throw new InvalidOperationException("Sponge did not absorb water");
                Results.Add("PASS " + (index + 1) + " " + level.Name + ": " + action + " actions; pocket=" + sawPocket +
                    "; gateCycle=" + sawReopened + "; absorbed=" + sawAbsorption + "; won=True");
                File.WriteAllText(ResultPath, "RUNNING\n" + string.Join("\n", Results));
                if (++index <= 24) { Load(); return; }
                if (Time.frameCount <= firstFrame) throw new InvalidOperationException("Player frames did not advance");
                Finish("PASS\n" + string.Join("\n", Results) + "\nFrames advanced: " + (Time.frameCount - firstFrame));
                return;
            }
            if ((bool)typeof(WaterGame).GetField("busy", Private).GetValue(game)) return;
            if (action >= route.Length) throw new InvalidOperationException("Route finished without winning");
            var playMethod = typeof(WaterGame).GetMethod("Play", Private);
            var playParams = playMethod.GetParameters();
            object[] playArgs = playParams.Length == 1
                ? new object[] { (Move)(route[action++] - '0') }
                : new object[] { (Move)(route[action++] - '0'), Enum.ToObject(playParams[1].ParameterType, 0) };
            playMethod.Invoke(game, playArgs);
        }
        catch (Exception e) { Finish("FAIL\n" + string.Join("\n", Results) + "\n" + e); }
    }

    static void Finish(string result)
    {
        EditorApplication.update -= Tick;
        foreach (var item in Prefs)
            if (item.Value.HasValue) PlayerPrefs.SetInt(item.Key, item.Value.Value);
            else PlayerPrefs.DeleteKey(item.Key);
        PlayerPrefs.Save();
        File.WriteAllText(ResultPath, result + "\nPlayerPrefs restored.\n");
    }
}
