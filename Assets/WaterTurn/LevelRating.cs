using System;
using System.Collections.Generic;

namespace WaterTurn
{
    public readonly struct LevelRatingResult
    {
        public readonly int Beads;
        public readonly int Moves;
        public readonly int Hints;
        public readonly int ParMoves;
        public readonly int ExcellentMoves;
        public readonly int GoodMoves;
        public readonly int ExcellentHints;
        public readonly int GoodHints;

        public LevelRatingResult(
            int beads,
            int moves,
            int hints,
            int parMoves,
            int excellentMoves,
            int goodMoves,
            int excellentHints,
            int goodHints)
        {
            Beads = beads;
            Moves = moves;
            Hints = hints;
            ParMoves = parMoves;
            ExcellentMoves = excellentMoves;
            GoodMoves = goodMoves;
            ExcellentHints = excellentHints;
            GoodHints = goodHints;
        }
    }

    /// <summary>
    /// Computes 1–3 tide-pearl level ratings from net move count and live-solver hint count.
    /// Par values are precomputed from <see cref="Puzzle.Solve"/> for all 25 campaign levels + EX 26.
    /// </summary>
    public static class LevelRating
    {
        // Exact BFS shortest-path lengths for Campaign.Levels[0..25] (verified against all Level_01..26 scenes).
        static readonly int[] CampaignParMoves =
        {
            // Ch 01 (01-05)
            3, 4, 7, 9, 22,
            // Ch 02 (06-10)
            5, 10, 12, 9, 10,
            // Ch 03 (11-15)
            5, 5, 8, 10, 12,
            // Ch 04 (16-20)
            15, 16, 11, 6, 14,
            // Ch 05 (21-25)
            9, 12, 34, 39, 44,
            // EX (26)
            29,
        };

        // Optional per-level manual step threshold overrides: levelIndex -> (excellentMoves, goodMoves).
        static readonly Dictionary<int, (int excellent, int good)> ThresholdOverrides =
            new Dictionary<int, (int, int)>();

        // Optional per-level manual hint threshold overrides: levelIndex -> (excellentHints, goodHints).
        static readonly Dictionary<int, (int excellent, int good)> HintOverrides =
            new Dictionary<int, (int, int)>();

        public static int GetParMoves(int levelIndex, Level level = null)
        {
            if (levelIndex >= 0 && levelIndex < CampaignParMoves.Length)
                return CampaignParMoves[levelIndex];
            if (level != null)
            {
                string route = Puzzle.Solve(level);
                if (!string.IsNullOrEmpty(route))
                    return route.Length;
            }
            return 1;
        }

        public static int GetExcellentMoves(int levelIndex, int parMoves)
        {
            if (ThresholdOverrides.TryGetValue(levelIndex, out var custom))
                return Math.Max(1, custom.excellent);
            int par = Math.Max(1, parMoves);
            return par <= 6 ? par : par + (par * 15) / 100;
        }

        public static int GetGoodMoves(int levelIndex, int parMoves)
        {
            if (ThresholdOverrides.TryGetValue(levelIndex, out var custom))
                return Math.Max(GetExcellentMoves(levelIndex, parMoves), custom.good);
            int par = Math.Max(1, parMoves);
            int scaled = (par * 3 + 1) / 2; // ceil(par * 1.5)
            return Math.Max(par + 2, scaled);
        }

        public static int GetExcellentHints(int levelIndex, int parMoves)
        {
            if (HintOverrides.TryGetValue(levelIndex, out var custom))
                return Math.Max(0, custom.excellent);
            if (parMoves <= 10) return 0;
            if (parMoves <= 20) return 1;
            return 2;
        }

        public static int GetGoodHints(int levelIndex, int parMoves)
        {
            if (HintOverrides.TryGetValue(levelIndex, out var custom))
                return Math.Max(GetExcellentHints(levelIndex, parMoves), custom.good);
            if (parMoves <= 10) return 2;
            if (parMoves <= 20) return 3;
            return 5;
        }

        public static LevelRatingResult Evaluate(int levelIndex, Level level, int moves, int hints)
        {
            int safeMoves = Math.Max(1, moves);
            int safeHints = Math.Max(0, hints);
            int par = GetParMoves(levelIndex, level);
            int excellent = GetExcellentMoves(levelIndex, par);
            int good = GetGoodMoves(levelIndex, par);
            int excellentHints = GetExcellentHints(levelIndex, par);
            int goodHints = GetGoodHints(levelIndex, par);

            int beads;
            if (safeHints <= excellentHints && safeMoves <= excellent)
                beads = 3;
            else if (safeHints <= goodHints && safeMoves <= good)
                beads = 2;
            else
                beads = 1;

            return new LevelRatingResult(beads, safeMoves, safeHints, par, excellent, good, excellentHints, goodHints);
        }
    }
}
