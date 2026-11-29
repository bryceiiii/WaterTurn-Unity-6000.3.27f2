"""第 02 关「海绵吸水」盘面体检台。

盘面（落定态，7×6）：
    #######
    #....E#
    #..#A.#
    #..~A.#
    #.GPG.#
    #######

规则（与 Puzzle.cs 同步）：
  'A' 海绵：水流进海绵格 -> 这格水被吸干（永久消失）；载着鱼的水被吸 -> 鱼死。
  'G' 地刺：水照常流过；鱼所骑的水跨进地刺格 -> 鱼死。

跑法：python AgentScripts/wt_l2_sponge.py
"""
from wt_sponge import (LV, solve, fall, apply, won, settled, turns_of, NAMES,
                       TURN, TURNLEFT, UP, DOWN, LEFT, RIGHT)

ROWS = [
    "#######",
    "#....E#",
    "#..#A.#",
    "#..~A.#",
    "#.GPG.#",
    "#######",
]


def render(rows, st, w):
    cells = list("".join(rows))
    for p, t in enumerate(cells):
        if t == "P":
            cells[p] = "."
    for c in st[0]:
        if c >= 0:
            cells[c] = "~"
    cells[st[0][st[1]]] = "P"
    return ["".join(cells[y * w:(y + 1) * w]) for y in range(len(rows))]


def walk(rows, route):
    lv = LV(rows)
    st, _ = fall(lv, lv.start)
    out = [(st, "起手")]
    for ch in route:
        st, why = apply(lv, st, int(ch))
        if st is None:
            out.append((None, NAMES[int(ch)] + " 死:" + str(why)))
            return out
        out.append((st, NAMES[int(ch)]))
    return out


def variants(rows):
    """去掉一格水 / 去掉海绵 / 去掉地刺，看还能不能通。"""
    out = {}
    w = len(rows[0])
    cells = [(p, t) for p, t in enumerate("".join(rows)) if t in "P~"]
    for keep in cells:
        g = [list(r) for r in rows]
        for p, t in cells:
            g[p // w][p % w] = "."
        g[keep[0] // w][keep[0] % w] = "P"
        out["只剩水在" + str((keep[0] % w, keep[0] // w))] = ["".join(r) for r in g]
    out["海绵换空地"] = [r.replace("A", ".") for r in rows]
    out["地刺换空地"] = [r.replace("G", ".") for r in rows]
    return out


def main():
    lv = LV(ROWS)
    print("盘面:")
    for r in ROWS:
        print("   ", r)
    st, err = fall(lv, lv.start)
    print("\n落定态:", settled(lv, st), " 起始死:", err)
    route, states = solve(lv)
    print("最少解:", "".join(NAMES[int(c)] for c in route),
          f"  {turns_of(route)} 转 / {len(route) - turns_of(route)} 步   搜索状态 {states}")

    print("\n逐步:")
    for s, label in walk(ROWS, route):
        print("  ->", label)
        if s is None:
            break
        for r in render(ROWS, s, lv.w):
            print("     ", r)

    print("\n首步全表:")
    for mv in (UP, RIGHT, DOWN, LEFT, TURN, TURNLEFT):
        nxt, why = apply(lv, st, mv)
        if nxt is None:
            print(f"   {NAMES[mv]}  -> 非法/死亡 ({why})")
        else:
            print(f"   {NAMES[mv]}  -> 可解 {'是' if solve_from(nxt) else '否'}")

    print("\n承重测试:")
    for name, rows in variants(ROWS).items():
        sub = solve(LV(rows))[0]
        print(f"   {name:14s} -> " + ("无解" if sub is None else
              "".join(NAMES[int(c)] for c in sub) + f"  {turns_of(sub)} 转"))


def solve_from(st):
    from collections import deque
    lv = LV(ROWS)

    def key(s):
        return (s[2], s[0][s[1]], tuple(sorted(s[0])))
    q, seen = deque([st]), {key(st)}
    while q:
        cur = q.popleft()
        if won(lv, cur):
            return True
        for mv in range(6):
            nxt, _ = apply(lv, cur, mv)
            if nxt is None:
                continue
            k = key(nxt)
            if k in seen:
                continue
            seen.add(k)
            q.append(nxt)
    return False


if __name__ == "__main__":
    main()
