using System;
using System.Collections.Generic;
using System.Linq;

namespace WaterTurn
{
    public enum Move { Up, Right, Down, Left, Turn, TurnLeft }
    public enum Block { None, Dry, Crate, Grate, Arrow, Sponge }

    internal readonly struct PortalTransit
    {
        public readonly int Entrance, Exit, ExitLand;

        public PortalTransit(int entrance, int exit, int exitLand = -1)
        {
            Entrance = entrance;
            Exit = exit;
            ExitLand = exitLand;
        }
    }

    internal readonly struct BoxTransit
    {
        public readonly int From, To;
        public readonly PortalTransit Portal;

        public BoxTransit(int from, int to, PortalTransit portal)
        {
            From = from;
            To = to;
            Portal = portal;
        }
    }

    public sealed class Level
    {
        public readonly string Name, Hint;
        public readonly int Width, Height, Exit, Pearl;
        public readonly int[] Exits;
        public readonly bool HasPlateGate;
        public readonly string Tiles;
        public readonly Position Start;

        /// <summary>
        /// 传送门配对表：每格记录它的姊妹门下标，-1 表示这一格不是门。
        /// 传送门无向对称互通（1↔2、3↔4）：水块从任意方向进入都会从姊妹门按当前重力方向流出；
        /// 出口被堵时按「先下 → 再右 → 再左」优先铺水，全满或本回合已穿过该门则直接穿透落到底。
        /// </summary>
        public readonly int[] Portal;

        public static int PortalPairOf(char tile)
        {
            switch (tile)
            {
                case '1': case '2': return 0;
                case '3': case '4': return 1;
                default: return -1;
            }
        }

        /// <summary>重压格：只有箱子能压住它，压住以后闸门永久打开。</summary>
        public readonly int[] Plates;

        /// <summary>
        /// 吸水海绵 'A'：水流进去就被吸干（那格水永久消失），鱼骑在上面则一起被吸住。
        /// 它和墙的区别就在这里——墙把水挡在门外，水还是你的；海绵让水进了门，水就没了。
        /// </summary>
        public readonly int[] Sponges;

        public bool HasSponge => Sponges.Length > 0;

        /// <summary>
        /// 时效感应格 's'：只要有一格水停在它上面，闸门就开着；水一离开，当回合就关。
        /// </summary>
        public readonly int Latch;

        /// <summary>
        /// 水桥 'M'：水进不去（等于墙），鱼却能直接穿过去，所以它永远不是落脚点。
        /// 和栅栏 'G'（水能过、鱼不能）正好互为反面，是第三章的教学骨架。
        /// </summary>
        public readonly bool HasMembrane;

        /// <summary>
        /// 泉眼 'o'：本身就是一格水，但永远不动——房间怎么转它都不掉。
        /// 于是它是水面上唯一"不会走的桥"。
        /// </summary>
        public static bool IsSpringTile(char tile) => tile == 'o' || tile == 'O';
        public readonly bool HasSpring;

        /// <summary>鱼一次能连穿几格水桥；上限只是防止环状盘面死循环。</summary>
        public readonly int MembraneLimit;

        /// <summary>
        /// 泉眼 'o' 的格数。整片水面都是泉眼时（中央大厅的静水湖），水格
        /// 不需要画石沿，也不需要允许转房间——那是「湖」，不是「房间」。
        /// </summary>
        public readonly int SpringCount;

        /// <summary>
        /// 反向按钮 'r'：只要有任意一格水停在它上面，全场单向阀的箭头就翻转 180°。
        /// 它是**瞬时**机关——水位就是开关，水一离开就恢复，不记状态、不进存档。
        /// </summary>
        public readonly int Reverse;

        public bool HasReverse => Reverse >= 0;

        public bool HasPortal => Portal.Any(partner => partner >= 0);
        public bool HasLatch => Latch >= 0;

        static readonly char[] ValveChars = {'^', '>', 'v', '<'};
        public bool HasValve => Tiles.IndexOfAny(ValveChars) >= 0;

        public Level(string name, string hint, params string[] rows) : this(name, hint, rows, false) { }

        public Level(string name, string hint, string[] rows, bool allowNoExit)
        {
            Name = name;
            Hint = hint;
            Width = rows[0].Length;
            Height = rows.Length;
            if (rows.Any(row => row.Length != Width)) throw new ArgumentException(name);
            // Older boards used lowercase x for a drain-locked plate.
            Tiles = string.Concat(rows).Replace('x', 'X');
            Exit = Tiles.IndexOf('E');
            Exits = Enumerable.Range(0, Tiles.Length).Where(p => Tiles[p] == 'E').ToArray();
            HasPlateGate = Tiles.IndexOf('H') >= 0;
            Latch = Tiles.IndexOf('s');
            Pearl = Tiles.IndexOf('K');
            Reverse = Tiles.IndexOf('r');
            HasMembrane = Tiles.IndexOf('M') >= 0;
            HasSpring = Tiles.IndexOf('o') >= 0 || Tiles.IndexOf('O') >= 0;
            SpringCount = Tiles.Count(IsSpringTile);
            MembraneLimit = Width * Height;

            // 门按「对」配对：1↔2、3↔4，两扇门无向对称互通。
            Portal = Enumerable.Repeat(-1, Tiles.Length).ToArray();
            for (int pair = 0; pair < 2; pair++)
            {
                var mouths = new List<int>();
                for (int p = 0; p < Tiles.Length; p++)
                    if (PortalPairOf(Tiles[p]) == pair) mouths.Add(p);
                if (mouths.Count == 0) continue;
                if (mouths.Count != 2)
                    throw new ArgumentException(name + ": 传送门必须成对（pair " + pair + "）");
                Portal[mouths[0]] = mouths[1];
                Portal[mouths[1]] = mouths[0];
            }

            Plates = Enumerable.Range(0, Tiles.Length).Where(p => Tiles[p] == 'X').ToArray();
            Sponges = Enumerable.Range(0, Tiles.Length).Where(p => Tiles[p] == 'A').ToArray();

            var water = new List<int>();
            var boxes = new List<int>();
            int rider = -1;
            for (int p = 0; p < Tiles.Length; p++)
            {
                char tile = Tiles[p];
                if (tile == 'P') rider = water.Count;
                // 泉眼也是一格水：鱼能站，水不能挤进来，只是它永远不跟着房间滑。
                if (tile == 'P' || tile == '~' || tile == 'B' || tile == 'b' || tile == 'o' || tile == 'O') water.Add(p);
                if (tile == 'B' || tile == 'b' || tile == 'C' || tile == 'O') boxes.Add(p);
            }
            if (rider < 0 || (!allowNoExit && Exit < 0)) throw new ArgumentException(name);
            boxes.Sort();
            Start = new Position(water.ToArray(), rider, boxes.ToArray(), 0, false, false);
        }
    }

