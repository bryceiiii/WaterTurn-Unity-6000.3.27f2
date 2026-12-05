using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterTurn
{
    /// <summary>
    /// Progress that has to survive a scene load. Each level is now its own
    /// scene, so this only carries PlayerPrefs progress and the scene routes.
    /// </summary>
    public static class GameSession
    {
        public const string HubScene = "WaterTurnHub";
        // v2：关卡从「5 章 × 4 关」重排成「5 章 × 5 关」，旧的“已通关数”不再对应同一关，
        // 所以换键名让进度归零重来。第 2 章内部后来又调过一次顺序（06 单向阀 / 07 传送门 / 08 栅栏），
        // 那次只挪了 3 关的位置、没有改总数，已打到第 2 章的存档最多是重玩一关，所以没有再清进度。
        // 章节知识位（KnowledgeKey）含义没变——还是 5 章——所以继续用 v2。
        public const string ProgressKey = "WaterTurn.ChapterProgress.v2";
        static bool inPalaceRun;
        public static int PalaceLevelsCleared { get; private set; }
        public const string HiddenUnlockedKey = "WaterTurn.HiddenUnlocked.v1";
        public const string HiddenClearedKey = "WaterTurn.HiddenCleared.v1";
        public const string HubPearlKey = "WaterTurn.HubPearl.v1";
        internal const string HubControlsSeenKey = "WaterTurn.HubControlsSeen.v1";
        internal const string RestartTutorialSeenKey = "WaterTurn.RestartTutorialSeen.v1";
        internal const string SeenMechanismsKey = "WaterTurn.SeenMechanisms.v1";
        internal const string HintCalloutSeenKey = "WaterTurn.HintCalloutSeen.v1";
        const string KnowledgeKey = "WaterTurn.ChapterKnowledge.v2";
        const string ChapterClearedMaskKey = "WaterTurn.ChapterClearedMask.v1";

        public static bool IsChapterCleared(int chapter)
        {
            if (chapter < 0 || chapter >= 5) return false;
            return (PlayerPrefs.GetInt(ChapterClearedMaskKey, 0) & (1 << chapter)) != 0 ||
                   LevelsCleared >= (chapter + 1) * Campaign.LevelsPerChapter;
        }

        public static void MarkChapterCleared(int chapter)
        {
            if (chapter < 0 || chapter >= 5) return;
            int mask = PlayerPrefs.GetInt(ChapterClearedMaskKey, 0) | (1 << chapter);
            PlayerPrefs.SetInt(ChapterClearedMaskKey, mask);
            PlayerPrefs.Save();
        }

        /// <summary>Last level requested, for anything that needs to log or resume it.</summary>
        public static int StartLevel = -1;

        /// <summary>
        /// Level that was just cleared, read once by the hub when it loads so it
        /// can play the right reveal. Reset to -1 as soon as the hub consumes it.
        /// </summary>
        public static int LastCompletedLevel = -1;

        public static int LevelsCleared => PlayerPrefs.GetInt(ProgressKey, 0);

        public static void ResetProgress()
        {
            PlayerPrefs.DeleteKey(ProgressKey);
            PlayerPrefs.DeleteKey(KnowledgeKey);
            PlayerPrefs.DeleteKey(ChapterClearedMaskKey);
            PlayerPrefs.DeleteKey(HiddenUnlockedKey);
            PlayerPrefs.DeleteKey(HiddenClearedKey);
            PlayerPrefs.DeleteKey(HubPearlKey);
            PlayerPrefs.DeleteKey(HubControlsSeenKey);
            PlayerPrefs.DeleteKey(RestartTutorialSeenKey);
            PlayerPrefs.DeleteKey(SeenMechanismsKey);
            PlayerPrefs.DeleteKey(HintCalloutSeenKey);
            HubProgress.ClearProgress();
            PlayerPrefs.Save();

            StartLevel = LastCompletedLevel = ReturnLevel = ReturnChapter = -1;
            RestartPalaceRoute();
            EndChapterRun();
        }
        public static int CurrentPalace => PalaceLevelsCleared == Campaign.VisibleLevels
            ? -1 : Campaign.Chapter(PalaceLevelsCleared);

        public static bool InPalaceRun => inPalaceRun;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void RestartPalaceRoute()
        {
            inPalaceRun = false;
            PalaceLevelsCleared = 0;
        }

        public static void BeginPalaceRun(int level) =>
            inPalaceRun = level == PalaceLevelsCleared && level < Campaign.VisibleLevels;

        public static void RecordPalaceClear(int level)
        {
            if (inPalaceRun && level == PalaceLevelsCleared && level < Campaign.VisibleLevels)
                PalaceLevelsCleared = level + 1;
        }

        public static bool HasChapterKnowledge(int chapter) =>
            chapter >= Campaign.VisibleLevels / Campaign.LevelsPerChapter ||
            LevelsCleared > chapter * Campaign.LevelsPerChapter ||
            (PlayerPrefs.GetInt(KnowledgeKey, 0) & (1 << chapter)) != 0;

        public static void RecordChapterKnowledge(int chapter)
        {
            PlayerPrefs.SetInt(KnowledgeKey, PlayerPrefs.GetInt(KnowledgeKey, 0) | (1 << chapter));
            PlayerPrefs.Save();
        }

        public static bool HiddenUnlocked =>
            PlayerPrefs.GetInt(HiddenUnlockedKey, 0) == 1 || LevelsCleared >= 1;

        public static bool HiddenCleared => PlayerPrefs.GetInt(HiddenClearedKey, 0) == 1;

        public static bool HubPearlTaken =>
            PlayerPrefs.GetInt(HubPearlKey, 0) == 1 || LevelsCleared >= 1;

        public static void EnterLevel(int level)
        {
            StartLevel = Mathf.Clamp(level, 0, Campaign.Levels.Length - 1);
            SceneManager.LoadScene(LevelManager.SceneName(StartLevel));
        }

        /// <summary>
        /// Level the fish just left. The hub reads this once and places the fish
        /// beside that level's shrine instead of the central start pool. -1 means
        /// "no level context" (fresh boot), which uses the start pool.
        /// </summary>
        public static int ReturnLevel = -1;

        /// <summary>
        /// Chapter whose pearl launched the current level chain. The hub reads
        /// this once on return and places the fish by that chapter's door.
        /// </summary>
        public static int ReturnChapter = -1;

        public static bool InChapterRun { get; private set; }
        public static int ChapterRunChapter { get; private set; } = -1;

        public static void EnterHub(int fromLevel = -1)
        {
            inPalaceRun = false;
            ReturnLevel = fromLevel;
            if (InChapterRun && fromLevel >= 0)
                ReturnChapter = Mathf.Clamp(fromLevel / Campaign.LevelsPerChapter, 0, 4);
            EndChapterRun();
            SceneManager.LoadScene(HubScene);
        }

        public static int ConsumeReturnChapter()
        {
            int chapter = ReturnChapter;
            ReturnChapter = -1;
            return chapter;
        }

        public static int BeginHubChapter(int chapter)
        {
            inPalaceRun = false;
            chapter = Mathf.Clamp(chapter, 0, 4);
            RecordChapterKnowledge(chapter);
            InChapterRun = true;
            ChapterRunChapter = chapter;
            ReturnChapter = chapter;
            return chapter * Campaign.LevelsPerChapter;
        }

        public static int BeginChapterRun(int chapter)
        {
            inPalaceRun = false;
            chapter = Mathf.Clamp(chapter, 0, 4);
            InChapterRun = true;
            ChapterRunChapter = chapter;
            ReturnChapter = chapter;
            return HubProgress.ChapterStartLevel(chapter);
        }

        public static int NextChapterLevel(int level)
        {
            if (!InChapterRun || ChapterRunChapter < 0) return -1;
            int first = ChapterRunChapter * Campaign.LevelsPerChapter;
            int last = Mathf.Min(first + Campaign.LevelsPerChapter - 1, Campaign.VisibleLevels - 1);
            return level >= first && level < last ? level + 1 : -1;
        }

        public static void EndChapterRun()
        {
            InChapterRun = false;
            ChapterRunChapter = -1;
        }

        // ------------------------------------------------------- chapter chain

        /// <summary>Continue within the current chapter, or return to the map at its end.</summary>
        public static int NextLevelAfterClear(int level)
        {
            if (level < 0 || level >= Campaign.VisibleLevels - 1) return -1;
            if (inPalaceRun && level + 1 != PalaceLevelsCleared) return -1;
            int chapter = Campaign.Chapter(level);
            if (Campaign.Chapter(level + 1) != chapter) return -1;
            return level + 1;
        }
    }
}
