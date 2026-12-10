using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace WaterTurn
{
    public enum HubDoorAction
    {
        Chapter,
        Pearl,
        Hidden
    }

    [Serializable]
    public sealed class HubDoorSpec
    {
        public int triggerCell;
        public int doorCell;
        public int spawnCell;
        public HubDoorAction action;
        public int chapter = -1;
    }

    public sealed class HubRoomSpec
    {
        public readonly string Id;
        public readonly int Chapter;
        public readonly string Title;
        public readonly string Hint;
        public readonly string Mechanism;
        public readonly string[] Rows;
        public readonly HubDoorSpec[] Doors;

        public HubRoomSpec(string id, int chapter, string title, string hint, string mechanism,
            string[] rows, HubDoorSpec[] doors)
        {
            Id = id;
            Chapter = chapter;
            Title = title;
            Hint = hint;
            Mechanism = mechanism;
            Rows = rows;
            Doors = doors;
        }

        public bool IsCentral => Chapter < 0;
    }

    /// <summary>
    /// The authored room graph for WaterTurnHub. Every room remains a standard
    /// turn-puzzle board; only the destination of its door cells differs from a
    /// campaign chamber.
    /// </summary>
    public static class HubRooms
    {
        public static readonly HubRoomSpec Central;
        public static readonly HubRoomSpec[] Chapters;

        static readonly string[] RoomIds = {"chapter-00", "chapter-01", "chapter-02", "chapter-03", "chapter-04"};
        static readonly string[] RoomZones = {"换乘", "隔栅", "塞与阀", "回潮", "开闸"};
        static readonly int[] PreviewLevels = {1, 6, 10, 14, 18};

        static HubRooms()
        {
            // 中央大厅是一张宽幅洞穴地图：四角石室、南北两座大厅，中间一座
            // 圆形潮心石台。水只是几条一格宽的窄水道（泉眼构成，不会滑动），
            // 大厅里留出大片干燥的岩石与石室地面。22x13，索引 = y * 22 + x。
            var rows = new[]
            {
                "######################",
                "#.....#........#.....#",
                "#.E...#....E...#...E.#",
                "#.....#........#.....#",
                "##o########o#######o##",
                "##o#######ooo######o##",
                "##oooooooooPoooooooo##",
                "##o#######ooo######o##",
                "##o########o#######o##",
                "#.....#........#.....#",
                "#.E...#....E...#...E.#",
                "#.....#........#.....#",
                "######################"
            };
            Central = new HubRoomSpec(
                "central",
                -1,
                "潮汐大厅",
                "游到任意一座潮心旁，按 E / Enter 进入对应的章节。大厅的水是静水：几条窄水道彼此相通，鱼可以沿水路往来。",
                "中央大厅 · 四角石室与南北大厅",
                rows,
                new[]
                {
                    // 第 1–4 章在四角石室，第 5 章在北侧大厅，隐藏水道在南侧大厅。
                    ChapterDoor(90, 46, 112, 0),   // NW (2,4) -> (2,2)
                    ChapterDoor(107, 63, 129, 1),  // NE (19,4) -> (19,2)
                    ChapterDoor(178, 222, 156, 2), // SW (2,8) -> (2,10)
                    ChapterDoor(195, 239, 173, 3), // SE (19,8) -> (19,10)
                    ChapterDoor(99, 55, 121, 4),   // N  (11,4) -> (11,2)
                    new HubDoorSpec
                    {
                        triggerCell = 187,         // S (11,8)
                        doorCell = 231,            // (11,10)
                        spawnCell = 165,           // (11,7)
                        action = HubDoorAction.Hidden,
                        chapter = Campaign.VisibleLevels
                    }
                });

            Chapters = new HubRoomSpec[5];
            for (int chapter = 0; chapter < Chapters.Length; chapter++)
            {
                int preview = PreviewLevels[chapter];
                var level = Campaign.Levels[preview];
                int interactionCell = FindHeartApproachCell(level);
                Chapters[chapter] = new HubRoomSpec(
                    RoomIds[chapter],
                    chapter,
                    "第" + (chapter + 1) + "章 · " + RoomZones[chapter],
                    "先解开本章的机关房。到达潮心后，按 Enter 或 E 连续挑战 "
                    + (chapter * Campaign.LevelsPerChapter + 1).ToString("00") + "–"
                    + (chapter * Campaign.LevelsPerChapter + Campaign.LevelsPerChapter).ToString("00") + "。",
                    Campaign.Chapters[chapter],
                    RowsOf(level),
                    new[]
                    {
                        new HubDoorSpec
                        {
                            triggerCell = interactionCell,
                            doorCell = level.Exit,
                            action = HubDoorAction.Pearl,
                            chapter = chapter
                        }
                    });
            }
        }

        static HubDoorSpec ChapterDoor(int triggerCell, int doorCell, int spawnCell, int chapter) => new HubDoorSpec
        {
            triggerCell = triggerCell,
            doorCell = doorCell,
            spawnCell = spawnCell,
            action = HubDoorAction.Chapter,
            chapter = chapter
        };

        static string[] RowsOf(Level level)
        {
            var rows = new string[level.Height];
            for (int y = 0; y < level.Height; y++)
                rows[y] = level.Tiles.Substring(y * level.Width, level.Width);
            return rows;
        }

        static int FindHeartApproachCell(Level level)
        {
            var targets = new HashSet<int>();
            int x = level.Exit % level.Width;
            int y = level.Exit / level.Width;
            int[] dx = {0, 1, 0, -1};
            int[] dy = {-1, 0, 1, 0};
            for (int d = 0; d < 4; d++)
            {
                int nx = x + dx[d], ny = y + dy[d];
                if (nx < 0 || ny < 0 || nx >= level.Width || ny >= level.Height) continue;
                int cell = nx + ny * level.Width;
                char tile = level.Tiles[cell];
                if (tile == '~' || Level.IsSpringTile(tile)) targets.Add(cell);
            }

            var start = Puzzle.Begin(level);
            if (start == null || targets.Count == 0) return level.Exit;
            var queue = new Queue<Position>();
            var seen = new HashSet<string>();
            queue.Enqueue(start);
            seen.Add(PositionKey(start));
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                if (targets.Contains(current.Fish)) return current.Fish;
                for (int move = 0; move <= 5; move++)
                {
                    var next = Puzzle.Apply(level, current, (Move) move, out _);
                    if (next == null) continue;
                    string key = PositionKey(next);
                    if (!seen.Add(key)) continue;
                    queue.Enqueue(next);
                }
            }
            return level.Exit;
        }

        static string PositionKey(Position position)
        {
            return position.Turn + "|" + position.Fish + "|" +
                   string.Join(",", position.Water) + "|" +
                   string.Join(",", position.Boxes.OrderBy(cell => cell)) + "|" +
                   position.Gate + "|" + position.Pearl;
        }

        public static HubRoomSpec Find(string id)
        {
            if (id == Central.Id) return Central;
            foreach (var room in Chapters)
                if (room.Id == id) return room;
            return null;
        }

        public static HubRoomSpec Chapter(int chapter)
        {
            return chapter < 0 || chapter >= Chapters.Length ? null : Chapters[chapter];
        }

        public static HubRoomSpec CentralRoomForChapter(int chapter)
        {
            return Central;
        }

        public static bool TryGetCentralDoor(int chapter, out HubDoorSpec door)
        {
            foreach (var candidate in Central.Doors)
            {
                if (candidate.action == HubDoorAction.Chapter && candidate.chapter == chapter)
                {
                    door = candidate;
                    return true;
                }
            }
            door = null;
            return false;
        }

        public static string DescribeRows(string[] rows)
        {
            var builder = new StringBuilder();
            foreach (string row in rows) builder.AppendLine(row);
            return builder.ToString();
        }
    }

    public static class HubProgress
    {
        const string PrologueKey = "WaterTurn.Hub.Prologue.v1";
        const string RoomsKey = "WaterTurn.Hub.Rooms.v1";
        const int RoomMask = 0x1F;

        public static bool PrologueDone => PlayerPrefs.GetInt(PrologueKey, 0) == 1;

        public static bool RoomSolved(int chapter)
        {
            if (chapter < 0 || chapter >= HubRooms.Chapters.Length) return false;
            return (PlayerPrefs.GetInt(RoomsKey, 0) & (1 << chapter)) != 0;
        }

        public static void MarkPrologueDone()
        {
            if (PrologueDone) return;
            PlayerPrefs.SetInt(PrologueKey, 1);
            PlayerPrefs.Save();
        }

        public static void MarkRoomSolved(int chapter)
        {
            if (chapter < 0 || chapter >= HubRooms.Chapters.Length) return;
            int mask = PlayerPrefs.GetInt(RoomsKey, 0);
            int next = mask | (1 << chapter);
            if (next == mask) return;
            PlayerPrefs.SetInt(RoomsKey, next & RoomMask);
            PlayerPrefs.Save();
        }

        public static bool ChapterDoorUnlocked(int chapter)
        {
            if (chapter < 0 || chapter >= HubRooms.Chapters.Length) return false;
            if (GameSession.ReviewerMode) return true;
            if (!PrologueDone) return chapter == 0;
            return chapter == 0 || GameSession.LevelsCleared >= chapter * Campaign.LevelsPerChapter;
        }

        public static int ClearedInChapter(int chapter)
        {
            int first = Mathf.Clamp(chapter, 0, 4) * Campaign.LevelsPerChapter;
            return Mathf.Clamp(GameSession.LevelsCleared - first, 0, Campaign.LevelsPerChapter);
        }

        public static int ChapterStartLevel(int chapter)
        {
            int first = Mathf.Clamp(chapter, 0, 4) * Campaign.LevelsPerChapter;
            int cleared = ClearedInChapter(chapter);
            return cleared >= Campaign.LevelsPerChapter ? first : first + cleared;
        }

        public static void EnsureMigrated()
        {
            bool changed = false;
            if (!PrologueDone && (GameSession.LevelsCleared >= 1 || GameSession.HubPearlTaken))
            {
                PlayerPrefs.SetInt(PrologueKey, 1);
                changed = true;
            }

            int mask = PlayerPrefs.GetInt(RoomsKey, 0) & RoomMask;
            int migrated = mask;
            for (int chapter = 0; chapter < HubRooms.Chapters.Length; chapter++)
            {
                if (GameSession.LevelsCleared >= chapter * Campaign.LevelsPerChapter + 1)
                    migrated |= 1 << chapter;
            }

            if (migrated != mask)
            {
                PlayerPrefs.SetInt(RoomsKey, migrated);
                changed = true;
            }
            if (changed) PlayerPrefs.Save();
        }

        internal static void ClearProgress()
        {
            PlayerPrefs.DeleteKey(PrologueKey);
            PlayerPrefs.DeleteKey(RoomsKey);
        }

#if UNITY_EDITOR
        public static void ResetForTests()
        {
            ClearProgress();
            PlayerPrefs.Save();
        }
#endif
    }
}