    public sealed class Position
    {
        /// <summary>
        /// 每一格水的格子下标。**-1 表示这格水已经被海绵吸干**：数组长度和下标都不变，
        /// 这样场景里的水格视图仍然一一对应，只是那一块不再出现。
        /// </summary>
        public readonly int[] Water;
        public readonly int Rider;
        /// <summary>箱子的格子下标，升序。箱子固定在地图上，不随房间旋转下落。</summary>
        // Keep each crate at the same index across moves, including undo and portal travel.
        public readonly int[] Boxes;
        public readonly int Turn;
        public readonly bool Gate, Pearl;
        /// <summary>本次落定里鱼骑的那格水是否经过了关着的石门 'D'（逆闸 d 不算）。</summary>
        public readonly bool GateCrossed;
        /// <summary>独立重压石闸 'H' 是否已打开（仅受重压格 X/x 控制，与 S/s 隔离）。</summary>
        public readonly bool PlateGate;
        public readonly bool PlateGateCrossed;
        /// <summary>被关闭闸门（D/H）拦截死亡时的闸门格下标；-1 表示未在落定途中撞闸门。</summary>
        public readonly int GateDeathCell;
        /// <summary>撞上关闭闸门前鱼已经穿过的传送门次数，用于表现层截断鱼的传送路径。</summary>
        public readonly int GateDeathPortalCount;
        /// <summary>落定途中鱼经过出口并直接通关时的出口格下标；-1 表示未在落定途中到达出口。</summary>
        public readonly int ExitCell;
        /// <summary>落定途中到达出口前鱼已经穿过的传送门次数，用于表现层截断鱼的传送路径。</summary>
        public readonly int ExitPortalCount;

        public int Fish => Water[Rider];
        /// <summary>小鱼表现层落点：撞闸门死亡或途中到达出口时停在对应格内，而水继续流走。</summary>
        public int FishVisual => GateDeathCell >= 0 ? GateDeathCell : (ExitCell >= 0 ? ExitCell : Fish);

        public Position(int[] water, int rider, int[] boxes, int turn, bool gate, bool pearl,
            bool gateCrossed = false, bool plateGate = false, bool plateGateCrossed = false,
            int gateDeathCell = -1, int gateDeathPortalCount = 0,
            int exitCell = -1, int exitPortalCount = 0)
        {
            Water = water;
            Rider = rider;
            Boxes = boxes;
            Turn = turn;
            Gate = gate;
            Pearl = pearl;
            GateCrossed = gateCrossed;
            PlateGate = plateGate;
            PlateGateCrossed = plateGateCrossed;
            GateDeathCell = gateDeathCell;
            GateDeathPortalCount = gateDeathPortalCount;
            ExitCell = exitCell;
            ExitPortalCount = exitPortalCount;
        }

        public bool HasBox(int cell) => Array.IndexOf(Boxes, cell) >= 0;
    }

    public static class Puzzle
    {
        static readonly int[] X = {0, 1, 0, -1};
        static readonly int[] Y = {-1, 0, 1, 0};

        /// <summary>四个方向的列/行步长（0=上 1=右 2=下 3=左），给表现层算「水朝哪块海绵飞」用。</summary>
        public static int[] Xs => X;
        public static int[] Ys => Y;

        public static Position Begin(Level level) => Fall(level, level.Start, out _, out _);

        public static bool Won(Level level, Position p) =>
            !OnGate(level, p) && (p.Fish == level.Exit || p.ExitCell == level.Exit) && (level.Pearl < 0 || p.Pearl);

        /// <summary>
        /// 水永远能流过闸门，闸门只管鱼：门开时鱼游过/被水带着穿过都安全；门关时鱼
        /// 落到门格上、或被水带着**经过**关着的门格，都会死。经过由 GateCrossed 记录，
        /// 因为水照常穿门，鱼的落点往往已经在门后，光看落点抓不到。逆闸 d 始终不伤鱼。
        /// runtime 死亡判定与求解器共用，保证提示不会把鱼送进关着的门。
        /// </summary>
        public static bool OnGate(Level level, Position p) =>
            p != null && p.Fish >= 0 && (
                (!p.Gate && (p.GateCrossed || level.Tiles[p.Fish] == 'D')) ||
                (level.HasPlateGate && !p.PlateGate && (p.PlateGateCrossed || level.Tiles[p.Fish] == 'H'))
            );

