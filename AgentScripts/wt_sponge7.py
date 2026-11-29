"""第 02 关：让「吸水」成为通关必经机制。

思路：不再把海绵当成「要避开的陷阱」，而是当成**必须动用的一次资源牺牲**——
      两块水里有一块是垫子，正解必须让海绵把它吸走，另一块水才能载鱼到出口。
      这样玩家在通关路线里必然看到：水格飞进海绵 -> 水 2/2 变 1/2 -> 海绵永久湿透，
      Paint 的淡出分支、HUD 掉数、Animate 的「海绵吸走了一格水」全部会被走到。

固定：7x6、P(3,4) 载鱼水、~(3,3) 垫子水、E(5,1)、(3,2) 内部挡墙。
穷举：2 块海绵 + 1~2 根地刺。

筛选：
  1. 开局落定态、可解、par 2~4 转；
  2. **正解路线中必须出现水被吸干**（且鱼活着、最后仍通关）；
  3. 两块水缺一不可；
  4. 海绵承重、地刺承重。
"""
from itertools import combinations

from wt_sponge import LV, apply, fall, solve, turns_of, settled, only_one, NAMES
from wt_sponge5 import make_rows, CAND


def drain_step_of(lv, route):
    """返回正解里第一次出现「水被吸干」的步号；没有则 -1。"""
    st, _ = fall(lv, lv.start)
    if st is None:
        return -1
    for i, c in enumerate(route):
        st, _ = apply(lv, st, int(c))
        if st is None:
            return -1
        if any(w < 0 for w in st[0]):
            return i
    return -1


def evaluate(rows):
    lv = LV(rows)
    start, err = fall(lv, lv.start)
    if start is None or not settled(lv, start):
        return None
    route, states = solve(lv)
    if route is None:
        return None
    t = turns_of(route)
    if t < 2 or t > 4:
        return None
    ds = drain_step_of(lv, route)
    if ds < 0:
        return None
    sponge_free = solve(LV([r.replace("A", ".") for r in rows]))[0]
    grate_free = solve(LV([r.replace("G", ".") for r in rows]))[0]
    if sponge_free is None or turns_of(sponge_free) >= t:
        return None
    if grate_free is None or turns_of(grate_free) >= t:
        return None
    one_p, one_b = only_one(rows, "P"), only_one(rows, "B")
    if one_p is None or one_b is None:
        return None
    if solve(LV(one_p))[0] is not None or solve(LV(one_b))[0] is not None:
        return None
    return dict(rows=rows, par=t, steps=len(route) - t, route=route,
                drain_step=ds, states=states, sponge=turns_of(sponge_free),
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
    hits.sort(key=lambda m: (m["par"], m["drain_step"], m["steps"], -m["states"]))
    for m in hits[:14]:
        print()
        for r in m["rows"]:
            print("   ", r)
        print(f"   par {m['par']}转/{m['steps']}步  "
              f"{''.join(NAMES[int(c)] for c in m['route'])}   "
              f"第 {m['drain_step'] + 1} 步吸水   "
              f"海绵→空地 {m['sponge']}转  地刺→空地 {m['grate']}转  状态 {m['states']}")


if __name__ == "__main__":
    main()
