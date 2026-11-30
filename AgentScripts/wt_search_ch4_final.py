# -*- coding: utf-8 -*-
"""第4章四关最终搜索: 泉眼必须承重(去o无解或par+2), 加上各关专属机制。
骨架: 24关竖井(出口E在右下,门D单点), 箱子推上压板X。
"""
import sys, itertools
sys.path.insert(0, '.')
from wt_full import Level, fall, solve, apply, NAMES, par


def evaluate(rows, need):
    """need: dict(o=True/False, valve=True/False, sponge=True/False, par=(lo,hi))"""
    joined = ''.join(rows)
    if len(set(len(r) for r in rows)) != 1:
        return None
    try:
        lv = Level('t', rows)
        st, e = fall(lv, lv.start)
    except Exception:
        return None
    if st is None:
        return None
    rt, _, _ = solve(lv, limit=60000)
    if rt is None:
        return None
    p = par(rt)
    lo, hi = need['par']
    if not (lo <= p[0] <= hi):
        return None
    s = st
    for ch in rt:
        s, _ = apply(lv, s, int(ch))
        if s is None:
            return None
    if not lv.plates or not all(pl in s[2] for pl in lv.plates):
        return None
    res = {'par': p, 'route': ''.join(NAMES[int(c)] for c in rt)}

    # 去X / 去B 无解
    for old in ('X', 'B'):
        rr = [[c if c != old else '.' for c in row] for row in rows]
        lv2 = Level('t', [''.join(r) for r in rr])
        st2, _ = fall(lv2, lv2.start)
        if st2 is None:
            return None
        r2, _, _ = solve(lv2, limit=60000)
        if r2 is not None:
            return None

    # 泉眼承重
    if need.get('o'):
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

    # 阀承重(去阀无解或par+2)
    if need.get('valve'):
        import wt_full
        wt_full.CONDUIT_LOG.clear()
        s = st
        for ch in rt:
            s, _ = apply(lv, s, int(ch))
        if not wt_full.CONDUIT_LOG:
            return None
        rr = [[('.' if c in '^>v<' else c) for c in row] for row in rows]
        lv2 = Level('t', [''.join(r) for r in rr])
        st2, _ = fall(lv2, lv2.start)
        if st2 is None:
            res['no_valve'] = '无解'
        else:
            r2, _, _ = solve(lv2, limit=60000)
            if r2 is None:
                res['no_valve'] = '无解'
            elif par(r2)[0] >= p[0] + 2:
                res['no_valve'] = par(r2)[0]
            else:
                return None

    # 海绵承重(去A出现更短捷径 par 变小)
    if need.get('sponge'):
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


if __name__ == '__main__':
    which = sys.argv[1] if len(sys.argv) > 1 else '17'
    # 骨架行5: #X B o #E# -> 压板X(1), 箱B(2), 泉眼o(3)
    # 可变左上行1的水/泉眼; 行4的通路; 行5后段
    base17 = ['########', '#..??#.#', '#.####.#', '#..#PD.#', '##...#.#', '#XBo.#E#', '########']
    if which == '17':
        need = {'o': True, 'par': (5, 8)}
        variants = []
        for a in '.~o':
            for b in '.~o':
                for c in '.~o':
                    rows = ['########', f'#..{a}{b}#.#', '#.####.#', '#..#PD.#',
                            f'##.{c}.#.#', '#XBo.#E#', '########']
                    variants.append(rows)
    elif which == '18':
        need = {'o': True, 'par': (8, 12)}
        variants = []
        # 鱼在行4, 更远; 泉眼在箱后
        for r4 in ['##ooP#.#', '##oPo#.#', '##Po.#.#', '#Poo.#.#', '##.Po#.#']:
            for r5 in ['#XBo.#E#', '#XBo~#E#', '#XBo.#E#']:
                rows = ['########', '#....#.#', '#.####.#', '#...#D.#', r4, r5, '########']
                if len(set(len(r) for r in rows)) == 1:
                    variants.append(rows)
    elif which == '19':
        need = {'o': True, 'valve': True, 'par': (8, 13)}
        variants = []
        # 输送阀: 箱B与压板X之间靠阀补水; 泉眼在鱼落点
        for r4 in ['#...~#.#', '#..~o#.#', '#..o~#.#', '#>o..#.#', '#o>..#.#']:
            for r5 in ['#XB<P#E#', '#XBoP#E#', '#XB>o#E#']:
                rows = ['########', '#....#.#', '#.####.#', '#..#PD.#', r4, r5, '########']
                if len(set(len(r) for r in rows)) == 1:
                    variants.append(rows)
    elif which == '20':
        need = {'o': True, 'sponge': True, 'par': (13, 16)}
        variants = []
        for r1 in ['#..A~#.#', '#..~A#.#', '#..Ao#.#', '#..oA#.#']:
            for r4 in ['##.~~#.#', '##A~~#.#', '##~A~#.#', '##o~~#.#']:
                for r5 in ['#XBo.#E#', '#XBo~#E#', '#XB~o#E#']:
                    rows = ['########', r1, '#.####.#', '#..#PD.#', r4, r5, '########']
                    if len(set(len(r) for r in rows)) == 1:
                        variants.append(rows)

    hits = []
    for rows in variants:
        res = evaluate(rows, need)
        if res:
            hits.append((res, rows))
    print(which, '命中', len(hits))
    for res, rows in hits[:12]:
        extra = ''
        if 'no_o' in res: extra += ' 去o=' + str(res['no_o'])
        if 'no_valve' in res: extra += ' 去阀=' + str(res['no_valve'])
        if 'no_A' in res: extra += ' 去A=' + str(res['no_A'])
        print('par', res['par'], res['route'], extra)
        for r in rows:
            print('   ', r)