        public static Position Apply(Level level, Position p, Move move, out Block block) =>
            Apply(level, p, move, out block, null, out _, out _, out _);

        internal static Position Apply(Level level, Position p, Move move, out Block block,
            List<PortalTransit>[] portalPaths, out BoxTransit? boxTransit, out int absorbedRider,
            out bool crossedBridge, int[] spongeCells = null)
        {
            block = Block.None;
            boxTransit = null;
            absorbedRider = -1;
            crossedBridge = false;
            if (spongeCells != null) Array.Fill(spongeCells, -1);
            if (move == Move.Turn || move == Move.TurnLeft)
            {
                int turn = (p.Turn + (move == Move.Turn ? 1 : 3)) % 4;
                return Fall(level, new Position(p.Water, p.Rider, p.Boxes, turn, p.Gate, p.Pearl, false, p.PlateGate),
                    out block, out absorbedRider, portalPaths, spongeCells);
            }

            int direction = ((int)move - p.Turn + 4) % 4;
            int step = Step(level, p.Fish, direction);
            if (step < 0) { block = Block.Dry; return null; }
            // 水桥：鱼直接穿过去，可以连穿几格——但水桥内没有水，所以它只是过路，
            // 落点仍必须是水格。
            int membrane = 0;
            while (step >= 0 && level.Tiles[step] == 'M' && membrane++ <= level.MembraneLimit)
                step = Step(level, step, direction);
            crossedBridge = membrane > 0;
            if (step < 0) { block = Block.Dry; return null; }
            // 阀格对鱼同样生效。鱼可以顺着箭头游进去，侧着、逆着都会撞在阀门前；
            // 被水带着穿过阀格属于水的通行，不受这一条限制。
            if (!p.HasBox(step) && ArrowBlocks(level, step, direction, Reversed(level, p))) { block = Block.Arrow; return null; }
            // 鱼只能待在水的格子里；箱子压过之后那一格可能已经干了。
            int rider = Array.IndexOf(p.Water, step);
            if (rider < 0) { block = Block.Dry; return null; }
            if (level.Tiles[step] == 'G') { block = Block.Grate; return null; }

            bool hasPearl = p.Pearl || step == level.Pearl;
            if (!p.HasBox(step))
                return new Position(p.Water, rider, p.Boxes, p.Turn, p.Gate, hasPearl, false, p.PlateGate);

            int dest = PushDestination(level, p, step, direction, out boxTransit);
            if (dest < 0)
            {
                block = Block.Crate;
                return null;
            }
            var boxes = (int[])p.Boxes.Clone();
            boxes[Array.IndexOf(boxes, step)] = dest;
            return Fall(level, new Position(p.Water, rider, boxes, p.Turn, p.Gate, hasPearl, false, p.PlateGate),
                out block, out absorbedRider, portalPaths, spongeCells);
        }

        static int PushDestination(Level level, Position p, int box, int direction, out BoxTransit? transit)
        {
            transit = null;
            int entrance = Step(level, box, direction);
            if (!CanPushInto(level, entrance, p)) return -1;

            int exit = level.Portal[entrance];
            if (exit < 0 || p.HasBox(exit)) return entrance;

            // 箱子沿推入方向从姊妹门推出一格；若落点被挡则停在入口门格上。
            int landing = Step(level, exit, direction);
            if (!CanPushInto(level, landing, p) || level.Portal[landing] >= 0) return entrance;
            transit = new BoxTransit(box, landing, new PortalTransit(entrance, exit, landing));
            return landing;
        }

        static bool CanPushInto(Level level, int cell, Position p)
        {
            if (cell < 0) return false;
            char tile = level.Tiles[cell];
            if (tile == '#' || tile == 'G' || tile == 'E' || tile == 'M' || tile == 'A') return false;
            if (tile == 'D' && !p.Gate) return false;
            if (tile == 'H' && !p.PlateGate) return false;
            if (p.HasBox(cell)) return false;
            return true;
        }

        static int Step(Level level, int pos, int direction)
        {
            int x = pos % level.Width + X[direction], y = pos / level.Width + Y[direction];
            return x < 0 || x >= level.Width || y < 0 || y >= level.Height ? -1 : x + y * level.Width;
        }

        /// <summary>
        /// 重压格只认箱子；全部压住时闸门打开（一旦打开就永久开着，和感应格一致）。
        /// </summary>
        static bool PlatesPressed(Level level, int[] boxes)
        {
            if (level.Plates.Length == 0) return false;
            foreach (int plate in level.Plates)
                if (Array.IndexOf(boxes, plate) < 0) return false;
            return true;
        }

