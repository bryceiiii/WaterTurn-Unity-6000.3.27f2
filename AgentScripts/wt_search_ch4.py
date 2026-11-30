"""第4章 17-20 关盘面搜索（骨架 + 严格筛选）。

筛选条件：
  - 起点落定态与盘面一致（玩家看到=作者画的）
  - 可解且 par 落在目标区间（总步含转）
  - 机制承重：去掉关键材料后 par 变长或无解
  - 箱子最终压在重压板 X 上（回放求解路线末态确认）

用法：python wt_search_ch4.py 17 [seed]
"""
import random
import sys
from wt_full import Level, fall, solve, par, apply, NAMES

W, H = 9, 7


def frame_empty(w=W, h=H):
    g = [["#" for _ in range(w)] for _ in range(h)]
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            g[y][x] = "."
    return g


def cells_inner(w=W, h=H):
    return [(x, y) for y in range(1, h - 1) for x in range(1, w - 1)]


def make(rows):
    return ["".join(r) for r in rows]


def solve_rows(rows, limit=60000):
    try:
        lv = Level("e", rows)
        st, err = fall(lv, lv.start)
    except Exception:
        return None
    if st is None:
        return None
    route, states, err = solve(lv, limit=limit)
    if route is None:
        return None
    return dict(lv=lv, start=st, route=route, states=states, p=par(route))


def settled_ok(lv, st):
    want = sorted(p for p, t in enumerate(lv.tiles) if t in "P~Bo")
    got = sorted(c for c in st[0] if c >= 0)
    return want == got


def replay_end(lv, st, route):
    for ch in route:
        st, _ = apply(lv, st, int(ch))
        if st is None:
            return None
    return st


def mech_par(rows, replacements):
    rr = [list(r) for r in rows]
    for old, new in replacements:
        rr = [[c if c != old else new for c in row] for row in rr]
    r = solve_rows(make(rr), limit=30000)
    return None if r is None else r["p"]


def gen_with(rng, spec):
    g = frame_empty()
    cs = cells_inner()
    rng.shuffle(cs)
    quota = list(spec["fixed"])
    for k, cnt in spec.get("extra", []):
        quota += [k] * cnt
    if len(quota) > len(cs):
        return None
    for (x, y), k in zip(cs, quota):
        g[y][x] = k
    return make(g)


def search17(n=20000, seed=1):
    rng = random.Random(seed)
    spec = dict(fixed=["P", "B", "X", "D", "E"],
                extra=[("o", 2), ("~", 2), ("#", (0, 2))])
    hits, seen = [], set()
    for it in range(n):
        # 处理随机数量的墙
        s2 = dict(fixed=spec["fixed"], extra=spec["extra"][:2] + [("#", rng.randint(0, 2))])
        rows = gen_with(rng, s2)
        if rows is None:
            continue
        sig = tuple(rows)
        if sig in seen:
            continue
        seen.add(sig)
        r = solve_rows(rows)
        if r is None or not settled_ok(r["lv"], r["start"]):
            continue
        if not (5 <= r["p"][0] <= 7):
            continue
        # 箱子末态压在压板上
        end = replay_end(r["lv"], r["start"], r["route"])
        if end is None:
            continue
        plates = r["lv"].plates
        if not plates or not all(pl in end[2] for pl in plates):
            continue
        # 压板承重：去 X → 无解或变长
        nx = mech_par(rows, [("X", ".")])
        if nx is not None and nx[0] <= r["p"][0]:
            continue
        # 泉眼承重：去 o → 无解或变长
        no = mech_par(rows, [("o", ".")])
        if no is None or no[0] <= r["p"][0]:
            continue
        hits.append(dict(rows=rows, p=r["p"], route=r["route"], states=r["states"],
                         noplate=nx, nospring=no))
        if len(hits) >= 25:
            break
    return hits, seen


def dump(hits, label):
    print(f"\n===== {label} 命中 {len(hits)} =====")
    hits.sort(key=lambda m: (m["p"][0], m["states"]))
    for m in hits[:15]:
        print(f"  par {m['p'][0]}总/{m['p'][1]}转/{m['p'][2]}步  "
              f"路线 {''.join(NAMES[int(c)] for c in m['route'])}  "
              f"去X {m.get('noplate')} 去o {m.get('nospring')} 状态 {m['states']}")
        for r in m["rows"]:
            print("     ", r)


if __name__ == "__main__":
    which = sys.argv[1] if len(sys.argv) > 1 else "17"
    seed = int(sys.argv[2]) if len(sys.argv) > 2 else 1
    if which == "17":
        hits, seen = search17(seed=seed)
        dump(hits, "17 静水推箱上压板")
        print("扫描盘面", len(seen))
