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
        public const string TutorialScene = "Tutorial";
        public const int TutorialLevelIndex = -1;
        public static int TutorialCount => Campaign.Tutorials.Length;

        public static bool IsTutorialLevel(int levelIndex) =>
            levelIndex <= -1 && levelIndex >= -TutorialCount;

        public static int TutorialStepOf(int levelIndex) =>
            IsTutorialLevel(levelIndex) ? -1 - levelIndex : -1;

        public static int TutorialLevelIndexAt(int step) =>
            -1 - Mathf.Clamp(step, 0, TutorialCount - 1);

        public static string TutorialSceneName(int step) =>
            step <= 0 ? TutorialScene : "Tutorial_" + (step + 1).ToString("00");

        public static bool IsTutorialSceneName(string sceneName)
        {
            for (int i = 0; i < TutorialCount; i++)
                if (sceneName == TutorialSceneName(i)) return true;
            return false;
        }

        public static void EnterTutorial(int step = 0)
        {
            if (!PlayerPrefs.HasKey(TutorialVisitedKey))
            {
                PlayerPrefs.SetInt(TutorialVisitedKey, 1);
                PlayerPrefs.Save();
            }
            SceneManager.LoadScene(TutorialSceneName(Mathf.Clamp(step, 0, TutorialCount - 1)));
        }
        public const string ProgressKey = "WaterTurn.ChapterProgress.v2";
        // 正式关在重排之后仍写入 v1，读取时保留两处已记录的进度。
        const string LegacyProgressKey = "WaterTurn.ChapterProgress.v1";
        static bool inPalaceRun;
        public static int PalaceLevelsCleared { get; private set; }
        public const string HiddenUnlockedKey = "WaterTurn.HiddenUnlocked.v2";
        const string LegacyHiddenUnlockedKey = "WaterTurn.HiddenUnlocked.v1";
        const string HiddenDebugForceLockKey = "WaterTurn.HiddenDebugForceLock.v1";
        public const string HiddenClearedKey = "WaterTurn.HiddenCleared.v1";
        public const string HubPearlKey = "WaterTurn.HubPearl.v1";
        internal const string HubControlsSeenKey = "WaterTurn.HubControlsSeen.v1";
        internal const string RestartTutorialSeenKey = "WaterTurn.RestartTutorialSeen.v1";
        internal const string SeenMechanismsKey = "WaterTurn.SeenMechanisms.v1";
        internal const string HintCalloutSeenKey = "WaterTurn.HintCalloutSeen.v1";
        const string KnowledgeKey = "WaterTurn.ChapterKnowledge.v2";
        const string ChapterClearedMaskKey = "WaterTurn.ChapterClearedMask.v1";
        const string TutorialCompletedKey = "WaterTurn.TutorialCompleted.v1";
        const string TutorialStepsKey = "WaterTurn.TutorialSteps.v1";
        const string TutorialVisitedKey = "WaterTurn.TutorialVisited.v1";
        const string OpeningSeenKey = "WaterTurn.OpeningSeen.v1";
        const string TutorialReturnCueSeenKey = "WaterTurn.TutorialReturnCueSeen.v1";
        const string PalaceLevelMaskKey = "WaterTurn.PalaceLevelMask.v1";
        const string LevelBestBeadsPrefix = "WaterTurn.LevelBestBeads.v1.";
        const string LevelBestMovesPrefix = "WaterTurn.LevelBestMoves.v1.";
        const string ReviewerModeKey = "WaterTurn.ReviewerMode.v1";

        static bool reviewerModeSession;
        static bool reviewerModeInitialized;
        static bool skipIntroFromUrl;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InitializeRuntimeFlags()
        {
            reviewerModeInitialized = true;
            bool urlReview = WebRuntimeBridge.HasUrlFlag("review") || WebRuntimeBridge.HasUrlFlag("reviewer");
            skipIntroFromUrl = WebRuntimeBridge.HasUrlFlag("skipintro");
            if (urlReview)
                reviewerModeSession = true;
            else
                reviewerModeSession = PlayerPrefs.GetInt(ReviewerModeKey, 0) == 1;

            WebRuntimeBridge.NotifyReviewerMode(reviewerModeSession);
        }

        public static bool ReviewerMode
        {
            get
            {
                if (!reviewerModeInitialized) InitializeRuntimeFlags();
                return reviewerModeSession;
            }
        }

        public static void SetReviewerMode(bool enabled)
        {
            reviewerModeInitialized = true;
            reviewerModeSession = enabled;
            if (enabled) PlayerPrefs.SetInt(ReviewerModeKey, 1);
            else PlayerPrefs.DeleteKey(ReviewerModeKey);
            PlayerPrefs.Save();
            WebRuntimeBridge.NotifyReviewerMode(enabled);
        }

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

        public static int LevelsCleared =>
            Mathf.Clamp(Mathf.Max(PlayerPrefs.GetInt(ProgressKey, 0), PlayerPrefs.GetInt(LegacyProgressKey, 0)),
                0, Campaign.VisibleLevels);

        internal static void RecordLevelClear(int level)
        {
            if (level < 0 || level >= Campaign.VisibleLevels) return;
            PlayerPrefs.SetInt(PalaceLevelMaskKey, PlayerPrefs.GetInt(PalaceLevelMaskKey) | (1 << level));
            if (level == LevelsCleared)
                PlayerPrefs.SetInt(ProgressKey, level + 1);
        }

        public static int GetLevelBestBeads(int level)
        {
            if (level < 0 || level >= Campaign.Levels.Length) return 0;
            return Mathf.Clamp(PlayerPrefs.GetInt(LevelBestBeadsPrefix + level, 0), 0, 3);
        }

        public static int GetLevelBestMoves(int level)
        {
            if (level < 0 || level >= Campaign.Levels.Length) return 0;
            return Mathf.Max(0, PlayerPrefs.GetInt(LevelBestMovesPrefix + level, 0));
        }

        public static bool RecordLevelRating(int level, int beads, int moves, out int bestBeads, out int bestMoves)
        {
            beads = Mathf.Clamp(beads, 1, 3);
            moves = Mathf.Max(1, moves);
            if (level < 0 || level >= Campaign.Levels.Length)
            {
                bestBeads = beads;
                bestMoves = moves;
                return false;
            }

            int prevBeads = GetLevelBestBeads(level);
            int prevMoves = GetLevelBestMoves(level);
            bestBeads = Mathf.Max(prevBeads, beads);
            bestMoves = prevMoves > 0 ? Mathf.Min(prevMoves, moves) : moves;
            bool isNewRecord = prevBeads == 0 || beads > prevBeads || (prevMoves > 0 && moves < prevMoves);

            if (bestBeads != prevBeads)
                PlayerPrefs.SetInt(LevelBestBeadsPrefix + level, bestBeads);
            if (bestMoves != prevMoves)
                PlayerPrefs.SetInt(LevelBestMovesPrefix + level, bestMoves);
            PlayerPrefs.Save();
            return isNewRecord;
        }

        internal static int TutorialStepsCleared => NeedsTutorial
            ? Mathf.Clamp(PlayerPrefs.GetInt(TutorialStepsKey), 0, TutorialCount) : TutorialCount;

        internal static bool HasVisitedTutorial => ReviewerMode || TutorialStepsCleared > 0 ||
            PlayerPrefs.GetInt(TutorialVisitedKey) == 1;

        internal static void RecordTutorialStepClear(int step)
        {
            if (step != TutorialStepsCleared) return;
            PlayerPrefs.SetInt(TutorialStepsKey, step + 1);
            PlayerPrefs.Save();
        }

        internal static int PalaceStepCount(int chapter) =>
            chapter < 0 ? TutorialCount : Campaign.LevelsPerChapter;

        internal static bool IsPalaceStepCleared(int chapter, int step)
        {
            if (chapter < 0) return step < TutorialStepsCleared;
            int level = chapter * Campaign.LevelsPerChapter + step;
            return IsChapterCleared(chapter) || level < LevelsCleared ||
                (PlayerPrefs.GetInt(PalaceLevelMaskKey) & (1 << level)) != 0;
        }

        internal static bool IsPalaceStepUnlocked(int chapter, int step) =>
            step >= 0 && step < PalaceStepCount(chapter) &&
            (ReviewerMode || step == 0 || IsPalaceStepCleared(chapter, step) ||
                IsPalaceStepCleared(chapter, step - 1));

        public static bool NeedsTutorial =>
            !ReviewerMode && LevelsCleared == 0 && PlayerPrefs.GetInt(TutorialCompletedKey, 0) == 0;

        public static bool NeedsOpening =>
            !skipIntroFromUrl && PlayerPrefs.GetInt(OpeningSeenKey, 0) == 0 && LevelsCleared == 0 && !HasVisitedTutorial;

        public static void MarkOpeningSeen()
        {
            PlayerPrefs.SetInt(OpeningSeenKey, 1);
            PlayerPrefs.Save();
        }

        public static bool NeedsTutorialReturnCue =>
            !NeedsTutorial && LevelsCleared == 0 && PlayerPrefs.GetInt(TutorialReturnCueSeenKey, 0) == 0;

        public static void MarkTutorialReturnCueSeen()
        {
            PlayerPrefs.SetInt(TutorialReturnCueSeenKey, 1);
            PlayerPrefs.Save();
        }

        public static void CompleteTutorial()
        {
            PlayerPrefs.SetInt(TutorialCompletedKey, 1);
            PlayerPrefs.Save();
        }

        public static void ResetProgress()
        {
            PlayerPrefs.DeleteKey(TutorialCompletedKey);
            PlayerPrefs.DeleteKey(TutorialStepsKey);
            PlayerPrefs.DeleteKey(TutorialVisitedKey);
            PlayerPrefs.DeleteKey(OpeningSeenKey);
            PlayerPrefs.DeleteKey(TutorialReturnCueSeenKey);
            PlayerPrefs.DeleteKey(PalaceLevelMaskKey);
            PlayerPrefs.DeleteKey(ProgressKey);
            PlayerPrefs.DeleteKey(LegacyProgressKey);
            PlayerPrefs.DeleteKey(KnowledgeKey);
            PlayerPrefs.DeleteKey(ChapterClearedMaskKey);
            PlayerPrefs.DeleteKey(HiddenUnlockedKey);
            PlayerPrefs.DeleteKey(LegacyHiddenUnlockedKey);
            PlayerPrefs.DeleteKey(HiddenDebugForceLockKey);
            PlayerPrefs.DeleteKey(HiddenClearedKey);
            PlayerPrefs.DeleteKey(HubPearlKey);
            PlayerPrefs.DeleteKey(HubControlsSeenKey);
            PlayerPrefs.DeleteKey(RestartTutorialSeenKey);
            PlayerPrefs.DeleteKey(SeenMechanismsKey);
            PlayerPrefs.DeleteKey(HintCalloutSeenKey);
            for (int i = 0; i < Campaign.Levels.Length; i++)
            {
                PlayerPrefs.DeleteKey(LevelBestBeadsPrefix + i);
                PlayerPrefs.DeleteKey(LevelBestMovesPrefix + i);
            }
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
            ReviewerMode ||
            chapter >= Campaign.VisibleLevels / Campaign.LevelsPerChapter ||
            LevelsCleared > chapter * Campaign.LevelsPerChapter ||
            (PlayerPrefs.GetInt(KnowledgeKey, 0) & (1 << chapter)) != 0;

        public static void RecordChapterKnowledge(int chapter)
        {
            PlayerPrefs.SetInt(KnowledgeKey, PlayerPrefs.GetInt(KnowledgeKey, 0) | (1 << chapter));
            PlayerPrefs.Save();
        }

        public static bool AllMainLevelsCleared
        {
            get
            {
                if (LevelsCleared >= Campaign.VisibleLevels) return true;
                for (int chapter = 0; chapter < 5; chapter++)
                    if (!IsChapterCleared(chapter)) return false;
                return true;
            }
        }

        public static bool HiddenUnlocked =>
            PlayerPrefs.GetInt(HiddenDebugForceLockKey, 0) == 0 &&
            (ReviewerMode || AllMainLevelsCleared || PlayerPrefs.GetInt(HiddenUnlockedKey, 0) == 1);

        public static void DebugSetHiddenUnlocked(bool unlocked)
        {
            if (unlocked)
            {
                PlayerPrefs.DeleteKey(HiddenDebugForceLockKey);
                PlayerPrefs.SetInt(HiddenUnlockedKey, 1);
            }
            else
            {
                PlayerPrefs.DeleteKey(HiddenUnlockedKey);
                PlayerPrefs.SetInt(HiddenDebugForceLockKey, 1);
            }
            PlayerPrefs.Save();
        }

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