        /// <summary>
        /// The same move as <see cref="Apply"/>, but grates do not block: the fish is
        /// dragged onto (or through) the bars and <paramref name="touchedGrate"/> says
        /// so. The runtime uses this only to let the fatal move finish on the board
        /// before the death sequence starts; the puzzle solver never calls it, so
        /// hints still treat grates as walls.
        /// </summary>
        public static Position ApplyLethal(Level level, Position p, Move move, out bool touchedGrate,
            int[] spongeCells = null)
        {
            touchedGrate = false;
            if (move == Move.Turn || move == Move.TurnLeft)
            {
                int turn = (p.Turn + (move == Move.Turn ? 1 : 3)) % 4;
                return FallLethal(level,
                    new Position(p.Water, p.Rider, p.Boxes, turn, p.Gate, p.Pearl, false, p.PlateGate),
                    ref touchedGrate, spongeCells);
            }

            int direction = ((int)move - p.Turn + 4) % 4;
            int step = Step(level, p.Fish, direction);
            if (step < 0) return null;
            int membrane = 0;
            while (step >= 0 && level.Tiles[step] == 'M' && membrane++ <= level.MembraneLimit)
                step = Step(level, step, direction);
            if (step < 0) return null;
            if (!p.HasBox(step) && ArrowBlocks(level, step, direction, Reversed(level, p))) return null;

            int rider = Array.IndexOf(p.Water, step);
            if (rider < 0)
            {
                // The fish reaches into the bars: keep the snapshot consistent by
                // letting its own water cell become the grate cell.
                if (level.Tiles[step] != 'G') return null;
                rider = Array.IndexOf(p.Water, p.Fish);
                if (rider < 0) return null;
                var held = (int[])p.Water.Clone();
                held[rider] = step;
                touchedGrate = true;
                return new Position(held, rider, p.Boxes, p.Turn, p.Gate, p.Pearl || step == level.Pearl, false, p.PlateGate);
            }

            if (level.Tiles[step] == 'G') touchedGrate = true;
            bool hasPearl = p.Pearl || step == level.Pearl;
            if (!p.HasBox(step))
                return new Position(p.Water, rider, p.Boxes, p.Turn, p.Gate, hasPearl, false, p.PlateGate);

            int dest = PushDestination(level, p, step, direction, out _);
            if (dest < 0) return null;
            var boxes = (int[])p.Boxes.Clone();
            boxes[Array.IndexOf(boxes, step)] = dest;
            return FallLethal(level,
                new Position(p.Water, rider, boxes, p.Turn, p.Gate, hasPearl, false, p.PlateGate), ref touchedGrate);
        }

        static Position FallLethal(Level level, Position p, ref bool touchedGrate, int[] spongeCells = null)
        {
            int direction = (6 - p.Turn) % 4;
            int[] water = (int[])p.Water.Clone();
            if (spongeCells != null) Array.Fill(spongeCells, -1);
            bool plateGate = p.PlateGate || PlatesPressed(level, p.Boxes);
            bool gate = level.HasPlateGate ? p.Gate : (p.Gate || plateGate);
            int width = level.Width;
            int Projection(int cell) => X[direction] * (cell % width) + Y[direction] * (cell / width);
            int[] order = Enumerable.Range(0, water.Length)
                .Where(i => water[i] >= 0)
                .OrderByDescending(i => Projection(water[i])).ToArray();

            for (int pass = 0; pass < 2; pass++)
            {
                var wet = new HashSet<int>(water);
                foreach (int i in order)
                {
                    if (water[i] < 0 || Level.IsSpringTile(level.Tiles[water[i]])) continue;
                    wet.Remove(water[i]);
                    int next = Step(level, water[i], direction);
                    while (next >= 0)
                    {
                        // 海绵在这一趟里也必须照喝不误：水被喝掉以后它原来占的那格就空出来，
                        // 后面的水（可能正载着鱼）才会继续流过去。漏掉这一条，转动就会被
                        // 判成「什么都没发生」而被悄悄丢掉——这正是「顺时针转不动」的根因。
                        if (level.Tiles[next] == 'A')
                        {
                            if (spongeCells != null) spongeCells[i] = next;
                            if (i == p.Rider)
                            {
                                touchedGrate = true;
                                water[i] = next;
                            }
                            else water[i] = -1;
                            break;
                        }
                        if (!Free(level, next, gate) || p.HasBox(next) || wet.Contains(next)) break;
                        if (i == p.Rider && level.Tiles[next] == 'G')
                        {
                            // The fish catches on the bars instead of slipping through
                            // like the water does; that cell is where it dies.
                            touchedGrate = true;
                            water[i] = next;
                            break;
                        }
                        water[i] = next;
                        next = Step(level, next, direction);
                    }
                    if (water[i] >= 0) wet.Add(water[i]);
                }
                break;
            }
            return new Position(water, p.Rider, p.Boxes, p.Turn, gate, p.Pearl || water[p.Rider] == level.Pearl, false, plateGate);
        }

        /// <summary>
        /// 水能不能占这一格。膜、泉眼、海绵都挡水：膜是筛子（只过鱼），泉眼自己已经在冒水，
        /// 海绵则会把水喝掉——所以它也不是落点（喝水在 <see cref="Fall"/> 里单独判，
        /// 这里只保证「水不会停在海绵上」）。石门 D 只管鱼，不挡水。
        /// </summary>
        static bool Free(Level level, int cell, bool gate)
        {
            if (cell < 0) return false;
            char tile = level.Tiles[cell];
            if (tile == '#' || tile == 'M' || Level.IsSpringTile(tile) || tile == 'A') return false;
            return true;
        }

        static int ArrowOf(char tile) =>
            tile == '^' ? 0 : tile == '>' ? 1 : tile == 'v' ? 2 : tile == '<' ? 3 : -1;

        /// <summary>
        /// 反向按钮的当前状态。它是纯函数——只看水现在压在哪，不存任何状态，
        /// 所以撤销、重放、求解器都不需要额外同步一个 bool。
        /// </summary>
        public static bool Reversed(Level level, Position p) =>
            p != null && level.Reverse >= 0 && Array.IndexOf(p.Water, level.Reverse) >= 0;

