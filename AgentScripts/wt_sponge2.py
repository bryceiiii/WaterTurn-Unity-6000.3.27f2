"""第 02 关「海绵吸水」可见性改造：盘面候选评估。

问题：现盘面任何一格水进海绵，载鱼的那格必是同一格 -> 永远是「转一下就炸」，
      玩家看不到「水少了一格」这件事，海绵的「吸水」性质被死亡演出吞掉了。

目标：盘面里至少有一条**浅层分支**——海绵吃掉的是不载鱼的那格水，
      鱼活着、水位 2/2 -> 1/2、局面变成死水（只能撤销）。
      这条分支最好就是「开局顺手往右转」这种新手会走的错步。

评估指标：
  par        最优 转/步
  first      唯一可行首步
  drain      是否存在「水被吸干但鱼还活着」的可达局面，以及到达它需要几步
  sponge/grate 承重（换成空地后最少转数）
  one        只留一格水是否无解
"""
from itertools import product

from wt_sponge import LV, apply, fall, key, solve, turns_of, NAMES, UP, RIGHT, DOWN, LEFT, TURN, TURNLEFT


def reachable(lv):
    """BFS 所有可达局面（活着），返回 [(state, route)]。"""
    start, err = fall(lv, lv.start)
    if start is None:
        return []
    q, seen, out = [(start, "")], {key(start)}, [(start, "")]
    while q:
        st, route = q.pop(0)
        for mv in range(6):
            nxt, _ = apply(lv, st, mv)
            if nxt is None:
                continue
            k = key(nxt)
            if k in seen:
                continue
            seen.add(k)
            q.append((nxt, route + str(mv)))
            out.append((nxt, route + str(mv)))
    return out


def report(rows, verbose=True):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None:
        return None
    route, states = solve(lv)
    if route is None:
        data = dict(rows=rows, par=None, route=None, drain=None, first=None,
                    sponge=None, grate=None, one=None, states=states)
        if verbose:
            for r in rows:
                print("   ", r)
            print("   无解")
        return data

    t = turns_of(route)
    steps = len(route) - t

    # 首步表
    first = []
    for mv in range(6):
        nxt, err = apply(lv, start, mv)
        first.append((NAMES[mv], "死:" + err if nxt is None else "可走"))

    # drain：水变少但鱼还在
    drains = []
    for st, r in reachable(lv):
        if any(c < 0 for c in st[0]):
            drains.append((r, st[0]))
    drains.sort(key=lambda x: len(x[0]))

    sponge_free = solve(LV([r.replace("A", ".") for r in rows]))[0]
    grate_free = solve(LV([r.replace("G", ".") for r in rows]))[0]

    def only_one(keep):
        cells = [p for p, c in enumerate("".join(rows)) if c in "P~"]
        if len(cells) != 2:
            return None
        keep_cell = cells[0] if keep == "P" else cells[1]
        grid = [list(r) for r in rows]
        for p in cells:
            grid[p // lv.w][p % lv.w] = "."
        grid[keep_cell // lv.w][keep_cell % lv.w] = "P"
        return ["".join(r) for r in grid]

    one = solve(LV(only_one("P")))[0]

    data = dict(rows=rows, par=(t, steps), route=route, first=first,
                drain=drains[0] if drains else None,
                sponge=turns_of(sponge_free) if sponge_free else None,
                grate=turns_of(grate_free) if grate_free else None,
                one=one, states=states)

    if verbose:
        for r in rows:
            print("   ", r)
        print(f"   par {t}转/{steps}步  {''.join(NAMES[int(c)] for c in route)}   状态 {states}")
        print("   首步：" + "  ".join(f"{n}={v}" for n, v in first))
        if drains:
            r0, w0 = drains[0]
            print(f"   吸水存活分支：{''.join(NAMES[int(c)] for c in r0)}  水={w0}")
        else:
            print("   吸水存活分支：无（海绵永远只会炸鱼）")
        print(f"   海绵→空地 {data['sponge']}转   地刺→空地 {data['grate']}转   只留一格水 "
              f"{'无解' if one is None else '仍可解'}")
    return data


BASE = [
    "#######",
    "#....E#",
    "#..#A.#",
    "#..~A.#",
    "#.GPG.#",
    "#######",
]

CANDS = {
    "现盘面": BASE,
    # 海绵挪到鱼右边地面格：右转先喝掉下面那格（垫子），鱼活着被困
    "A": [
        "#######",
        "#....E#",
        "#..#A.#",
        "#..#..#",
        "#.GPA.#",
        "#######",
    ],
    # 保两根地刺，海绵挪到右下角：右转时垫子穿过地刺再被喝掉
    "B": [
        "#######",
        "#....E#",
        "#..#A.#",
        "#..#..#",
        "#.GPGA#",
        "#######",
    ],
    # 上格海绵 + 右下角海绵，地刺缩到一根
    "C": [
        "#######",
        "#....E#",
        "#..#A.#",
        "#..#..#",
        "#.G.AG#",
        "#######",
    ],
    # 只在鱼右侧一格放海绵（右转即吸水），另一根地刺留在左边
    "D": [
        "#######",
        "#....E#",
        "#..#..#",
        "#..#A.#",
        "#.GPG.#",
        "#######",
    ],
    # 地刺贴出口侧，海绵在鱼脚下左侧
    "E": [
        "#######",
        "#....E#",
        "#..#..#",
        "#..~A.#",
        "#.GPG.#",
        "#######",
    ],
}

if __name__ == "__main__":
    for name, rows in CANDS.items():
        print(f"\n===== {name} =====")
        report(rows)
