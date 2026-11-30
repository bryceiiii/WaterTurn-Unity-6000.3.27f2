# -*- coding: utf-8 -*-
"""第4章(17-20关)严格承重搜索。
约束:
  - 机制承重: 去o(泉眼) 无解 或 par 明显变差(>=+2)
  - 20关海绵: 去A 后 par 变短(海绵挡住了捷径) 或 出现大量吸水死局
  - 去X / 去B 无解 (压板与箱子承重)
"""
import sys, random
sys.path.insert(0, '.')
from wt_full import Level, fall, solve, apply, NAMES, par


def strict_eval(rows, want_par, sponge_check=False):
    """返回 None(不合格) 或 dict"""
    joined = ''.join(rows)
    if 'o' not in joined:
        return None
    try:
        lv = Level('t', rows)
        st, e = fall(lv, lv.start)
    except Exception:
        return None
    if st is None:
        return None
    route, _, e = solve(lv, limit=60000)
    if route is None:
        return None
    p = par(route)
    if not (want_par[0] <= p[0] <= want_par[1]):
        return None
    # 箱子必须压上压板
    s = st
    for ch in route:
        s, _ = apply(lv, s, int(ch))
        if s is None:
            return None
    if not lv.plates or not all(pl in s[2] for pl in lv.plates):
        return None
    res = {'rows': rows, 'par': p, 'route': route}

    # 去 X / 去 B 无解
    for old in ('X', 'B'):
        rr = [[c if c != old else '.' for c in row] for row in rows]
        lv2 = Level('t', [''.join(r) for r in rr])
        st2, _ = fall(lv2, lv2.start)
        if st2 is None:
            return None
        r2, _, _ = solve(lv2, limit=60000)
        if r2 is not None:
            return None

    # 泉眼承重: 去 o 无解 或 par 增加至少 2
    rr = [[c if c != 'o' else '.' for c in row] for row in rows]
    lv2 = Level('t', [''.join(r) for r in rr])
    st2, _ = fall(lv2, lv2.start)
    if st2 is None:
        res['no_o'] = '无解'
    else:
        r2, _, _ = solve(lv2, limit=60000)
        if r2 is None:
            res['no_o'] = '无解'
        elif par(r2)[0] >= p[0] + 2:
            res['no_o'] = par(r2)[0]
        else:
            return None

    if sponge_check:
        joined = ''.join(rows)
        if 'A' not in joined:
            return None
        # 海绵承重: 去A后 par 变短(海绵挡捷径)
        rr = [[c if c != 'A' else '.' for c in row] for row in rows]
        lv2 = Level('t', [''.join(r) for r in rr])
        st2, _ = fall(lv2, lv2.start)
        if st2 is None:
            return None
        r2, _, _ = solve(lv2, limit=60000)
        if r2 is None or par(r2)[0] >= p[0]:
            return None
        res['no_A'] = par(r2)[0]
    return res


def search(base, spots, glyphs, want_par, n_iter, seed, sponge_check=False, n_hit=6):
    rng = random.Random(seed)
    found = []
    for it in range(n_iter):
        rows = [list(r) for r in base]
        for (y, x) in spots:
            rows[y][x] = rng.choice(glyphs)
        rows = [''.join(r) for r in rows]
        res = strict_eval(rows, want_par, sponge_check)
        if res:
            found.append(res)
            if len(found) >= n_hit:
                break
    return found


if __name__ == '__main__':
    which = sys.argv[1] if len(sys.argv) > 1 else '17'
    # 24关竖井骨架: 出口(5,6), 门D(3,5), 压板X/箱B在行5
    base = ['########', '#..??#.#', '#.####.#', '#..#PD.#',
            '##???#.#', '##XB?#E#', '########']
    spots = [(1, 3), (1, 4), (4, 2), (4, 3), (4, 4), (5, 4)]
    if which == '17':
        hits = search(base, spots, ['.~o'], (5, 7), 15000, 101)
    elif which == '18':
        # 鱼位置放行4中部, 泉眼更参与
        base18 = ['########', '#..??#.#', '#.####.#', '#..#.D.#',
                  '##???#.#', '##XB?#E#', '########']
        spots18 = [(1, 3), (1, 4), (4, 2), (4, 3), (4, 4), (5, 4)]
        # P 也参与随机 → 用带P的glyphs
        hits = search(base18, spots18, ['P', '~', 'o', 'o'], (8, 12), 15000, 202)
    elif which == '19':
        base19 = ['########', '#..??#.#', '#.####.#', '#..#PD.#',
                  '#???~#.#', '#XB<P#E#', '########']
        spots19 = [(1, 3), (1, 4), (4, 1), (4, 2), (4, 3)]
        hits = search(base19, spots19, ['.', '~', 'o', 'o', '>'], (8, 13), 15000, 303)
    elif which == '20':
        base20 = ['########', '#..??#.#', '#.####.#', '#P.#.D.#',
                  '##???#.#', '##XB?#E#', '########']
        spots20 = [(1, 3), (1, 4), (4, 2), (4, 3), (4, 4), (5, 4)]
        hits = search(base20, spots20, ['.', '~', 'o', 'A'], (13, 15), 20000, 404,
                      sponge_check=True)
    print('命中', len(hits))
    for res in hits:
        print('par', res['par'], ''.join(NAMES[int(c)] for c in res['route']),
              '去o', res['no_o'], ('去A ' + str(res.get('no_A')) if 'no_A' in res else ''))
        for r in res['rows']:
            print('   ', r)