        static int ArrowOf(Level level, int cell, bool reversed)
        {
            int arrow = ArrowOf(level.Tiles[cell]);
            if (arrow < 0 || !reversed) return arrow;
            return (arrow + 2) % 4;
        }

        /// <summary>
        /// 单向阀：水要进入这一格，方向必须和箭头一致，否则等于撞墙、停在阀门前。
        /// 箭头和水的流动方向都写在「房间坐标」里（箭头钉在房间上，房间转一次它跟着
        /// 转 90°，水也跟着转），所以这里直接比，不能再折算回合——一折算就等于把
        /// 箭头当成「屏幕坐标」的固定方向，画面上那条箭头和判定就对不上了。
        /// 水在每个朝向下只有一个流动方向，于是同一扇阀只在「箭头正好朝下」的那一档
        /// 通水：`v` 是 0 转、`>` 是 1 转、`^` 是 2 转、`<` 是 3 转；其余三档它就是一
        /// 道墙，水停在阀的入口侧——这就是第 07 关的题眼。
        /// 反向按钮压住时全场箭头转 180°，同一扇阀的「通水档」就换到对面那一档。
        /// </summary>
        static bool ArrowBlocks(Level level, int cell, int direction, bool reversed)
        {
            int arrow = ArrowOf(level, cell, reversed);
            return arrow >= 0 && arrow != direction;
        }

        /// <summary>
        /// 定向输送阀：水顺箭头进入阀格后，沿箭头方向扫描下游，找到第一个「干箱子格」
        /// （箱子压着、但当前没有水的格子），把水直接输送过去并停住。中间可跨越墙、
        /// 空格等原本不通的格子——阀门就是一段封闭管道。这样被推离水面、鱼再也够不到的
        /// 箱子能被重新补水，鱼骑上这格水就能继续推。若下游没有干箱子，退化为普通单向阀。
        /// 与求解器 AgentScripts/wt_full.py 的 conduit_target 严格同规则。
        /// </summary>
        static int ConduitTarget(Level level, int valve, int direction, Position p, HashSet<int> wet)
        {
            int cell = valve;
            for (int hop = 0; hop < level.Width * level.Height; hop++)
            {
                int next = Step(level, cell, direction);
                if (next < 0) break;
                if (p.HasBox(next) && !wet.Contains(next)) return next;
                cell = next;
            }
            return -1;
        }

        /// <summary>
        /// 沿指定横向方向（sideDir）从起点出发扫描最近的可用空位。
        /// 遇到墙、边界、箱子、传送门、逆向单向阀或（载鱼时的）尖刺即停止扫描；找不到则返回 -1。
        /// </summary>
        static int ScanSideFrom(Level level, Position p, HashSet<int> wet, int origin,
            int sideDir, bool gate, bool carriesFish, bool reversed)
        {
            if (origin < 0 || level.Tiles[origin] == '#') return -1;
            int cell = origin;
            for (int steps = 0; steps < level.Width + level.Height; steps++)
            {
                int next = Step(level, cell, sideDir);
                if (next < 0 || !Free(level, next, gate) || p.HasBox(next) || level.Portal[next] >= 0
                    || ArrowBlocks(level, next, sideDir, reversed) || (carriesFish && level.Tiles[next] == 'G'))
                    return -1;
                if (!wet.Contains(next)) return next;
                cell = next;
            }
            return -1;
        }

        /// <summary>
        /// 出口正下方被遮挡时的横向铺水：优先铺满屏幕右侧，右侧无空位再铺满屏幕左侧；
        /// 若均无空位返回 -1（调用方将取消传送、直接穿透当前传送门）。
        /// 同时兼容姊妹门紧贴底墙的情况（outlet 为墙时从姊妹门本身两侧溢出）。
        /// </summary>
        static int PortalSideOverflow(Level level, Position p, HashSet<int> wet, int far, int outlet,
            int gravityDir, bool gate, bool carriesFish, bool reversed)
        {
            int screenRight = (gravityDir + 3) % 4;
            int screenLeft = (gravityDir + 1) % 4;

            // 1. 优先屏幕右侧（先从正下方右侧扫，若正下方是墙则从门本身右侧扫）
            int right = ScanSideFrom(level, p, wet, outlet, screenRight, gate, carriesFish, reversed);
            if (right >= 0) return right;
            right = ScanSideFrom(level, p, wet, far, screenRight, gate, carriesFish, reversed);
            if (right >= 0) return right;

            // 2. 其次屏幕左侧
            int left = ScanSideFrom(level, p, wet, outlet, screenLeft, gate, carriesFish, reversed);
            if (left >= 0) return left;
            return ScanSideFrom(level, p, wet, far, screenLeft, gate, carriesFish, reversed);
        }

        static bool CanPortalExitLand(Level level, Position p, HashSet<int> wet, int outlet,
            int gravityDir, bool gate, bool carriesFish, bool reversed)
        {
            if (outlet < 0) return false;
            if (!Free(level, outlet, gate) || p.HasBox(outlet) || wet.Contains(outlet)) return false;
            if (ArrowBlocks(level, outlet, gravityDir, reversed)) return false;
            if (carriesFish && level.Tiles[outlet] == 'G') return false;
            return true;
        }

