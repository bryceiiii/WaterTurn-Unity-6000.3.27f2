"""在「海绵固定在 18/25（原盘位置）」的前提下，只调两根地刺的位置。

诉求：
  - par 保持 3 转（难度台阶不变）；
  - 存在 <=2 步的「水被吸干但鱼还活着」分支（玩家顺手一按就能看到吸水）；
  - 正解一路上水不能被吸；
  - 两根地刺都承重、只留一格水无解。
"""
from itertools import combinations

from wt_sponge3 import evaluate, W, H, EXIT, P, TILDE

SPONGES = (18, 25)  # (2,4) (3,4)
empties = [x + y * W for y in range(1, H - 1) for x in range(1, W - 1)]
empties = [c for c in empties if c not in (EXIT, P, TILDE, 17) and c not in SPONGES]

hits = []
for grates in combinations(empties, 2):
    grid = [["."] * W for _ in range(H)]
    for x in range(W):
        grid[0][x] = grid[H - 1][x] = "#"
    for y in range(H):
        grid[y][0] = grid[y][W - 1] = "#"
    grid[2][3] = "#"
    grid[EXIT // W][EXIT % W] = "E"
    grid[P // W][P % W] = "P"
    grid[TILDE // W][TILDE % W] = "~"
    for c in SPONGES:
        grid[c // W][c % W] = "A"
    for c in grates:
        grid[c // W][c % W] = "G"
    rows = ["".join(r) for r in grid]
    d = evaluate(rows)
    if d and d["turns"] == 3:
        hits.append(d)

hits.sort(key=lambda d: (len(d["drain"]), d["states"]))
print(f"命中 {len(hits)} 张")
for d in hits[:8]:
    print()
    for r in d["rows"]:
        print("   ", r)
    print(f"   par {d['turns']}转/{d['steps']}步   吸水存活分支 {len(d['drain'])} 步"
          f"   海绵→空地 {d['sponge']}转  地刺→空地 {d['grate']}转  状态 {d['states']}")
