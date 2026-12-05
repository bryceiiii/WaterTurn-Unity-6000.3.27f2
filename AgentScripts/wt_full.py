"""统一求解器：复刻 Assets/WaterTurn/Puzzle.cs 权威规则 + 第19关「定向输送阀」新性质。

与之前零散脚本不同，本文件是 17-20 关设计的唯一 Python 真值源；
最终盘面仍要用 C# Puzzle.Solve（Unity execute_code）交叉验证。

符号：
  # 墙   . 地板   ~ 水   P 鱼   E 出口
  B 箱子（初始算一格水）   X 重压板（箱子压住 → 门永久开）   D 石门
  o 泉眼（死水/静水，永远有水、不滑动）   A 海绵（吸水，载鱼则死）
  ^ > v < 单向阀（顺箭头通水；下游有干箱子时触发「输送」：水跨越障碍直达箱子格）
  S 感应格（水压住永久开门）   s 时效感应格   K 珍珠   r 反向按钮   M 薄膜   1/2 门
  G 栅栏（过水不过鱼）   d 逆闸

「定向输送阀」精确规则（第19关新增，C# Puzzle.cs 同步实现）：
  水顺箭头方向进入阀格后，沿箭头方向扫描下游，找到第一个「干箱子格」
  （在 Boxes 中但当前 Water 里没有水的格子），水被直接输送到该格并停住。
  中间可跨越墙、空格等原本不通的格子。若下游无干箱子，退化为普通单向阀。
  这样鱼就能游到箱子格把推离水面的箱子继续推向目标。
"""
from collections import deque

UP, RIGHT, DOWN, LEFT, TURN, TURNLEFT = 0, 1, 2, 3, 4, 5
NAMES = {UP: "↑", RIGHT: "→", DOWN: "↓", LEFT: "←", TURN: "R", TURNLEFT: "Q"}
XS = [0, 1, 0, -1]
YS = [-1, 0, 1, 0]
ARROW = {"^": 0, ">": 1, "v": 2, "<": 3}


class Level:
    def __init__(self, name, rows):
        self.name, self.rows = name, rows
        self.w, self.h = len(rows[0]), len(rows)
        assert all(len(r) == self.w for r in rows), f"{name}: 行宽不一致"
        self.tiles = "".join(rows).replace("x", "X")
        self.exit = self.tiles.find("E")
        self.sensor = self.tiles.find("S")
        self.latch = self.tiles.find("s")
        self.pearl = self.tiles.find("K")
        self.reverse = self.tiles.find("r")
        self.inverted = "d" in self.tiles
        self.has_membrane = "M" in self.tiles
        self.membrane_limit = self.w * self.h
        self.plates = [p for p, t in enumerate(self.tiles) if t == "X"]
        self.sponges = [p for p, t in enumerate(self.tiles) if t == "A"]
        self.springs = [p for p, t in enumerate(self.tiles) if t == "o"]
        # 传送门按对配对 1<->2, 3<->4
        self.portals = {}
        for a, b in (("1", "2"), ("3", "4")):
            ma = [p for p, t in enumerate(self.tiles) if t == a]
            mb = [p for p, t in enumerate(self.tiles) if t == b]
            if ma and mb and len(ma) == len(mb) == 1:
                self.portals[ma[0]] = mb[0]
                self.portals[mb[0]] = ma[0]
        water, boxes, rider = [], [], -1
        for p, t in enumerate(self.tiles):
            if t == "P":
                rider = len(water)
            if t in "P~Bbo":
                water.append(p)
            if t in "BbC":
                boxes.append(p)
        boxes.sort()
        if rider < 0 or self.exit < 0:
            raise ValueError(f"{name}: 必须有 P 和 E")
        self.start = (tuple(water), rider, tuple(boxes), 0, self.inverted, False)

    def step(self, cell, d):
        x, y = cell % self.w + XS[d], cell // self.w + YS[d]
        return -1 if x < 0 or x >= self.w or y < 0 or y >= self.h else x + y * self.w

    def arrow(self, cell):
        return ARROW.get(self.tiles[cell], -1)

    def arrow_blocks(self, cell, d, rev):
        a = self.arrow(cell)
        if a < 0:
            return False
        return (a + (2 if rev else 0)) % 4 != d


def free(lv, cell, gate):
    if cell < 0:
        return False
    t = lv.tiles[cell]
    if t in "#MoA":
        return False
    if t in "Dd" and not gate:
        return False
    return True


def plates_pressed(lv, boxes):
    if not lv.plates:
        return False
    return all(p in boxes for p in lv.plates)


def reversed(lv, water):
    return lv.reverse >= 0 and lv.reverse in water