        static Position Fall(Level level, Position p, out Block block, out int absorbedRider,
            List<PortalTransit>[] portalPaths = null, int[] spongeCells = null)
        {
            block = Block.None;
            absorbedRider = -1;
            int direction = (6 - p.Turn) % 4;
            int width = level.Width;
            // 传送门可能把水送回它刚走过的位置，给每次落定一个硬上限。
            int guard = level.Width * level.Height * 4;

            // 反向按钮 'r' 是**瞬时**机关：它不改变水，只改变「这一趟水怎么流」。
            // 所以落定要迭代——先按当前水位算一趟，看水最后停在哪；停到按钮上就
            // 全场箭头翻转、从原始水位重落，直到「水位」和「阀门朝向」自洽。
            // 这和时效感应格 's' 是同一套收敛思路，但管的对象不同：'s' 管闸门，'r' 管阀。
            bool reversed = Reversed(level, p);
            int[] still = null;
            bool stillGate = false, stillPearl = false, stillCrossed = false;
            bool stillPlateGate = false, stillPlateCrossed = false;
            int stillGateDeathCell = -1, stillGateDeathPortals = 0;
            int stillExitCell = -1, stillExitPortals = 0;

            for (int settle = 0; settle < 4; settle++)
            {
                bool plateGate = p.PlateGate || PlatesPressed(level, p.Boxes);
                bool gate = level.HasPlateGate ? p.Gate : (p.Gate || plateGate);
                int[] water = (int[])p.Water.Clone();
                bool pearl = p.Pearl;
                bool crossed = false;
                bool plateCrossed = false;
                int gateDeathCell = -1;
                int gateDeathPortals = 0;
                int exitCell = -1;
                int exitPortals = 0;

                // 闸门可能在同一次落定里开或关，最多重落三趟：普通感应格只会「开」，
                // 时效格还会「关」，两者都靠这一个循环收敛。
                for (int pass = 0; pass < 3; pass++)
                {
                    // 只认最终采用的那趟：探测趟可能门还关着、鱼路过门格，但紧接着
                    // 门被压开而重落，那一趟的水路根本没被采用，不能据此判鱼死。
                    crossed = false;
                    plateCrossed = false;
                    gateDeathCell = -1;
                    gateDeathPortals = 0;
                    exitCell = -1;
                    exitPortals = 0;
                    bool riderPearl = p.Pearl;
                    block = Block.None;
                    // Only animate the pass that produced the returned water positions.
                    if (portalPaths != null) Array.Clear(portalPaths, 0, portalPaths.Length);
                    if (spongeCells != null) Array.Fill(spongeCells, -1);
                    water = (int[])p.Water.Clone();
                    var wet = new HashSet<int>(water);
                    // 每块水在本趟落定中已触发过的入口传送门集合（跨重力收敛轮保留，彻底杜绝死循环）。
                    var enteredByWater = new HashSet<int>[water.Length];
                    int maxRounds = water.Length + 4;
                    int roundsLeft = maxRounds;
                    while (roundsLeft-- > 0)
                    {
                        bool anyMoved = false;
                        int[] order = Enumerable.Range(0, water.Length)
                            .OrderByDescending(i => water[i] < 0 ? int.MinValue
                                : X[direction] * (water[i] % width) + Y[direction] * (water[i] / width))
                            .ToArray();
                        foreach (int i in order)
                        {
                            // 被海绵吸干的水格不再参与流动，也不占位。
                            if (water[i] < 0) continue;
                            // 泉眼不动：房间怎么转，它都还是那一格水。桥因此是"不会走"的。
                            if (Level.IsSpringTile(level.Tiles[water[i]])) continue;
                            int startCell = water[i];
                            wet.Remove(startCell);
                            int cell = startCell;
                            bool eaten = false;
                            int hops = 0;
                            var entered = enteredByWater[i] ??= new HashSet<int>();
                            while (hops++ < guard)
                            {
                                int far = level.Portal[cell];
                                if (far >= 0 && !p.HasBox(cell) && !p.HasBox(far) && !entered.Contains(cell))
                                {
                                    int outlet = Step(level, far, direction);
                                    int exitLand = -1;
                                    if (outlet >= 0 && level.Tiles[outlet] == 'A')
                                    {
                                        // 出口正对海绵：水直接被海绵吸干（若鱼此前已进出口，则不再判死）。
                                        if (spongeCells != null) spongeCells[i] = outlet;
                                        if (portalPaths != null)
                                            (portalPaths[i] ??= new List<PortalTransit>()).Add(new PortalTransit(cell, far, outlet));
                                        if (i == p.Rider && exitCell < 0)
                                        {
                                            block = Block.Sponge;
                                            absorbedRider = i;
                                            return null;
                                        }
                                        entered.Add(cell);
                                        eaten = true;
                                        break;
                                    }
                                    bool riderActive = i == p.Rider && exitCell < 0;
                                    if (CanPortalExitLand(level, p, wet, outlet, direction, gate, riderActive, reversed))
                                    {
                                        exitLand = outlet;
                                    }
                                    else
                                    {
                                        exitLand = PortalSideOverflow(level, p, wet, far, outlet, direction, gate,
                                            riderActive, reversed);
                                    }

                                    if (exitLand >= 0)
                                    {
                                        entered.Add(cell);
                                        if (portalPaths != null)
                                            (portalPaths[i] ??= new List<PortalTransit>()).Add(new PortalTransit(cell, far, exitLand));
                                        if (i == p.Rider && exitCell < 0 && level.Tiles[exitLand] == 'D' && !gate)
                                        {
                                            crossed = true;
                                            if (gateDeathCell < 0)
                                            {
                                                gateDeathCell = exitLand;
                                                gateDeathPortals = portalPaths?[i]?.Count ?? 0;
                                            }
                                        }
                                        if (i == p.Rider && exitCell < 0 && level.Tiles[exitLand] == 'H' && !plateGate)
                                        {
                                            plateCrossed = true;
                                            if (gateDeathCell < 0)
                                            {
                                                gateDeathCell = exitLand;
                                                gateDeathPortals = portalPaths?[i]?.Count ?? 0;
                                            }
                                        }
                                        if (i == p.Rider && exitCell < 0)
                                        {
                                            if (exitLand == level.Pearl) riderPearl = true;
                                            bool deadNow = (!gate && crossed) || (level.HasPlateGate && !plateGate && plateCrossed);
                                            if (!deadNow && level.Exits.Length == 1 && exitLand == level.Exit
                                                && (level.Pearl < 0 || riderPearl))
                                            {
                                                exitCell = level.Exit;
                                                exitPortals = portalPaths?[i]?.Count ?? 0;
                                            }
                                        }
                                        cell = exitLand;
                                        continue;
                                    }
                                    // 下、右、左均无空位：传送失效，水直接穿过当前传送门继续受重力下落。
                                }

                                int next = Step(level, cell, direction);
                                if (next < 0) break;
                                if (ArrowBlocks(level, next, direction, reversed)) break;

                                // 定向输送阀：水顺箭头进入阀格，下游有干箱子就把水送到它脚下。
                                // 干箱 = 箱子压着但当前 wet 里没有水；用落定中的 wet 判定，
                                // 与求解器 AgentScripts/wt_full.py 的 conduit_target 严格同规则。
                                if (i != p.Rider && ArrowOf(level.Tiles[next]) >= 0)
                                {
                                    int target = ConduitTarget(level, next, direction, p, wet);
                                    if (target >= 0)
                                    {
                                        cell = target;
                                        break;
                                    }
                                }

                                if (level.Tiles[next] == 'A')
                                {
                                    // 海绵把整格水喝掉：这格水从此不存在；载着鱼就是鱼也被吸走（若鱼此前已进出口，则不再判死）。
                                    if (spongeCells != null) spongeCells[i] = next;
                                    if (i == p.Rider && exitCell < 0)
                                    {
                                        block = Block.Sponge;
                                        absorbedRider = i;
                                        return null;
                                    }
                                    eaten = true;
                                    break;
                                }

                                if (!Free(level, next, gate) || wet.Contains(next) || p.HasBox(next)) break;
                                if (i == p.Rider && exitCell < 0 && level.Tiles[next] == 'G')
                                {
                                    block = Block.Grate;
                                    return null;
                                }
                                // 水照样流过关着的门格，鱼却会死：记下鱼骑的水经过了关着的石门，
                                // 并记录首次被拦截的门格，让表现层把鱼停在门格内、水继续往下流。
                                // 门开的那一趟流过不算。逆闸 'd' 是水口，不在此列。
                                if (i == p.Rider && exitCell < 0 && level.Tiles[next] == 'D' && !gate)
                                {
                                    crossed = true;
                                    if (gateDeathCell < 0)
                                    {
                                        gateDeathCell = next;
                                        gateDeathPortals = portalPaths?[i]?.Count ?? 0;
                                    }
                                }
                                if (i == p.Rider && exitCell < 0 && level.Tiles[next] == 'H' && !plateGate)
                                {
                                    plateCrossed = true;
                                    if (gateDeathCell < 0)
                                    {
                                        gateDeathCell = next;
                                        gateDeathPortals = portalPaths?[i]?.Count ?? 0;
                                    }
                                }
                                if (i == p.Rider && exitCell < 0)
                                {
                                    if (next == level.Pearl) riderPearl = true;
                                    bool deadNow = (!gate && crossed) || (level.HasPlateGate && !plateGate && plateCrossed);
                                    if (!deadNow && level.Exits.Length == 1 && next == level.Exit
                                        && (level.Pearl < 0 || riderPearl))
                                    {
                                        exitCell = level.Exit;
                                        exitPortals = portalPaths?[i]?.Count ?? 0;
                                    }
                                }
                                cell = next;
                            }
                            int finalCell = eaten ? -1 : cell;
                            water[i] = finalCell;
                            if (finalCell >= 0) wet.Add(finalCell);
                            if (finalCell != startCell) anyMoved = true;
                        }
                        if (anyMoved && roundsLeft > 0) continue;
                        break;
                    }

                    pearl = riderPearl || (water[p.Rider] >= 0 && water[p.Rider] == level.Pearl);
                    if (level.Latch >= 0)
                    {
                        bool pressed = wet.Contains(level.Latch);
                        if (pressed && !gate)
                        {
                            // 落定途中才被压住：门开了，水还得再落一趟才穿得过去。
                            gate = true;
                            continue;
                        }
                        // 门跟着水位开关，但这一趟已经流过去的水收不回来——
                        // 这就是「时效」的全部含义：窗口只在那一次落定里有效。
                        gate = pressed;
                        break;
                    }
                    break;
                }

                // 阀格是通道，不是水库。落定后若某格水停在阀里、而当前朝向并不允许水沿这个
                // 方向流过，说明它是转向之前进去的：把水弹回阀的入口侧，保证「只有顺着箭头
                // 才进得去」在每一个可见状态下都成立。
                for (int i = 0; i < water.Length; i++)
                {
                    int cell = water[i];
                    if (cell < 0) continue;   // 已经被海绵吸干的格子
                    if (p.HasBox(cell)) continue; // 水可随重力离开箱底，但不会被同一格的阀门侧向弹走。
                    if (ArrowOf(level.Tiles[cell]) < 0) continue;
                    if (!ArrowBlocks(level, cell, direction, reversed)) continue;
                    // 优先退回入口侧；入口被别的水堵住时，从两侧挤出去。
                    int[] slots =
                    {
                        Step(level, cell, (direction + 2) % 4),
                        Step(level, cell, (direction + 1) % 4),
                        Step(level, cell, (direction + 3) % 4),
                    };
                    foreach (int slot in slots)
                    {
                        if (slot < 0 || !Free(level, slot, gate)) continue;
                        if (ArrowOf(level.Tiles[slot]) >= 0) continue;   // 别连环跳进另一扇阀
                        if (Array.IndexOf(water, slot) >= 0 || p.HasBox(slot)) continue;
                        if (i == p.Rider && level.Tiles[slot] == 'G') continue;
                        water[i] = slot;
                        break;
                    }
                }
                pearl = pearl || (water[p.Rider] >= 0 && water[p.Rider] == level.Pearl);

                still = water;
                stillGate = gate;
                stillPearl = pearl;
                stillCrossed = crossed;
                stillPlateGate = plateGate;
                stillPlateCrossed = plateCrossed;
                stillGateDeathCell = gateDeathCell;
                stillGateDeathPortals = gateDeathPortals;
                stillExitCell = exitCell;
                stillExitPortals = exitPortals;

                bool pressedNow = level.Reverse >= 0 && Array.IndexOf(water, level.Reverse) >= 0;
                if (pressedNow == reversed) break;
                reversed = pressedNow;
            }

            bool lethalGateCross = (!stillGate && stillCrossed) || (level.HasPlateGate && !stillPlateGate && stillPlateCrossed);
            return new Position(still, p.Rider, p.Boxes, p.Turn, stillGate, stillPearl, stillCrossed,
                stillPlateGate, stillPlateCrossed,
                lethalGateCross ? stillGateDeathCell : -1,
                lethalGateCross ? stillGateDeathPortals : 0,
                lethalGateCross ? -1 : stillExitCell,
                lethalGateCross ? 0 : stillExitPortals);
        }

