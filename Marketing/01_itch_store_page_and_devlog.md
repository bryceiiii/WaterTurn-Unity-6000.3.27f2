# TideTurn (`《转潮》`) — itch.io 商店页重构 + Devlog #2 + YouTube 上传包

> 对应成品文件均已整理在 `Marketing/` 下：
> - HTML5 网页试玩包：`Marketing/TideTurn_WebGL_itch.zip`（29.68 MB，已内置 EN/中文 自动识别与底部键位栏）
> - 核心机制 GIF：`Marketing/media/gif_01_rotate_gate.gif`、`gif_02_portals_valves.gif`、`gif_03_full_combo.gif`
> - 横屏宣传片（YouTube / itch 嵌入 / B站）：`Marketing/media/TideTurn_Trailer_42s_1080p.mp4`
> - 竖屏短视频（YouTube Shorts / 小红书）：`Marketing/media/TideTurn_Short_Vertical_32s_1080x1920.mp4`

---

## 一、itch.io 后台基础设置（Edit Game）

- **Title**: `TideTurn`
- **Short description / tagline**（出现在站内搜索卡片和社交分享预览里，极重要）:
  ```
  Rotate the room 90°, shift gravity & water, and guide a stranded fish home. (Play in browser!)
  ```
- **Classification**: `Games`
- **Kind of project**: **`HTML`**（⚠️ 从 `Downloadable` 改为 `HTML`，即可在网页内嵌试玩的同时继续保留下方 Windows 下载包！）
- **Uploads**:
  1. 上传 `Marketing/TideTurn_WebGL_itch.zip` → 勾选 **`This file will be played in the browser`**，Display name 填 `TideTurn (WebGL - Play in Browser)`
  2. 保留原有的 `TideTurn.zip` (56 MB) → 勾选 **`Windows`**，Display name 填 `TideTurn v1.0 (Windows 64-bit)`
- **Embed options**:
  - Viewport dimensions: **`1152` × `690`**（或 `960` × `580`）
  - 勾选 **`Click to launch in fullscreen`** 或 **`Fullscreen button`**（建议勾选 **`Fullscreen button`** + **`Automatically start on page load` 不勾选**，用 itch 默认“Run game”按钮配合封面图，打开更快不卡顿）
  - 勾选 **`Scrollbars: Hide`**
- **Genre**: `Puzzle`
- **Tags（最多 10 个，按海外解谜玩家搜索热度精选）**:
  `2D`, `Pixel Art`, `Turn-based`, `Gravity`, `Logic`, `Singleplayer`, `Underwater`, `Atmospheric`, `Short`, `Unity`
  *(注：已默认选了 Genre = Puzzle，无需浪费 Tag 槽位再填 `Puzzle`，换上 `Logic` 和 `Short` 精准命中解谜高转化标签！)*
- **Gameplay video / trailer**: 填你上传到 YouTube 的 `TideTurn_Trailer_42s_1080p.mp4` 链接（itch.io 会在侧边栏/顶部直接展示播放按钮）
- **AI Disclosure（修正原页面拼写错误）**:
  - `Gnerative AI` → 改为 **`Generative AI`**

---

## 二、新版 itch.io 商店页正文（英文优先，中文紧随）

> 可直接粘贴进 itch.io Description 编辑器；在标注 `[插入 GIF]` 的位置，直接用编辑器工具栏插入对应 GIF 即可（强烈建议把 `gif_01_rotate_gate.gif` 放在第一段正下方，做到“首屏 3 秒看懂玩法”）。

