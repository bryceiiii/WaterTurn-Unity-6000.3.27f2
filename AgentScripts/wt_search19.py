"""第19关「定向输送阀」盘面搜索。

骨架：右侧竖井出口（列6，门D在(3,5)，出口E在(5,6)），压板X在下方。
中间开放区随机撒：鱼P、箱B、单向阀(^>v<)、水~、泉眼o、墙#。
筛选：
 - 可解，par 8-13
 - 箱子末态压在压板X上
 - 去X无解（压板承重）
 - 求解路线中输送阀触发过（干箱子被补水）或去阀后 par 变差
"""
import random
import sys
import wt_full
from wt_full import Level, fall, solve, apply, NAMES, par

W, H = 9, 7


def frame():
    g = [["#" for _ in range(W)] for _ in range(H)]
    for y in range(1, H - 1):
        for x in range(1, W - 1):
            g[y][x] = "."
    # 右侧竖井：列7墙，列6通道但(4,6)(2,6)由墙控，门D唯一入口
    return g


def make(g):
    return ["".join(r) for r in g]


def eval_board(rows):
    try:
        lv = Level("t", rows)
        st, err = fall(lv, lv.start)
    except Exception:
        return None
    if st is None:
        return None
    wt_full.CONDUIT_LOG.clear()
    route, states, err = solve(lv, limit=40000)
    if route is None:
        return None
    p = par(route)
    if not (8 <= p[0] <= 13):
        return None
    s = st
    for ch in route:
        s, _ = apply(lv, s, int(ch))
        if s is None:
            return None
    if not lv.plates or not all(pl in s[2] for pl in lv.plates):
        return None
    used_conduit = len(wt_full.CONDUIT_LOG) > 0
    # 去X
    rr = [[c if c != "X" else "." for c in row] for row in rows]
    lv2 = Level("t", make(rr)); st2, _ = fall(lv2, lv2.start)
    if st2 is None:
        no_x = None
    else:
        rt2, _, _ = solve(lv2, limit=40000)
        no_x = par(rt2) if rt2 else None
    if no_x is not None:  # 去X必须无解
        return None
    # 去阀：把所有箭头换地板，看是否变差/无解
    rr2 = [[("." if c in "^>v<" else c) for c in row] for row in rows]
    lv3 = Level("t", make(rr2)); st3, _ = fall(lv3, lv3.start)
    if st3 is None:
        no_valve = None
    else:
        rt3, _, _ = solve(lv3, limit=40000)
        no_valve = par(rt3) if rt3 else None
    return dict(rows=rows, p=p, route=route, conduit=used_conduit,
                no_x=no_x, no_valve=no_valve, states=states,
                clog=list(wt_full.CONDUIT_LOG[:4]))


def search(n=8000, seed=1):
    rng = random.Random(seed)
    hits, seen = [], set()
    for it in range(n):
        g = frame()
        cells = [(x, y) for y in range(1, H - 1) for x in range(1, W - 1)]
        rng.shuffle(cells)
        # 固定：鱼、箱、压板、门D、出口E
        quota = ["P", "B", "X", "D", "E"]
        # 阀 1-2 个，水 2-4，泉眼 0-2，墙若干
        quota += [rng.choice("^>v<") for _ in range(rng.randint(1, 2))]
        quota += ["~"] * rng.randint(2, 4)
        quota += ["o"] * rng.randint(0, 2)
        quota += ["#"] * rng.randint(0, 3)
        if len(quota) > len(cells):
            continue
        for (x, y), k in zip(cells, quota):
            g[y][x] = k
        rows = make(g)
        sig = tuple(rows)
        if sig in seen:
            continue
        seen.add(sig)
        m = eval_board(rows)
        if m is None:
            continue
        hits.append(m)
        if len(hits) >= 20:
            break
    return hits, seen


def dump(hits):
    print(f"\n===== 19 命中 {len(hits)} =====")
    hits.sort(key=lambda m: (not m["conduit"], m["p"][0], m["states"]))
    for m in hits[:15]:
        print(f"  par {m['p'][0]}总/{m['p'][1]}转/{m['p'][2]}步  "
              f"路线 {''.join(NAMES[int(c)] for c in m['route'])}  "
              f"输送={m['conduit']} 去X={m['no_x']} 去阀={m['no_valve']} 事件={m['clog']}")
        for r in m["rows"]:
            print("     ", r)


if __name__ == "__main__":
    seed = int(sys.argv[1]) if len(sys.argv) > 1 else 1
    hits, seen = search(seed=seed)
    dump(hits)
    print("扫描", len(seen))
