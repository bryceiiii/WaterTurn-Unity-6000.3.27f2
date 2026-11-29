"""随机采样：找 par=3 且「首步/两步就能看到吸水」的盘面。"""
import random
from collections import deque

from wt_sponge import LV, apply, fall, key, solve, turns_of, settled, only_one, sample, NAMES
from wt_sponge5 import strict_drain, route_drains


def solvable_from(lv, st):
    q, seen = deque([st]), {key(st)}
    while q:
        s = q.popleft()
        if s[0][s[1]] == lv.exit:
            return True
        for mv in range(6):
            n, _ = apply(lv, s, mv)
            if n is None:
                continue
            k = key(n)
            if k in seen:
                continue
            seen.add(k)
            q.append(n)
    return False


def evaluate(rows):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None or not settled(lv, start):
        return None
    route, states = solve(lv)
    if route is None or turns_of(route) != 3 or route_drains(lv, route):
        return None
    d = strict_drain(lv)
    if d is None or len(d[0]) > 2:
        return None
    if solvable_from(lv, d[1]):     # 吸水后应是死水，只能撤销
        return None
    sponge_free = solve(LV([r.replace("A", ".") for r in rows]))[0]
    grate_free = solve(LV([r.replace("G", ".") for r in rows]))[0]
    if sponge_free is None or turns_of(sponge_free) >= 3:
        return None
    if grate_free is None or turns_of(grate_free) >= 3:
        return None
    one_p, one_b = only_one(rows, "P"), only_one(rows, "B")
    if one_p is None or one_b is None:
        return None
    if solve(LV(one_p))[0] is not None or solve(LV(one_b))[0] is not None:
        return None
    return dict(rows=rows, route=route, states=states, drain=d[0],
                drain_water=d[1][0], sponge=turns_of(sponge_free),
                grate=turns_of(grate_free))


def main(n=200000, seed=20261129):
    rng = random.Random(seed)
    hits, seen = [], set()
    for i in range(n):
        rows = sample(rng)
        if rows is None or tuple(rows) in seen:
            continue
        seen.add(tuple(rows))
        m = evaluate(rows)
        if m is not None:
            hits.append(m)
            if len(hits) >= 20:
                break
    print(f"采样 {len(seen)} 张，命中 {len(hits)} 张")
    hits.sort(key=lambda m: (len(m["drain"]), m["states"]))
    for m in hits[:12]:
        print()
        for r in m["rows"]:
            print("   ", r)
        print("   正解", "".join(NAMES[int(c)] for c in m["route"]),
              " 吸水", "".join(NAMES[int(c)] for c in m["drain"]),
              f"({len(m['drain'])}步) 水={m['drain_water']}",
              f" 海绵→空地 {m['sponge']}转 地刺→空地 {m['grate']}转 状态 {m['states']}")


if __name__ == "__main__":
    main()
