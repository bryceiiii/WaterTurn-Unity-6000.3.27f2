"""第 02 关「海绵与地刺」盘面搜索。

新增规则（对齐即将写入 Puzzle.cs 的语义）：
  'A' 海绵：水流进海绵格 -> 这一格水被吸干（消失）；载着鱼的水被吸 -> 鱼死。
           海绵格不是落点（水不会停在海绵上），鱼也不能游进去。
  'G' 地刺：水照常流过，鱼所骑的水跨进地刺格 -> 鱼死。（沿用现有规则）

筛选条件（用户三要求 + 机制承重）：
  1. 盘面正好 2 格水；
  2. 去掉任意一格水都无解（所以出口必须两块水都用到）；
  3. 可解、最少 >= 2 转（必须靠旋转）；
  4. 海绵承重：把 A 换成空地后解法变短；
  5. 地刺承重：把 G 换成空地后解法变短。
"""
import random
from collections import deque

UP, RIGHT, DOWN, LEFT, TURN, TURNLEFT = 0, 1, 2, 3, 4, 5
X = [0, 1, 0, -1]
Y = [-1, 0, 1, 0]
NAMES = {UP: "↑", RIGHT: "→", DOWN: "↓", LEFT: "←", TURN: "R", TURNLEFT: "Q"}


class LV:
    def __init__(self, rows, tag=""):
        self.rows = rows
        self.tag = tag
        self.w, self.h = len(rows[0]), len(rows)
        self.tiles = "".join(rows)
        self.exit = self.tiles.find("E")
        self.sponges = [p for p, t in enumerate(self.tiles) if t == "A"]
        water, rider = [], -1
        for p, t in enumerate(self.tiles):
            if t == "P":
                rider = len(water)
                water.append(p)
            elif t == "~":
                water.append(p)
        self.start = (tuple(water), rider, 0, False)


def step(lv, pos, d):
    x, y = pos % lv.w + X[d], pos // lv.w + Y[d]
    return -1 if x < 0 or x >= lv.w or y < 0 or y >= lv.h else x + y * lv.w


def free(lv, cell):
    if cell < 0:
        return False
    t = lv.tiles[cell]
    return t not in "#A"