def portal_overflow(lv, wet, outlet, d, gate, fish, rev):
    cw, ccw = (d + 1) % 4, (d + 3) % 4
    c = cc = outlet
    while c >= 0 or cc >= 0:
        def side(frm, sd):
            if frm < 0:
                return -1
            n = lv.step(frm, sd)
            if not free(lv, n, gate) or lv.portals.get(n) is not None or lv.arrow_blocks(n, sd, rev):
                return -1
            if lv.tiles[n] == "G" and fish:
                return -1
            return n
        c = side(c, cw)
        cc = side(cc, ccw)
        if c >= 0 and c not in wet:
            return c
        if cc >= 0 and cc not in wet:
            return cc
    return -1


CONDUIT_LOG = []   # 调试：记录输送阀触发 (阀格, 目标格)


def conduit_target(lv, valve_cell, d, boxes, wet):
    """定向输送阀：从阀格沿 d 扫描，找第一个干箱子格（跨越墙等障碍）。"""
    cell = valve_cell
    for _ in range(lv.w * lv.h):
        nxt = lv.step(cell, d)
        if nxt < 0:
            return -1
        if nxt in boxes and nxt not in wet:
            CONDUIT_LOG.append((valve_cell, nxt))
            return nxt
        cell = nxt
    return -1


