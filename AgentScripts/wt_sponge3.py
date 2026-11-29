"""第 02 关盘面穷举：在「水/鱼/出口」固定的前提下，枚举 2 块海绵 + 2 根地刺的位置。

评分目标（越靠前越好）：
  1. 可解，par 优先 3 转（保留原来的难度台阶）；
  2. 存在「水被吸干但鱼还活着」的分支，且越浅越好（<=2 步），这样玩家大概率会撞上；
  3. 海绵、地刺都承重（换成空地后最少转数变小）；
  4. 只留鱼脚下那格水时无解（两块水缺一不可）；
  5. 状态数适中（不要大到靠瞎试）。
"""
from itertools import combinations

from wt_sponge import LV, apply, fall, solve, turns_of, NAMES


def evaluate(rows):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None:
        return None
    route, states = solve(lv)
    if route is None:
        return None
    t = turns_of(route)

    # 最优解这一路上不能有水被吸干：海绵只该惩罚错步，不该是正解的一部分。
    cur = start
    for ch in route:
        cur, _ = apply(lv, cur, int(ch))
        if cur is None or any(c < 0 for c in cur[0]):
            return None

    # 吸水存活分支
    q, seen, drain = [(start, "")], {start}, None
    seen = {repr(start)}
    while q:
        st, r = q.pop(0)
        if any(c < 0 for c in st[0]):
            drain = r
            break
        for mv in range(6):
            nxt, _ = apply(lv, st, mv)
            if nxt is None:
                continue
            k = repr(nxt)
            if k in seen:
                continue
            seen.add(k)
            q.append((nxt, r + str(mv)))
    if drain is None:
        return None

    sponge_free = solve(LV([x.replace("A", ".") for x in rows]))[0]
    grate_free = solve(LV([x.replace("G", ".") for x in rows]))[0]
    if sponge_free is None or turns_of(sponge_free) >= t:
        return None
    if grate_free is None or turns_of(grate_free) >= t:
        return None

    cells = [p for p, c in enumerate("".join(rows)) if c in "P~"]
    if len(cells) != 2:
        return None
    keep = cells[0]
    grid = [list(x) for x in rows]
    for p in cells:
        grid[p // lv.w][p % lv.w] = "."
    grid[keep // lv.w][keep % lv.w] = "P"
    one = ["".join(x) for x in grid]
    if solve(LV(one))[0] is not None:
        return None

    first = []
    for mv in range(6):
        nxt, e = apply(lv, start, mv)
        first.append((NAMES[mv], e or "ok"))

    return dict(rows=rows, route=route, turns=t, steps=len(route) - t, states=states,
                drain=drain, sponge=turns_of(sponge_free), grate=turns_of(grate_free),
                first=first)


W, H = 7, 6
EXIT, P, TILDE = 12, 31, 24
empties = [x + y * W for y in range(1, H - 1) for x in range(1, W - 1)]
empties = [c for c in empties if c not in (EXIT, P, TILDE, 17)]  # 17=(2,3) 是原盘的内部挡墙

best = []
for sponge_cells in combinations(empties, 2):
    rest = [c for c in empties if c not in sponge_cells]
    for grate_cells in combinations(rest, 2):
        grid = [["."] * W for _ in range(H)]
        for x in range(W):
            grid[0][x] = grid[H - 1][x] = "#"
        for y in range(H):
            grid[y][0] = grid[y][W - 1] = "#"
        grid[2][3] = "#"  # 保留原盘挡墙
        grid[EXIT // W][EXIT % W] = "E"
        grid[P // W][P % W] = "P"
        grid[TILDE // W][TILDE % W] = "~"
        for c in sponge_cells:
            grid[c // W][c % W] = "A"
        for c in grate_cells:
            grid[c // W][c % W] = "G"
        rows = ["".join(r) for r in grid]
        data = evaluate(rows)
        if data is None:
            continue
        best.append(data)

print(f"命中 {len(best)} 张")

def score(d):
    return (abs(d["turns"] - 3), len(d["drain"]), d["states"])

best.sort(key=score)
print("drain 长度分布：", {n: sum(1 for d in best if len(d["drain"]) == n) for n in (2,3,4,5,6)})
for d in best[:10]:
    print()
    for r in d["rows"]:
        print("   ", r)
    print(f"   par {d['turns']}转/{d['steps']}步  {''.join(NAMES[int(c)] for c in d['route'])}"
          f"   吸水存活分支 {''.join(NAMES[int(c)] for c in d['drain'])}（{len(d['drain'])} 步）")
    print(f"   海绵→空地 {d['sponge']}转  地刺→空地 {d['grate']}转  状态 {d['states']}"
          f"   首步 {' '.join(n + '=' + v for n, v in d['first'])}")