```markdown
### Rotate the room 90°. Shift gravity and water. Guide the fish home.

**TideTurn (《转潮》)** is a turn-based 2D pixel spatial puzzle game built around one crisp idea: **you can only swim inside water — and you can rotate the entire underwater chamber 90° on any turn.**

The tide has receded, leaving a small fish stranded in dry sunken ruins. Each move, either swim to an adjacent water tile or rotate the whole room so gravity pulls water, crates, and triggers into new configurations.

**[插入 `gif_01_rotate_gate.gif` — 90° 旋转与水流触发石闸]**

> **Play free right here in your browser (WebGL), or download the Windows 64-bit build below!**  
> *Language note: Minimal story text is currently in Simplified Chinese, while all puzzles are 100% visual & logic-driven with full English controls displayed right below the game screen.*

---

### What's Inside

- **30 Hand-Crafted Puzzles**: 4 gentle tutorials + 25 main chambers across 5 chapters + 1 hidden Echo Lock level (Level 26).
- **Interactive Tidal Hall Hub**: Explore the sunken palace itself as a playable puzzle hub as the rising tide unlocks new wings.
- **Escalating Water Mechanics**: Sponges, spikes, timed switches & stone gates, one-way valves & reverse buttons, water portals, glowing water bridges, fixed springs, wooden crates, and pressure plates.

**[插入 `gif_02_portals_valves.gif` — 传送门与单向阀旋转联动]**

- **Player-Friendly Puzzle QoL**: Unlimited instant undo (hold `Z`), quick restart (`R`), 3-pearl step ratings, stuck warnings, and a built-in 2-step solver hint (`H`) if you ever hit a wall.
- **Atmospheric Presentation**: Opening & finale cinematics, underwater ambient BGM, and crisp pixel art.

**[插入 `gif_03_full_combo.gif` — 后期全机制联动关卡]**

---

### Controls

| Key | Action |
| :--- | :--- |
| **`WASD`** / **Arrow Keys** | Swim to adjacent water tile |
| **`Q`** | Rotate room **90° counter-clockwise** |
| **`E`** / **`Space`** | Rotate room **90° clockwise** |
| **`Z`** | Undo (hold for fast rewind) |
| **`R`** | Restart current level |
| **`H`** | Show 2-step hint |
| **`F`** / **`Enter`** | Interact / enter level in hub |
| **`Tab`** | View Tide Map |
| **`Esc`** | Pause / Chapter select |

---

### Thinking About a Full Steam Release — Your Feedback Helps!

TideTurn is a solo indie puzzle project. If you played a few levels:
- **Which level or mechanic was your favorite (or stumped you the most)?**
- **If I expand TideTurn into a full English + Chinese Steam release with more chapters and puzzles, would you wishlist it?**

Drop a comment below — I read every single one! And **Follow** my itch.io page to catch future updates.

---

## 中文简介｜《转潮 / TideTurn》

潮退了，海底石室只剩零散的水块，一只小鱼被困在干涸的遗迹里。  
**《转潮》**是一款以 **「TURN（旋转、回合、潮势逆转）」** 为核心的 2D 像素回合制空间解谜游戏：小鱼只能在水中游动，但你可以在任意回合将整座石室旋转 90°，借助重力改写水流、箱子与机关的排布。

- **30 个手打关卡**：4 关教学 + 五大章节 25 个主线关卡 + 1 个隐藏关（第 26 关「回潮锁」），含可交互的「潮汐大厅」枢纽。
- **层层递进的机关组合**：海绵、尖刺、限时按钮与石闸、单向阀与反转按钮、水传送门、水桥、固定泉眼、木箱推压机关。
- **顺手解谜体验**：无限长按撤销（`Z`）、一键重开（`R`）、三星珍珠步数评级、死局提醒、内置 2 步求解提示（`H`）。
- **现已支持浏览器直接试玩（WebGL）**，下方也提供 Windows 64 位本地解压版（运行 `WaterTurn.exe` 即可，若遇 Windows SmartScreen 提示请点「更多信息 → 仍要运行」）。

玩完欢迎在评论区告诉我你最喜欢哪一关、有没有卡关点，以及**如果后续推出含更多章节的 Steam 完整版，你是否愿意加入愿望单**！
```

---

## 三、itch.io Devlog #2（上传 WebGL 后立刻发，触发站内新动态推荐！）