def fall(lv, st):
    water, rider, boxes, turn, gate, pearl = st
    d = (6 - turn) % 4
    guard = lv.w * lv.h * 4
    rev = reversed(lv, water)
    still = None
    still_gate, still_pearl = gate, pearl

    for _settle in range(4):
        gate = gate or plates_pressed(lv, boxes)
        water2 = list(water)
        pearl2 = pearl

        pass_water = water
        pass_pearl = pearl
        for _pass in range(3):
            water2 = list(pass_water)
            pearl2 = pass_pearl
            order = sorted(
                [i for i in range(len(water2)) if water2[i] >= 0],
                key=lambda i: -(XS[d] * (water2[i] % lv.w) + YS[d] * (water2[i] // lv.w)))
            wet = {c for c in water2 if c >= 0}
            for i in order:
                if water2[i] < 0:
                    continue
                if lv.tiles[water2[i]] == "o":
                    continue
                wet.discard(water2[i])
                cell = water2[i]
                eaten = False
                entered = set()
                last_dry = lv.portals.get(cell, -1)
                if lv.portals.get(cell) is None:
                    last_dry = cell
                hops = 0
                while hops < guard:
                    hops += 1
                    far = lv.portals.get(cell, -1)
                    if far >= 0:
                        if cell in boxes or far in boxes:
                            break
                        if not entered.add(cell):
                            if last_dry >= 0 and last_dry not in wet:
                                cell = last_dry
                            break
                        outlet = lv.step(far, d)
                        if not free(lv, outlet, gate) or outlet in boxes:
                            break
                        if outlet in wet:
                            outlet = portal_overflow(lv, wet, outlet, d, gate, i == rider, rev)
                            if outlet < 0:
                                break
                        cell = outlet
                        if lv.portals.get(cell) is None:
                            last_dry = cell
                        continue

                    if lv.portals.get(cell) is None:
                        last_dry = cell
                    nxt = lv.step(cell, d)
                    if nxt < 0:
                        break
                    if lv.arrow_blocks(nxt, d, rev):
                        break

                    # 定向输送阀：顺箭头进入阀格，下游有干箱子 → 水被输送过去并停住
                    if i != rider and lv.arrow(nxt) >= 0 and not lv.arrow_blocks(nxt, d, rev):
                        target = conduit_target(lv, nxt, d, boxes, wet)
                        if target >= 0:
                            cell = target
                            break

                    if lv.tiles[nxt] == "A":
                        if i == rider:
                            return None, "sponge"
                        eaten = True
                        break
                    if not free(lv, nxt, gate) or nxt in wet or nxt in boxes:
                        break
                    if i == rider and lv.tiles[nxt] == "G":
                        return None, "grate"
                    cell = nxt
                water2[i] = -1 if eaten else cell
                if water2[i] >= 0:
                    wet.add(water2[i])

            pearl2 = pearl2 or water2[rider] == lv.pearl
            if lv.inverted:
                open_now = lv.sensor < 0 or lv.sensor not in water2
                if open_now and not gate:
                    gate = True
                    pass_water = water2
                    pass_pearl = pearl2
                    continue
                gate = open_now
                break
            if lv.latch >= 0:
                pressed = lv.latch in wet
                if pressed and not gate:
                    gate = True
                    continue
                gate = pressed
                break
            if gate or lv.sensor < 0 or lv.sensor not in wet:
                break
            gate = True

        # 阀格弹回：落定后水停在阀里而当前朝向不允许流过时，退回入口侧
        for i in range(len(water2)):
            cell = water2[i]
            if cell < 0 or cell in boxes or lv.arrow(cell) < 0:
                continue
            if not lv.arrow_blocks(cell, d, rev):
                continue
            for slot in (lv.step(cell, (d + 2) % 4), lv.step(cell, (d + 1) % 4),
                         lv.step(cell, (d + 3) % 4)):
                if slot < 0 or not free(lv, slot, gate) or lv.arrow(slot) >= 0:
                    continue
                if slot in water2 or slot in boxes:
                    continue
                if i == rider and lv.tiles[slot] == "G":
                    continue
                water2[i] = slot
                break

        pearl2 = pearl2 or water2[rider] == lv.pearl
        still = water2
        still_gate, still_pearl = gate, pearl2
        pressed_now = lv.reverse >= 0 and lv.reverse in still
        if pressed_now == rev:
            break

    return (tuple(still), rider, boxes, turn, still_gate, still_pearl), None


def apply(lv, st, mv):
    water, rider, boxes, turn, gate, pearl = st
    if mv in (TURN, TURNLEFT):
        t = (turn + (1 if mv == TURN else 3)) % 4
        return fall(lv, (water, rider, boxes, t, gate, pearl))
    d = (mv - turn + 4) % 4
    if water[rider] < 0:
        return None, "dead"
    cell = water[rider]
    nxt = lv.step(cell, d)
    if nxt < 0:
        return None, "dry"
    hops = 0
    while nxt >= 0 and lv.tiles[nxt] == "M" and hops < lv.membrane_limit:
        hops += 1
        nxt = lv.step(nxt, d)
    if nxt < 0:
        return None, "dry"
    if nxt not in boxes and lv.arrow_blocks(nxt, d, reversed(lv, water)):
        return None, "valve"
    if nxt not in water:
        return None, "dry"
    if lv.tiles[nxt] == "G":
        return None, "grate"
    hp = pearl or nxt == lv.pearl
    if nxt in boxes:
        dest = lv.step(nxt, d)
        if dest < 0 or dest in boxes or lv.tiles[dest] in "#GEMA":
            return None, "crate"
        if lv.tiles[dest] in "Dd" and not gate:
            return None, "crate"
        nb = tuple(sorted(dest if b == nxt else b for b in boxes))
        return fall(lv, (water, water.index(nxt), nb, turn, gate, hp))
    return (water, water.index(nxt), boxes, turn, gate, hp), None


def won(lv, st):
    water, rider, boxes, turn, gate, pearl = st
    return water[rider] == lv.exit and not (lv.pearl >= 0 and not pearl)


def key(st):
    water, rider, boxes, turn, gate, pearl = st
    return (turn, boxes, gate, pearl, water[rider], tuple(sorted(water)))


def solve(lv, limit=400000):
    start, err = fall(lv, lv.start)
    if start is None:
        return None, 0, err
    q, seen = deque([(start, "")]), {key(start)}
    while q:
        st, route = q.popleft()
        if won(lv, st):
            return route, len(seen), None
        if len(seen) > limit:
            return None, len(seen), "limit"
        for mv in range(6):
            nxt, _ = apply(lv, st, mv)
            if nxt is None:
                continue
            k = key(nxt)
            if k in seen:
                continue
            seen.add(k)
            q.append((nxt, route + str(mv)))
    return None, len(seen), "exhausted"


def par(route):
    if route is None:
        return None
    turns = route.count("4") + route.count("5")
    return len(route), turns, len(route) - turns


def show(rows, route=None):
    lv = Level("show", rows)
    st, err = fall(lv, lv.start)
    if st is None:
        print("起点即死:", err)
        return
    if route is None:
        route, _, err = solve(lv)
        if route is None:
            print("无解:", err)
            return

    def dump(s, tag):
        water, rider, boxes, turn, gate, pearl = s
        g = [list(r) for r in rows]
        for i, c in enumerate(water):
            if c < 0:
                continue
            g[c // lv.w][c % lv.w] = "P" if i == rider else "~"
        for b in boxes:
            g[b // lv.w][b % lv.w] = "B"
        print(f"  {tag:<3} turn={turn} 门={'开' if gate else '关'} 水={len([c for c in water if c >= 0])}")
        for r in g:
            print("      " + "".join(r))
    dump(st, "start")
    for ch in route:
        st, _ = apply(lv, st, int(ch))
        dump(st, NAMES[int(ch)])
    print("  won:", won(lv, st))


if __name__ == "__main__":
    rows = [
        "########",
        "#..X#E#",
        "#..#.##",
        "#.B..D#",
        "#..P..#",
        "########",
    ]
    lv = Level("test", rows)
    start, err = fall(lv, lv.start)
    print("起点:", start, err)
    route, states, err = solve(lv)
    print("解:", route, par(route), "状态", states, err)
    if route:
        show(rows, route)