        public static string Solve(Level level, Position start = null)
        {
            return SolveTo(level, level.Exit, start, false);
        }

        public static string SolveTo(Level level, int targetExit, Position start = null, bool stopAtOtherExits = true)
        {
            foreach (var route in SearchRoutes(level, targetExit, start, stopAtOtherExits))
                if (route != null) return route;
            return null;
        }

        // Null steps let the caller spread the same search across frames.
        internal static IEnumerable<string> SearchRoutes(Level level, int targetExit, Position start,
            bool stopAtOtherExits)
        {
            start = start ?? Begin(level);
            if (start == null || OnGate(level, start) || targetExit < 0) yield break;
            var frontier = new Queue<(Position position, string route)>();
            var seen = new HashSet<SearchKey>();
            frontier.Enqueue((start, ""));
            seen.Add(new SearchKey(start));
            while (frontier.Count > 0)
            {
                var (pos, route) = frontier.Dequeue();
                if ((pos.Fish == targetExit || pos.ExitCell == targetExit) && (level.Pearl < 0 || pos.Pearl))
                {
                    yield return route;
                    yield break;
                }
                yield return null;
                if (stopAtOtherExits && level.Tiles[pos.Fish] == 'E' && pos.Fish != targetExit) continue;
                for (int i = 0; i <= (int)Move.TurnLeft; i++)
                {
                    Position next = Apply(level, pos, (Move)i, out _);
                    if (next != null && !OnGate(level, next) && seen.Add(new SearchKey(next)))
                        frontier.Enqueue((next, route + i));
                }
            }
        }