- **Title**: `Play TideTurn Right in Your Browser! (WebGL Build Now Live)`
- **Classification**: `Major update`
- **Body**:
```markdown
Hey puzzle fans!

Based on early feedback, **TideTurn is now playable directly in your desktop browser via WebGL** — no 56 MB download or Windows SmartScreen popup required!

**[插入 `gif_01_rotate_gate.gif`]**

### What's New in This Update
- **Instant Browser Play (HTML5 / WebGL)**: Click **Run game** at the top of the page to dive straight into all 30 hand-crafted levels (4 tutorials + 25 main chambers across 5 chapters + 1 hidden level).
- **Bilingual Controls Bar**: Added an auto-detecting **English / 中文** controls bar right beneath the game frame (`WASD` Swim · `Q/E` Rotate 90° · `Z` Undo · `R` Restart · `H` Hint), so international players can solve every puzzle smoothly with zero language friction.
- **Windows Build Still Available**: Prefer offline native play? The Windows 64-bit `.zip` remains available for free download below.

If you give the browser build a spin, let me know in the comments how far you got — and whether you'd like to see an expanded **Steam version** with full English localization and new chapters!

---

**中文更新说明**：  
《转潮 / TideTurn》现已正式上线 **网页即点即玩（WebGL）版本**！点击页面上方按钮即可在电脑浏览器中直接体验全部 30 关（含内置 2 步提示与无限撤销），底部已补充中英双语键位栏。Windows 本地版依然保留在下方免费下载，欢迎在评论区留下你的通关体验与建议！
```

---

## 四、YouTube 上传包（横屏 Trailer + 竖屏 Shorts）

### 1. 横屏宣传片（用于嵌入 itch.io + YouTube 主频道）
- **视频文件**: `Marketing/media/TideTurn_Trailer_42s_1080p.mp4`
- **标题（Title）**:
  `TideTurn — Rotate the Room 90° to Shift Gravity & Water | Free Browser Puzzle Game`
- **简介（Description）**:
  ```text
  Play TideTurn FREE in your browser (or Windows): https://bryceiiii.itch.io/tideturn

  TideTurn (《转潮》) is a 2D pixel turn-based spatial puzzle game where you can only swim inside water—and you can rotate the entire underwater chamber 90° on any turn to shift gravity, rearrange water blocks, and trigger mechanisms.

  Features:
  - 30 hand-crafted levels (4 tutorials + 25 main levels across 5 chapters + 1 hidden level)
  - Sponges, stone gates, water portals, one-way valves, water bridges, springs & crates
  - Unlimited undo, 3-pearl ratings & built-in 2-step hint solver
  - 100% Free to play right in your browser on itch.io!

  Play now: https://bryceiiii.itch.io/tideturn

  #puzzlegame #indiegame #pixelart #itchio #webgame #turnbased #TideTurn
  ```
- **Tags**: `TideTurn, indie puzzle game, pixel art puzzle, itch.io free games, browser puzzle game, turn based puzzle, gravity puzzle, sokoban, thinky puzzle games, Unity indie game`
- **缩略图（Thumbnail）**: 推荐使用项目里已有的高清海报 [generated-images/WaterTurn-live-poster-v3.png](file:///d:/UnityProjects/WaterTurn-Unity-6000.3.27f2/generated-images/WaterTurn-live-poster-v3.png) 或 [generated-images/WaterTurn-gameplay-poster-v2.png](file:///d:/UnityProjects/WaterTurn-Unity-6000.3.27f2/generated-images/WaterTurn-gameplay-poster-v2.png)

### 2. 竖屏短片（YouTube Shorts）
- **视频文件**: `Marketing/media/TideTurn_Short_Vertical_32s_1080x1920.mp4`
- **标题**: `What if you could rotate the whole puzzle room 90°? 🐟🌊 (Free in browser!) #puzzlegame #indiegame #shorts`
- **置顶评论（重要：Shorts 评论区放链接比简介点击率高）**:
  `Play TideTurn free in your browser (30 levels): https://bryceiiii.itch.io/tideturn — Let me know which level stumped you!`
