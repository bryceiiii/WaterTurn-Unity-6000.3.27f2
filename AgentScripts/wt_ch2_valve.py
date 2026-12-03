"""第 2 章「通行」重做用求解器：单向阀 / 传送门 / 反向按钮 / 门环。

与 Assets/WaterTurn/Puzzle.cs 同规则（不含箱子 / 闸门 / 珍珠 / 薄膜）：
  水流方向 d = (6 - turn) % 4，即 turn0 向下、turn1 向右、turn2 向上、turn3 向左；
  水要进入单向阀格，箭头必须正好指向水流方向，否则等于撞墙、水停在阀前；
  落定后若水停在阀里而箭头不认这个方向，把水弹回阀的入口侧（Unity 同款）。

本脚本额外实现的、尚待落地的三条新规则：
  r    反向按钮：只要有水格停在 r 上，全场所有单向阀箭头同趟翻转 180°；
       与时效感应格 's' 一样在同一次落定里反复收敛（最多 4 趟）。
  1-4  两对传送门：1<->2、3<->4（Puzzle.cs 现在只认一对，需要扩成按对配对）。
  链式 出门落点若又是门，同一趟继续进门；同一趟里第二次进入进过的门 = 环闭合，
       水停在门上。于是 4 道门可以组成闭环，水在环里"无限传送"，转房间就把它甩出来。

用法：
    python wt_ch2_valve.py             # 跑 CANDIDATES 全部盘面
    python wt_ch2_valve.py 08          # 只看 08
    python wt_ch2_valve.py --play 08   # 打印最短解每一步
"""
import sys
from collections import deque

UP, RIGHT, DOWN, LEFT, TURN, TURNLEFT = 0, 1, 2, 3, 4, 5
NAMES = {UP: "↑", RIGHT: "→", DOWN: "↓", LEFT: "←", TURN: "R", TURNLEFT: "Q"}
X = [0, 1, 0, -1]
Y = [-1, 0, 1, 0]
ARROW = {"^": 0, ">": 1, "v": 2, "<": 3}
PORTAL_DIR = {
    "U": 0, "R": 1, "V": 2, "L": 3,
    "5": 0, "6": 1, "7": 2, "8": 3,
    "1": 2, "2": 2, "3": 2, "4": 2,
}
PORTAL_PAIR = {
    "U": 0, "R": 0, "V": 0, "L": 0, "1": 0, "2": 0,
    "5": 1, "6": 1, "7": 1, "8": 1, "3": 1, "4": 1,
}


class Level:
    def __init__(self, name, rows):
        self.name, self.rows = name, rows
        self.w, self.h = len(rows[0]), len(rows)
        assert all(len(r) == self.w for r in rows), f"{name}: 行宽不一致 {[len(r) for r in rows]}"
        self.tiles = "".join(rows)
        self.exit = self.tiles.find("E")
        self.reverse = self.tiles.find("r")
        self.portals = {}
        self.portal_dirs = {}
        for pair in (0, 1):
            mouths = [p for p, t in enumerate(self.tiles) if PORTAL_PAIR.get(t) == pair]
            if not mouths:
                continue
            if len(mouths) != 2:
                raise ValueError(f"{name}: 传送门 pair {pair} 必须恰好两道，当前 {len(mouths)}")
            a, b = mouths[0], mouths[1]
            self.portals[a], self.portals[b] = b, a
            self.portal_dirs[a] = PORTAL_DIR[self.tiles[a]]
            self.portal_dirs[b] = PORTAL_DIR[self.tiles[b]]
        water, rider = [], -1
        for p, t in enumerate(self.tiles):
            if t == "P":
                rider = len(water)
            if t in "P~":
                water.append(p)
        if rider < 0:
            raise ValueError(f"{name}: 没有鱼 P")
        if self.exit < 0:
            raise ValueError(f"{name}: 没有出口 E")
        self.start = (tuple(water), rider, 0)

    def step(self, cell, d):
        x, y = cell % self.w + X[d], cell // self.w + Y[d]
        if x < 0 or x >= self.w or y < 0 or y >= self.h:
            return -1
        return x + y * self.w

    def arrow(self, cell):
        return ARROW.get(self.tiles[cell], -1)

    def arrow_ok(self, cell, d, rev):
        a = self.arrow(cell)
        if a < 0:
            return True
        return ((a + (2 if rev else 0)) % 4) == d


def free(lv, cell):
    if cell < 0:
        return False
    return lv.tiles[cell] not in "#"


