using System;

namespace WaterTurn
{
    public static class DungeonWallTiles
    {
        public static string SpriteName(string[] rows, int x, int y) =>
            SpriteName(x, y, (column, row) =>
                row < 0 || row >= rows.Length || rows[row] == null ||
                column < 0 || column >= rows[row].Length || rows[row][column] == '#');

        public static string SpriteName(int x, int y, Func<int, int, bool> isWall)
        {
            bool up = isWall(x, y - 1);
            bool down = isWall(x, y + 1);
            bool left = isWall(x - 1, y);
            bool right = isWall(x + 1, y);
            bool upLeft = isWall(x - 1, y - 1);
            bool upRight = isWall(x + 1, y - 1);
            bool downLeft = isWall(x - 1, y + 1);
            bool downRight = isWall(x + 1, y + 1);

            if (!down)
            {
                if (!up)
                {
                    if (!left && !right) return "T0_2";
                    if (!left) return "T1_2";
                    if (!right) return "T3_2";
                    return "T2_2";
                }

                if (!left && !right) return "T0_3";
                if (!left) return upRight ? "T8_13" : "T1_3";
                if (!right) return upLeft ? "T10_13" : "T3_3";
                return "T2_3";
            }

            if (!left && !right) return up ? "T0_1" : "T0_0";

            // Only diagonals inside a connected corner can break its join.
            bool notchLeft = left && !downLeft;
            bool notchRight = right && !downRight;
            if (!up)
            {
                if (notchLeft && notchRight) return "T2_0";
                if (!left && notchRight) return "T1_0";
                if (!right && notchLeft) return "T3_0";
            }

            if (!left && notchRight) return up && !upRight ? "T1_1" : "T6_13";
            if (!right && notchLeft) return up && !upLeft ? "T3_1" : "T12_13";
            if (!left) return "T2_13";
            if (!right) return "T4_13";
            if (notchLeft && notchRight) return "T2_1";
            if (notchLeft) return "T3_1";
            if (notchRight) return "T1_1";
            return "T0_13";
        }
    }
}