def fall(lv, st):
    water, rider, turn, _ = st
    d = (6 - turn) % 4
    water = list(water)
    proj = lambda c: X[d] * (c % lv.w) + Y[d] * (c // lv.w)
    order = sorted([i for i in range(len(water)) if water[i] >= 0], key=lambda i: -proj(water[i]))
    wet = {c for c in water if c >= 0}
    for i in order:
        wet.discard(water[i])
        cell = water[i]
        eaten = False
        guard = 0
        while guard < lv.w * lv.h * 2:
            guard += 1
            nxt = step(lv, cell, d)
            if nxt < 0:
                break
            if lv.tiles[nxt] == "A":
                if i == rider:
                    return None, "sponge"
                eaten = True
                break
            if not free(lv, nxt) or nxt in wet:
                break
            if i == rider and lv.tiles[nxt] == "G":
                return None, "grate"
            cell = nxt
        water[i] = -1 if eaten else cell
        if water[i] >= 0:
            wet.add(water[i])
    return (tuple(water), rider, turn, water[rider] == lv.exit), None


def apply(lv, st, mv):
    water, rider, turn, pearl = st
    if mv in (TURN, TURNLEFT):
        return fall(lv, (water, rider, (turn + (1 if mv == TURN else 3)) % 4, pearl))
    d = (mv - turn + 4) % 4
    nxt = step(lv, water[rider], d)
    if nxt < 0 or nxt not in water:
        return None, "dry"
    if lv.tiles[nxt] == "G":
        return None, "grate"
    return (water, water.index(nxt), turn, pearl), None


def won(lv, st):
    return st[0][st[1]] == lv.exit


def key(st):
    return (st[2], st[0][st[1]], tuple(sorted(st[0])))


def solve(lv):
    start, err = fall(lv, lv.start)
    if start is None:
        return None, 0
    q, seen = deque([(start, "")]), {key(start)}
    while q:
        st, route = q.popleft()
        if won(lv, st):
            return route, len(seen)
        for mv in range(6):
            nxt, _ = apply(lv, st, mv)
            if nxt is None:
                continue
            k = key(nxt)
            if k in seen:
                continue
            seen.add(k)
            q.append((nxt, route + str(mv)))
    return None, len(seen)


def turns_of(route):
    return route.count("4") + route.count("5") if route else None


def settled(lv, st):
    return sorted(c for c in st[0] if c >= 0) == sorted(lv.start[0])


def only_one(rows, keep):
    """只保留一格水（keep='P' 或 'B'）后的盘面。"""
    out = []
    others = []
    for r in rows:
        out.append(list(r))
    water_cells = [(p, t) for p, t in enumerate("".join(rows)) if t in "P~"]
    if len(water_cells) != 2:
        return None
    a, b = water_cells
    keep_cell, drop_cell = (a, b) if keep == "P" else (b, a)
    for p, t in water_cells:
        out[p // len(rows[0])][p % len(rows[0])] = "."
    # 保留水块上放鱼
    out[keep_cell[0] // len(rows[0])][keep_cell[0] % len(rows[0])] = "P"
    return ["".join(r) for r in out]


def metrics(rows, verbose=False):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None:
        return None
    if not settled(lv, start):
        return None
    route, states = solve(lv)
    if route is None:
        return None
    t = turns_of(route)
    if t < 2:
        return None
    if solve(LV(only_one(rows, "P")))[0] is not None:
        return None
    if solve(LV(only_one(rows, "B")))[0] is not None:
        return None
    sponge_free = solve(LV([r.replace("A", ".") for r in rows]))[0]
    spike_free = solve(LV([r.replace("G", ".") for r in rows]))[0]
    if sponge_free is None or turns_of(sponge_free) >= t:
        return None
    if spike_free is None or turns_of(spike_free) >= t:
        return None
    steps = len(route) - t
    if verbose:
        for r in rows:
            print("   ", r)
        print(f"    par {t}转/{steps}步  {''.join(NAMES[int(c)] for c in route)}"
              f"   海绵换空地 {turns_of(sponge_free)}转  地刺换空地 {turns_of(spike_free)}转"
              f"   状态 {states}")
    return dict(rows=rows, turns=t, steps=steps, route=route, states=states,
                sponge_free=turns_of(sponge_free), spike_free=turns_of(spike_free))


def sample(rng, water=2, sponge=2, spike=2, inner_wall=3):
    w, h = 7, 6
    cells = [(x, y) for y in range(1, h - 1) for x in range(1, w - 1)]
    rng.shuffle(cells)
    grid = [["#"] * w for _ in range(h)]
    for x, y in cells:
        grid[y][x] = "."
    picks = cells[:water + sponge + spike + inner_wall + 1]
    kinds = ["P"] + ["~"] * (water - 1) + ["A"] * sponge + ["G"] * spike + ["."] * inner_wall + ["E"]
    # 出口单独挑一个离起点远的位置
    body = picks[:water + sponge + spike + inner_wall]
    exit_cell = None
    rest = [c for c in cells if c not in body]
    if not rest:
        return None
    rng.shuffle(rest)
    exit_cell = rest[0]
    kinds_body = ["P"] + ["~"] * (water - 1) + ["A"] * sponge + ["G"] * spike + ["."] * inner_wall
    rng.shuffle(kinds_body)
    for (x, y), k in zip(body, kinds_body):
        grid[y][x] = k
    grid[exit_cell[1]][exit_cell[0]] = "E"
    return ["".join(r) for r in grid]


def search(n=200000, seed=7, verbose=False):
    rng = random.Random(seed)
    hits, seen = [], set()
    for i in range(n):
        rows = sample(rng)
        if rows is None:
            continue
        sig = tuple(rows)
        if sig in seen:
            continue
        seen.add(sig)
        m = metrics(rows)
        if m is None:
            continue
        hits.append(m)
        if verbose:
            print(f"[{len(hits)}] {m['turns']}转/{m['steps']}步")
            for r in rows:
                print("   ", r)
        if len(hits) >= 12:
            break
    print(f"\n扫描 {len(seen)} 张，命中 {len(hits)} 张")
    hits.sort(key=lambda m: (m["turns"], m["steps"], m["states"]))
    for m in hits[:12]:
        print()
        for r in m["rows"]:
            print("   ", r)
        print(f"    par {m['turns']}转/{m['steps']}步  {''.join(NAMES[int(c)] for c in m['route'])}"
              f"   海绵 {m['sponge_free']}转  地刺 {m['spike_free']}转  状态 {m['states']}")
    return hits


if __name__ == "__main__":
    search()