def can_portal_exit_land(lv, wet, outlet, exit_d, rev):
    if outlet < 0:
        return False
    if not free(lv, outlet) or outlet in wet:
        return False
    if not lv.arrow_ok(outlet, exit_d, rev):
        return False
    return True


def portal_right_overflow(lv, wet, outlet, gravity_d, rev):
    """出口格被堵住时，沿屏幕视角右侧 (gravity_d + 3) % 4 扫描最近可用空格；无则返回 -1。"""
    if outlet < 0 or lv.tiles[outlet] == "#":
        return -1
    screen_right = (gravity_d + 3) % 4
    cell = outlet
    for _ in range(lv.w + lv.h):
        nxt = lv.step(cell, screen_right)
        if nxt < 0 or not free(lv, nxt) or nxt in lv.portals or not lv.arrow_ok(nxt, screen_right, rev):
            return -1
        if nxt not in wet:
            return nxt
        cell = nxt
    return -1


def settle(lv, water, rider, d, rev):
    """单趟落定（定向传送门 + 出口右溢/穿透 + 全局多轮重力收敛 + 阀门弹回），与 Puzzle.cs 严格等价。"""
    water = list(water)
    proj = lambda c: X[d] * (c % lv.w) + Y[d] * (c // lv.w)
    wet = {c for c in water if c >= 0}
    guard = lv.w * lv.h * 4
    entered_by_water = [set() for _ in water]
    max_rounds = len(water) + 4
    for _ in range(max_rounds):
        any_moved = False
        order = [i for i in sorted(range(len(water)), key=lambda i: -proj(water[i])) if water[i] >= 0]
        for i in order:
            start_cell = water[i]
            wet.discard(start_cell)
            cell = start_cell
            entered = entered_by_water[i]
            hops = 0
            while hops < guard:
                hops += 1
                far = lv.portals.get(cell)
                if far is not None and lv.portal_dirs[cell] == d and cell not in entered:
                    exit_d = lv.portal_dirs[far]
                    outlet = lv.step(far, exit_d)
                    if can_portal_exit_land(lv, wet, outlet, exit_d, rev):
                        exit_land = outlet
                    else:
                        exit_land = portal_right_overflow(lv, wet, outlet, d, rev)
                    if exit_land >= 0:
                        entered.add(cell)
                        cell = exit_land
                        continue
                    # 出口及右侧均无空位：传送失效，直接穿过入口传送门继续下落
                nxt = lv.step(cell, d)
                if nxt < 0 or not lv.arrow_ok(nxt, d, rev):
                    break
                if not free(lv, nxt) or nxt in wet:
                    break
                cell = nxt
            water[i] = cell
            wet.add(cell)
            if cell != start_cell:
                any_moved = True
        if not any_moved:
            break
    # 阀格是通道不是水库：转向前进到阀里的水，在这里弹回入口侧
    for i, cell in enumerate(water):
        if cell < 0 or lv.arrow(cell) < 0 or lv.arrow_ok(cell, d, rev):
            continue
        for slot in (lv.step(cell, (d + 2) % 4), lv.step(cell, (d + 1) % 4),
                     lv.step(cell, (d + 3) % 4)):
            if not free(lv, slot) or lv.arrow(slot) >= 0 or slot in water:
                continue
            water[i] = slot
            break
    return tuple(water)


def fall(lv, st):
    water, rider, turn = st
    d = (6 - turn) % 4
    rev = False
    out = settle(lv, water, rider, d, rev)
    for _ in range(4):
        pressed = lv.reverse >= 0 and lv.reverse in out
        if pressed == rev:
            break
        rev = pressed
        out = settle(lv, water, rider, d, rev)
    return (out, rider, turn)


def apply(lv, st, mv):
    water, rider, turn = st
    if mv in (TURN, TURNLEFT):
        t = (turn + (1 if mv == TURN else 3)) % 4
        return fall(lv, (water, rider, t))
    d = (mv - turn + 4) % 4
    cell = water[rider]
    nxt = lv.step(cell, d)
    if nxt < 0:
        return None
    rev = lv.reverse >= 0 and lv.reverse in water
    if not lv.arrow_ok(nxt, d, rev):
        return None
    if nxt not in water:
        return None
    return fall(lv, (water, water.index(nxt), turn))


def won(lv, st):
    water, rider, turn = st
    return water[rider] == lv.exit


def key(st):
    water, rider, turn = st
    return (turn, water[rider], tuple(sorted(water)))


def solve(lv, limit=300000):
    start = fall(lv, lv.start)
    q, seen = deque([(start, "")]), {key(start)}
    while q:
        st, route = q.popleft()
        if won(lv, st):
            return route, len(seen)
        if len(seen) > limit:
            return None, len(seen)
        for mv in range(6):
            nxt = apply(lv, st, mv)
            if nxt is None or key(nxt) in seen:
                continue
            seen.add(key(nxt))
            q.append((nxt, route + str(mv)))
    return None, len(seen)


def dump(lv, st, tag):
    water, rider, turn = st
    g = [list(r) for r in lv.rows]
    for i, c in enumerate(water):
        if c >= 0:
            g[c // lv.w][c % lv.w] = "P" if i == rider else "~"
    print(f"   {tag}  turn={turn} 流向={NAMES[(6 - turn) % 4]}")
    for r in g:
        print("      " + "".join(r))


def report(tag, rows, verbose=True):
    try:
        lv = Level(tag, rows)
        start = fall(lv, lv.start)
    except Exception as exc:
        print(f"\n--- {tag} --- 盘面错误: {exc}")
        return None
    if verbose:
        print(f"\n--- {tag} ---")
        for r in rows:
            print("   ", r)
    route, states = solve(lv)
    if route is None:
        print(f"   ❌ 无解（局面 {states}）")
        return None
    turns = route.count("4") + route.count("5")
    steps = len(route) - turns
    print(f"   par {turns} 转 / {steps} 步 = {len(route)}   局面 {states}")
    print(f"   路线: {' '.join(NAMES[int(c)] for c in route)}")
    return dict(lv=lv, route=route, turns=turns, steps=steps, states=states, start=start)


def play(rows, route=None):
    lv = Level("replay", rows)
    st = fall(lv, lv.start)
    dump(lv, st, "start")
    if route is None:
        route, _ = solve(lv)
        if route is None:
            print("无解")
            return
    for k, ch in enumerate(route):
        st = apply(lv, st, int(ch))
        dump(lv, st, f"{k + 1:>2} {NAMES[int(ch)]}")


CANDIDATES = {
    # ===== 回归：现有两关，核对引擎与 Unity 规则一致 =====
    "现在-07 只认一个方向": [
        "#########",
        "#####E###",
        "#####.###",
        "#...~P..#",
        "#.###^###",
        "#.###.###",
        "#.###.###",
        "#.....#.#",
        "#########",
    ],
    "现在-08 门在墙里": [
        "#########",
        "#~..#..##",
        "#~1.#..E#",
        "#P..#...#",
        "#~..#.2.#",
        "#~..#...#",
        "#########",
    ],
    # ===== 新 08：阀当挡板 + 门的出口跟着流向走 =====
    "新08-A": [
        "###########",
        "#.........#",
        "#.........#",
        "#.....2E#.#",
        "#..v......#",
        "#....1....#",
        "#.........#",
        "#..P~.....#",
        "###########",
    ],
    "新08-B": [
        "##########",
        "#.....^..#",
        "#..2...1.#",
        "#........#",
        "#........#",
        "#...E....#",
        "#.P~.#...#",
        "##########",
    ],
    # ===== 新 09：门环（水在门之间无限传送）+ 反向按钮当断环开关 =====
    "新09-A": [
        "############",
        "#..2.4.....#",
        "#..........#",
        "#..E.......#",
        "#..v..1....#",
        "#..........#",
        "#..3.......#",
        "#..........#",
        "#..P~...r..#",
        "############",
    ],
    # ===== 新 10：大盘全阀 =====
    "新10-A": [
        "###############",
        "#....^...^....#",
        "#.>>>>v>>>v>>>#",
        "#....^...^....#",
        "#.<<<<v<<<v<<<#",
        "#....^...^....#",
        "#.>>>>v>>>v>>>#",
        "#....^...^....#",
        "#.<<<<1<<<2<<<#",
        "#....P~.......#",
        "###############",
    ],
}

if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    if "--play" in sys.argv:
        for tag in args or list(CANDIDATES):
            print(f"\n########## {tag} ##########")
            play(CANDIDATES[tag])
    else:
        for tag, rows in CANDIDATES.items():
            if not args or tag in args:
                report(tag, rows)


# ---------------------------------------------------------------- 盘面生成器
import random


def rand_board(w, h, n_water, arrow_p, arrows=ARROW.keys(), fixed=None, portal=True,
               edge="all", seed=None):
    rng = random.Random(seed)
    g = [["#" if x in (0, w - 1) or y in (0, h - 1) else "." for x in range(w)] for y in range(h)]
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if rng.random() < arrow_p:
                g[y][x] = rng.choice(list(arrows))
    if fixed:
        for cell, ch in fixed.items():
            g[cell // w][cell % w] = ch
    free = [(x, y) for y in range(1, h - 1) for x in range(1, w - 1)
            if g[y][x] in ".1234" and (x, y) not in
            {(c % w, c // w) for c in (fixed or {})}]
    if len(free) < n_water + 3:
        return None
    # 鱼 + 水
    for _ in range(200):
        px, py = rng.choice(free)
        g[py][px] = "P"
        cells, cand = [(px, py)], [(px + 1, py), (px - 1, py), (px, py + 1), (px, py - 1)]
        rng.shuffle(cand)
        for cx, cy in cand:
            if len(cells) == n_water:
                break
            if g[cy][cx] == ".":
                g[cy][cx] = "~"
                cells.append((cx, cy))
        if len(cells) == n_water:
            break
        for cx, cy in cells[1:]:
            g[cy][cx] = "."
        g[py][px] = "."
    else:
        return None
    # 出口：离起点远
    spots = [(x, y) for (x, y) in free if g[y][x] == "."]
    rng.shuffle(spots)
    spots.sort(key=lambda c: -abs(c[0] - px) - abs(c[1] - py))
    if not spots:
        return None
    ex, ey = spots[0]
    g[ey][ex] = "E"
    if portal:
        spots = [(x, y) for (x, y) in free if g[y][x] == "."]
        if len(spots) < 4:
            return None
        (ax, ay), (bx, by) = rng.sample(spots, 2)
        g[ay][ax], g[by][bx] = "1", "2"
    return ["".join(r) for r in g]


def gen(tag, w, h, n_water, arrow_p, want, count=6, tries=4000, fixed=None, arrows=None):
    best = []
    for k in range(tries):
        rows = rand_board(w, h, n_water, arrow_p, fixed=fixed, seed=k,
                          arrows=arrows or ARROW.keys())
        if rows is None:
            continue
        try:
            lv = Level(tag, rows)
            start = fall(lv, lv.start)
        except Exception:
            continue
        route, _ = solve(lv, limit=60000)
        if route is None:
            continue
        turns = route.count("4") + route.count("5")
        steps = len(route) - turns
        if not (want[0] <= len(route) <= want[1]) or steps < 1:
            continue
        best.append((len(route), turns, steps, route, rows))
        if len(best) > 400:
            break
    best.sort()
    print(f"\n===== {tag}  候选 {len(best)} 张 =====")
    for n, (total, turns, steps, route, rows) in enumerate(best[:count]):
        print(f"[{n}] par {turns} 转 / {steps} 步 = {total}   路线 {' '.join(NAMES[int(c)] for c in route)}")
        for r in rows:
            print("    " + r)
    return best


# ---------------------------------------------------------------- 加料扫描
def scan(tag, base, want=(4, 7), count=8, glyphs="^>v<"):
    """在现有关卡的空地上加 1 格单向阀，看 par 怎么变。"""
    w = len(base[0])
    spots = [(x, y) for y in range(1, len(base) - 1) for x in range(1, w - 1) if base[y][x] == "."]
    out = []
    for (x, y) in spots:
        for g in glyphs:
            rows = [r for r in base]
            row = list(rows[y])
            row[x] = g
            rows[y] = "".join(row)
            try:
                lv = Level(tag, rows)
                start = fall(lv, lv.start)
            except Exception:
                continue
            route, _ = solve(lv, limit=40000)
            if route is None:
                continue
            turns = route.count("4") + route.count("5")
            steps = len(route) - turns
            if want[0] <= len(route) <= want[1]:
                out.append((len(route), turns, steps, (x, y, g), route, rows))
    out.sort()
    print(f"\n===== {tag} 加料候选 {len(out)} 张 =====")
    seen = set()
    shown = 0
    for total, turns, steps, mark, route, rows in out:
        sig = tuple(rows)
        if sig in seen:
            continue
        seen.add(sig)
        print(f"[{shown}] par {turns} 转 / {steps} 步 = {total}  加 {mark[2]}@{mark[0]},{mark[1]}  路线 {' '.join(NAMES[int(c)] for c in route)}")
        for r in rows:
            print("    " + r)
        shown += 1
        if shown >= count:
            break
    return out
