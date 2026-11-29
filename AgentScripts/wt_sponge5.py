"""第 02 关：找一块能让「吸水」真正成为可玩机制的盘面。

背景：现盘面里，任何一格水流进海绵时都必然是「载鱼那格」，
      于是吸水永远等于「转一下就炸」，玩家看不到水少一格，
      HUD 的 2/2 -> 1/2、水格淡出、湿海绵这些反馈全都走不到。

目标：盘面上存在一条**浅层、未通关、鱼还活着**的吸水分支
      （海绵吃掉的是不载鱼的那格水，水位 2/2 -> 1/2，局面变死水只能撤销）。

固定：7x6 边框、P(3,4) 载鱼水、~(3,3) 另一格水、E(5,1) 出口、#(3,2) 内部挡墙。
穷举：2 块海绵 A + 1~2 根地刺 G 在其余空格里的位置。

筛选：
  1. 开局落定态（settled），可解，par >= 2 转；
  2. 严格吸水分支：BFS 不扩展已通关局面，仍可达 water 含 -1 且鱼活着；
  3. 两块水缺一不可（删任一水 -> 无解）；
  4. 海绵承重（A->空地 par 变短）、地刺承重（G->空地 par 变短）；
  5. 正解路线本身不吸水。
"""
from collections import deque
from itertools import combinations

from wt_sponge import LV, apply, fall, key, solve, turns_of, settled, only_one, NAMES

W, H = 7, 6
FIXED = {(3, 4): "P", (3, 3): "~", (5, 1): "E", (3, 2): "#"}
INTERIOR = [(x, y) for y in range(1, H - 1) for x in range(1, W - 1)]
CAND = [c for c in INTERIOR if c not in FIXED]


def make_rows(sponges, grates):
    grid = [["#"] * W for _ in range(H)]
    for (x, y) in INTERIOR:
        grid[y][x] = "."
    for (x, y), ch in FIXED.items():
        grid[y][x] = ch
    for x, y in sponges:
        grid[y][x] = "A"
    for x, y in grates:
        grid[y][x] = "G"
    return ["".join(r) for r in grid]


def strict_drain(lv):
    """最短的一条「水被吸干、鱼活着、且尚未通关」路线。"""
    start, err = fall(lv, lv.start)
    if start is None:
        return None
    q = deque([(start, "")])
    seen = {key(start)}
    while q:
        st, route = q.popleft()
        if any(c < 0 for c in st[0]):
            return route, st
        if len(route) >= 8:
            continue
        for mv in range(6):
            nxt, _ = apply(lv, st, mv)
            if nxt is None:
                continue
            k = key(nxt)
            if k in seen:
                continue
            if nxt[0][nxt[1]] == lv.exit:   # 通关后继续转不算「正常游玩」
                continue
            seen.add(k)
            q.append((nxt, route + str(mv)))
    return None


def route_drains(lv, route):
    """正解路线执行过程中是否出现水被吸干。"""
    st, _ = fall(lv, lv.start)
    if st is None:
        return True
    for c in route:
        st, _ = apply(lv, st, int(c))
        if st is None:
            return True
        if any(w < 0 for w in st[0]):
            return True
    return False


def evaluate(rows):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None or not settled(lv, start):
        return None
    route, states = solve(lv)
    if route is None:
        return None
    t = turns_of(route)
    if t < 2 or route_drains(lv, route):
        return None
    d = strict_drain(lv)
    if d is None:
        return None
    sponge_free = solve(LV([r.replace("A", ".") for r in rows]))[0]
    grate_free = solve(LV([r.replace("G", ".") for r in rows]))[0]
    if sponge_free is None or turns_of(sponge_free) >= t:
        return None
    if grate_free is None or turns_of(grate_free) >= t:
        return None
    one_p = only_one(rows, "P")
    one_b = only_one(rows, "B")
    if one_p is None or one_b is None:
        return None
    if solve(LV(one_p))[0] is not None or solve(LV(one_b))[0] is not None:
        return None
    return dict(rows=rows, par=t, steps=len(route) - t, route=route, states=states,
                drain=d[0], drain_water=d[1][0], sponge=turns_of(sponge_free),
                grate=turns_of(grate_free))


def main():
    hits = []
    scanned = 0
    for sponges in combinations(CAND, 2):
        rest = [c for c in CAND if c not in sponges]
        for nG in (1, 2):
            for grates in combinations(rest, nG):
                scanned += 1
                m = evaluate(make_rows(sponges, grates))
                if m is not None:
                    hits.append(m)
    print(f"扫描 {scanned} 张，命中 {len(hits)} 张")
    if not hits:
        return
    pars = {}
    for m in hits:
        pars[m["par"]] = pars.get(m["par"], 0) + 1
    print("par 分布：", dict(sorted(pars.items())))
    ns = {}
    for m in hits:
        k = sum(r.count("G") for r in m["rows"])
        ns[k] = ns.get(k, 0) + 1
    print("地刺根数分布：", dict(sorted(ns.items())))
    hits.sort(key=lambda m: (m["par"], len(m["drain"]), m["steps"], m["states"]))
    for m in hits[:14]:
        print()
        for r in m["rows"]:
            print("   ", r)
        d = "".join(NAMES[int(c)] for c in m["drain"])
        route = "".join(NAMES[int(c)] for c in m["route"])
        print(f"   par {m['par']}转/{m['steps']}步  {route}   "
              f"吸水分支 {d} ({len(m['drain'])}步) 水={m['drain_water']}   "
              f"海绵→空地 {m['sponge']}转  地刺→空地 {m['grate']}转  状态 {m['states']}")


if __name__ == "__main__":
    main()
