"""主线关卡校验 —— 盘面直接读 Assets/WaterTurn/Campaign.cs，不手抄。

规则引擎复用 wt_ch912.py（与 Assets/WaterTurn/Puzzle.cs 同规则）。
改完 Campaign.cs 之后跑一次，就能确认：

  1. 每一关都能解（solve 能找到路线）
  2. 每一关都是「落定态」——开局 fall 之后水位不变，
     玩家看到的就是作者画的那张图（用 S / d 的关跳过，因为
     「水压在感应格上」没法用 ASCII 表达）
  3. 每关的最少转数，用来检查章内难度是不是递增

用法：
    python wt_campaign.py            # 全部关卡，按章分组
    python wt_campaign.py --flat     # 只列 par，不分组
    python wt_campaign.py 12         # 只看第 12 关
"""
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from wt_ch912 import Level, fall, solve, NAMES  # noqa: E402

CAMPAIGN = Path(__file__).resolve().parent.parent / "Assets" / "WaterTurn" / "Campaign.cs"


def read_campaign():
    src = CAMPAIGN.read_text(encoding="utf-8")
    visible = int(re.search(r"VisibleLevels\s*=\s*(\d+)", src).group(1))
    per = int(re.search(r"LevelsPerChapter\s*=\s*(\d+)", src).group(1))
    chapters = re.search(r"Chapters\s*=\s*\{(.*?)\};", src, re.S).group(1)
    names = re.findall(r'"([^"]+)"', chapters)
    body = src[src.index("Levels ="):]
    entries = re.findall(
        r'new Level\("([^"]+)",\s*"((?:[^"\\]|\\.)*)",\s*((?:"[^"]*",?\s*)+)\)', body)
    levels = []
    for name, hint, rows in entries:
        levels.append((name, re.findall(r'"([^"]*)"', rows)))
    return visible, per, names, levels


def drift_of(lv, rows):
    """开局落定后水位是否还和盘面一致。含 S / d 的关跳过（ASCII 表达不了压着水的感应格）。"""
    if any(c in "Sd" for c in lv.tiles):
        return None
    st, err = fall(lv, lv.start)
    if st is None:
        return "起点即死 " + str(err)
    want = {p for p, t in enumerate(lv.tiles) if t in "P~Bo"}
    got = {c for c in st[0] if c >= 0}
    if got == want:
        return None
    moved = sorted(got ^ want)
    return "漂移 " + " ".join(f"({c % lv.w},{c // lv.w})" for c in moved)


def main():
    visible, per, chapter_names, levels = read_campaign()
    print(f"Campaign: {len(levels)} 关（正关 {visible}，每章 {per}），章节 {len(chapter_names)} 个\n")

    only = [a for a in sys.argv[1:] if not a.startswith("--")]
    flat = "--flat" in sys.argv
    bad = []
    chapter = -1

    for i, (name, rows) in enumerate(levels):
        num = f"{i + 1:02d}"
        if only and num not in only:
            continue
        if not flat:
            c = len(chapter_names) - 1 if i >= visible else i // per
            if c != chapter:
                chapter = c
                label = chapter_names[c] if c < len(chapter_names) else "?"
                print(f"\n── {label} ──")
        try:
            lv = Level(name, rows)
        except Exception as exc:
            print(f"{num} {name:<10} 盘面错误: {exc}")
            bad.append(num)
            continue
        route, states, err = solve(lv)
        if route is None:
            print(f"{num} {name:<10} {len(rows[0])}x{len(rows):<3} 无解 ({err})")
            bad.append(num)
            continue
        turns = route.count("4") + route.count("5")
        steps = len(route) - turns
        drift = drift_of(lv, rows)
        flag = "  ← " + drift if drift else ""
        if drift:
            bad.append(num)
        print(f"{num} {name:<10} {len(rows[0])}x{len(rows):<3} {turns} 转 / {steps} 步{flag}")

    print("\n" + ("全部通过" if not bad else "需要看: " + " ".join(bad)))


if __name__ == "__main__":
    main()
