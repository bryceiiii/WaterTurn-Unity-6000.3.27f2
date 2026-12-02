using System;
using System.Linq;
using System.Text;
using WaterTurn;

// Run in the Editor: unity command script run --file AgentScripts/VerifyChapter5.cs --entry VerifyChapter5.Run
public static class VerifyChapter5
{
    public static string Run()
    {
        var report = new StringBuilder();
        VerifyInverseGate();
        report.AppendLine("PASS: closed inverse gate blocks water; open inverse gate passes water; stone gate still only stops fish.");
        for (int index = 20; index <= 24; index++)
        {
            var level = Campaign.Levels[index];
            string route = Puzzle.Solve(level);
            Require(route != null, level.Name + " must be solvable");
            if (index >= 22)
                Require(route.Length == new[] { 14, 16, 19 }[index - 22], level.Name + " shortest route changed");
            report.AppendLine((index + 1) + " " + level.Name + ": " + route.Length + " actions, " +
                route.Count(c => c == '4' || c == '5') + " turns; " + Pretty(route));
            if (index < 22) continue;
            for (int cell = 0; cell < level.Tiles.Length; cell++)
                if (level.Tiles[cell] == 'M') MustFail(Edit(level, cell, '#'), "block water bridge", report);
            if (index == 24)
            {
                MustFail(Edit(level, 8, 5, '#'), "fill exit pocket (8,5)", report);
                MustFail(Edit(level, 8, 3, '#'), "disable sponge absorption (retain blocked tile)", report);
                MustFail(Edit(level, 4, 3, '.'), "remove middle spring", report);
                MustFail(Edit(level, 6, 2, '.'), "remove receiving water that is later absorbed", report);
                MustFail(Edit(level, 9, 2, '.'), "remove pocket water", report);
                MustFail(Edit(level, 7, 4, '.'), "remove final carrier water", report);
                MustFail(Edit(level, 2, 5, '.'), "remove departure stopper water", report);
                VerifySpongeSequence(level, route, report);
                continue;
            }
            MustFail(Edit(level, 4, 1, '#'), "fill exit pocket (4,1)", report);
            MustFail(Edit(level, 5, 4, '.'), "remove first receiving water", report);
            MustFail(Edit(level, 6, 4, '.'), "remove second receiving water", report);
            if (index == 22)
                MustFail(Edit(level, 2, 3, '.'), "remove spring", report);
            else
            {
                MustFail(Edit(level, 2, 2, '.'), "disable timed button", report);
                MustFail(Edit(level, 1, 5, '.'), "remove button water", report);
            }
        }
        return report.ToString();
    }

    static void VerifySpongeSequence(Level level, string route, StringBuilder report)
    {
        var states = new System.Collections.Generic.List<Position> { Puzzle.Begin(level) };
        foreach (char move in route)
            states.Add(Puzzle.Apply(level, states.Last(), (Move)(move - '0'), out _));
        Require(states.All(p => p != null && !Puzzle.OnGate(level, p)), "route must be safe");
        Require(states[0].Water.All(w => w >= 0), "no water may be absorbed at start");
        int arrived = states.FindIndex(p => p.Fish % level.Width >= 6);
        int absorbed = states.FindIndex(p => p.Water.Any(w => w < 0));
        Require(arrived > 0 && absorbed > arrived, "absorption must follow second bridge transit");
        int helper = Array.FindIndex(states[absorbed].Water, w => w < 0);
        Require(states[arrived].Rider == helper && states[absorbed].Rider != helper,
            "fish must leave the receiving water before it is absorbed");
        bool stoppedAnotherWater = false;
        for (int i = 1; i < arrived; i++)
        {
            if (route[i - 1] != '4' && route[i - 1] != '5') continue;
            var p = states[i];
            int dir = (6 - p.Turn) % 4;
            for (int j = 0; j < p.Water.Length; j++)
            {
                if (j == helper || p.Water[j] < 0 || level.Tiles[p.Water[j]] == 'o') continue;
                int x = p.Water[j] % level.Width + Puzzle.Xs[dir];
                int y = p.Water[j] / level.Width + Puzzle.Ys[dir];
                if (x == p.Water[helper] % level.Width && y == p.Water[helper] / level.Width)
                    stoppedAnotherWater = true;
            }
        }
        Require(stoppedAnotherWater, "absorbed helper must first act as a water stopper");
        Require(Puzzle.Won(level, states.Last()), "route must reach exit");
        report.AppendLine("  PASS: same helper stops water, receives fish at action " + arrived +
            ", then is absorbed after fish changes carrier at action " + absorbed + ".");
        Require(Puzzle.Solve(Edit(level, 9, 1, '.')) != null, "dry sensor must permit an alternate open-gate route");
        report.AppendLine("  PASS: drying sensor restores inverse-gate passage; alternative routes still require bridges, pocket and absorption.");
    }

    static void VerifyInverseGate()
    {
        var level = new Level("inverse regression", "", "##########", "#P..d..E##", "##########", "#S########", "##########");
        var closed = new Position(new[] { 11, 31 }, 0, new int[0], 0, false, false);
        var stopped = Puzzle.Apply(level, closed, Move.Turn, out _);
        Require(stopped != null && stopped.Fish == 13 && !stopped.Gate, "closed inverse gate must block water");
        var open = new Position(closed.Water, 0, closed.Boxes, 0, true, false);
        var passed = Puzzle.Apply(level, open, Move.Turn, out _);
        Require(passed != null && passed.Fish == 17 && !Puzzle.OnGate(level, passed), "open inverse gate must allow this transit");
        var stone = new Level("stone regression", "", "##########", "#P..D..E##", "##########");
        var crossed = Puzzle.Apply(stone, stone.Start, Move.Turn, out _);
        Require(crossed != null && crossed.Fish == 17 && Puzzle.OnGate(stone, crossed), "stone gate must pass water and stop fish");
    }

    static void MustFail(Level variant, string scenario, StringBuilder report)
    {
        string bypass = Puzzle.Solve(variant);
        Require(bypass == null, variant.Name + ": " + scenario + " has bypass " + bypass);
        report.AppendLine("  PASS: " + scenario + " => no solution");
    }

    static Level Edit(Level level, int x, int y, char tile) => Edit(level, y * level.Width + x, tile);

    static Level Edit(Level level, int cell, char tile)
    {
        char[] tiles = level.Tiles.ToCharArray();
        tiles[cell] = tile;
        return new Level(level.Name, level.Hint, Enumerable.Range(0, level.Height)
            .Select(y => new string(tiles, y * level.Width, level.Width)).ToArray());
    }

    static string Pretty(string route) => string.Join(" ", route.Select(c => "↑→↓←RQ"[c - '0'].ToString()));
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