        // Same identity as Key, without LINQ or formatted strings. Keep live tile indices intact.
        readonly struct SearchKey : IEquatable<SearchKey>
        {
            readonly int turn, fish, flags;
            readonly int[] boxes, water;

            public SearchKey(Position p)
            {
                turn = p.Turn;
                fish = p.Fish;
                flags = (p.Gate ? 1 : 0) | (p.PlateGate ? 2 : 0) | (p.Pearl ? 4 : 0);
                boxes = SortedCopy(p.Boxes);
                water = SortedCopy(p.Water);
            }

            static int[] SortedCopy(int[] cells)
            {
                if (cells.Length == 0) return Array.Empty<int>();
                var copy = (int[])cells.Clone();
                Array.Sort(copy);
                return copy;
            }

            public bool Equals(SearchKey other) =>
                turn == other.turn && fish == other.fish && flags == other.flags &&
                boxes.AsSpan().SequenceEqual(other.boxes) && water.AsSpan().SequenceEqual(other.water);

            public override bool Equals(object obj) => obj is SearchKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = (turn * 397 + fish) * 31 + flags;
                    foreach (int cell in boxes) hash = hash * 31 + cell;
                    foreach (int cell in water) hash = hash * 31 + cell;
                    return hash;
                }
            }
        }

        internal static string Key(Position p)
        {
            return $"{p.Turn}|{string.Join(",", p.Boxes.OrderBy(x => x))}|{p.Gate}|{p.PlateGate}|{p.Pearl}|{p.Fish}|" +
                   string.Join(",", p.Water.OrderBy(x => x));
        }
    }
}
