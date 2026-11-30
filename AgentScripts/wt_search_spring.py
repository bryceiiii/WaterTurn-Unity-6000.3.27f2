# -*- coding: utf-8 -*-
"""泉眼承重搜索: 泉眼=转弯后唯一常驻的水格, 鱼靠它落脚。
正确语义(见 wt_full.py apply:288): 鱼只能移到已有水的格子; fall 后普通水滑走, 泉眼 o 固定。
承重判定: 去o -> 无解 或 par 增加 >= 2
"""
import sys, random
sys.path.insert(0, '.')
from wt_full import Level, fall, solve, apply, NAMES, par


def eval_rows(rows):
    joined = ''.join(rows)
    if 'o' not in joined or 'P' not in joined:
        return None
    try:
        lv = Level('t', rows)
        st, e = fall(lv, lv.start)
    except Exception:
        return None
    if st is None:
        return None
    rt, _, _ = solve(lv, limit=40000)
    if rt is None:
        return None
    p = par(rt)
    s = st
    for ch in rt:
        s, _ = apply(lv, s, int(ch))
        if s is None:
            return None
    if not lv.plates or not all(pl in s[2] for pl in lv.plates):
        return None
    # 去o承重
    rr = [[c if c != 'o' else '.' for c in row] for row in rows]
    lv2 = Level('t', [''.join(r) for r in rr])
    st2, _ = fall(lv2, lv2.start)
    if st2 is None:
        noo = '无解'
    else:
        r2, _, _ = solve(lv2, limit=40000)
        if r2 is None:
            noo = '无解'
        elif par(r2)[0] >= p[0] + 2:
            noo = par(r2)[0]
        else:
            return None
    # 去X / 去B 承重
    for old in ('X', 'B'):
        rr = [[c if c != old else '.' for c in row] for row in rows]
        lv2 = Level('t', [''.join(r) for r in rr])
        st2, _ = fall(lv2, lv2.start)
        if st2 is None:
            return None
        r2, _, _ = solve(lv2, limit=40000)
        if r2 is not None:
            return None
    return p, ''.join(NAMES[int(c)] for c in rt), noo


def build(rng, base_str, spots, quota_pool):
    rows = [list(r) for r in base_str]
    pool = list(quota_pool)
    rng.shuffle(pool)
    for (y, x), k in zip(spots, pool):
        rows[y][x] = k
    return [''.join(r) for r in rows]


if __name__ == '__main__':
    # 24关竖井骨架, 左区全随机
    base = ['########', '#......#', '#.####.#', '#...#D.#',
            '##...#.#', '##...#E#', '########']
    spots = [(1, 1), (1, 2), (1, 3), (1, 4), (2, 1), (2, 5), (3, 1), (3, 2),
             (3, 4), (4, 1), (4, 2), (4, 3), (4, 4), (5, 1), (5, 2), (5, 3), (5, 4)]
    rng = random.Random(int(sys.argv[1]) if len(sys.argv) > 1 else 1)
    found = []
    for it in range(40000):
        quota = ['P', 'o', 'o', 'B', 'X', 'D', 'E'] + ['~'] * rng.randint(2, 4) + \
                ['.'] * (len(spots) - 7 - rng.randint(2, 4))
        # 保留骨架里的门/出口, 只撒其它
        pool = ['P', 'o', 'o', 'B', 'X'] + ['~'] * rng.randint(2, 4) + \
               ['.'] * (len(spots) - 5 - rng.randint(2, 4))
        rng.shuffle(pool)
        rows = [list(r) for r in base]
        for (y, x), k in zip(spots, pool):
            rows[y][x] = k
        rows = [''.join(r) for r in rows]
        res = eval_rows(rows)
        if res:
            found.append((res, rows))
            if len(found) >= 15:
                break
    print('命中', len(found))
    for res, rows in found:
        print('par', res[0], res[1], '去o', res[2])
        for r in rows:
            print('   ', r)
