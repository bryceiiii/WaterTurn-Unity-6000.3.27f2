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
        public const string ProgressKey = "WaterTurn.ChapterProgress.v1";
        const string PalaceProgressKey = "WaterTurn.PalaceProgress.v1";
        static bool inPalaceRun;
        public const string HiddenUnlockedKey = "WaterTurn.HiddenUnlocked.v1";
        public const string HiddenClearedKey = "WaterTurn.HiddenCleared.v1";
        public const string HubPearlKey = "WaterTurn.HubPearl.v1";
        const string KnowledgeKey = "WaterTurn.ChapterKnowledge.v2";

        /// <summary>Last level requested, for anything that needs to log or resume it.</summary>
        public static int StartLevel = -1;

        /// <summary>
        /// Level that was just cleared, read once by the hub when it loads so it
        /// can play the right reveal. Reset to -1 as soon as the hub consumes it.
        /// </summary>
        public static int LastCompletedLevel = -1;

        public static int LevelsCleared => Mathf.Clamp(PlayerPrefs.GetInt(ProgressKey, 0), 0, Campaign.VisibleLevels);

        public static int PalaceLevelsCleared =>
            Mathf.Clamp(PlayerPrefs.GetInt(PalaceProgressKey, 0), 0, Campaign.VisibleLevels);

        public static int CurrentPalace => PalaceForProgress(PalaceLevelsCleared);

        public static void BeginPalaceRun(int level)
        {
            inPalaceRun = level >= 0 && level < Campaign.VisibleLevels && level == PalaceLevelsCleared;
        }

        public static int PalaceForProgress(int cleared) => cleared >= Campaign.VisibleLevels
            ? -1 : Campaign.Chapter(Mathf.Max(0, cleared));

        public static void RecordCampaignLevelCleared(int level)
        {
            if (FromJellyRun || level < 0 || level >= Campaign.VisibleLevels) return;
            if (level == LevelsCleared) PlayerPrefs.SetInt(ProgressKey, level + 1);
            if (inPalaceRun && level == PalaceLevelsCleared) PlayerPrefs.SetInt(PalaceProgressKey, level + 1);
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
                ReturnChapter = Mathf.Clamp(fromLevel / 4, 0, 4);
            EndChapterRun();
            SceneManager.LoadScene(HubScene);
        }

        public static int ConsumeReturnChapter()
        {
<<<<<<< Updated upstream
            int chapter = ReturnChapter;
            ReturnChapter = -1;
            return chapter;
=======
<<<<<<< HEAD
            inPalaceRun = false;
            ReturnEntrance = entrance;
            FromJellyRun = false;
            InJellyRunChain = false;
            ChainChapter = -1;
            ChainLevel = -1;
            SceneManager.LoadScene(JellyRunScene);
=======
            int chapter = ReturnChapter;
            ReturnChapter = -1;
            return chapter;
>>>>>>> 7e9b031d0c80c1f30aaed9112507664c0fd91e50
>>>>>>> Stashed changes
        }

        public static int BeginChapterRun(int chapter)
        {
            chapter = Mathf.Clamp(chapter, 0, 4);
            InChapterRun = true;
            ChapterRunChapter = chapter;
            ReturnChapter = chapter;
            return HubProgress.ChapterStartLevel(chapter);
        }

        public static int NextChapterLevel(int level)
        {
            if (!InChapterRun || ChapterRunChapter < 0) return -1;
            int first = ChapterRunChapter * 4;
            int last = Mathf.Min(first + 3, Campaign.VisibleLevels - 1);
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
            int chapter = Campaign.Chapter(level);
            if (Campaign.Chapter(level + 1) != chapter) return -1;
            return level + 1;
        }
    }
}
