# WaterTurn（转潮）在线 WebGL 打包与发布指南

## 1. 首次前置：安装 Unity WebGL 模块
1. 打开 **Unity Hub → 安装**，找到 `6000.3.27f2`。
2. 点击右上角齿轮 → **添加模块** → 勾选 **Web Build Support**（约 600 MB）并完成安装。
3. 重启 Unity Editor 打开本项目。

## 2. 一键构建 WebGL 包
在 Unity Editor 顶部菜单点击：
- **`WaterTurn → WebGL → 2. 一键构建 WebGL 发布包`**

脚本会自动完成：
- 套用自定义深海模板 `Assets/WebGLTemplates/WaterTurn`；
- 开启 **Brotli 压缩 + Decompression Fallback + 文件名哈希防缓存**；
- 为 WebGL 平台单独配置音频 Vorbis 压缩和大贴图压缩（不影响桌面端画质与音质）；
- 输出到 `Builds/WebGL`（已被 `.gitignore` 忽略，不污染仓库），并自动生成 `edgeone.json` 与 `_headers`。

> 若未打开 Unity Editor，也可直接命令行运行：`.\Tools\WebGL\build-and-preview.ps1 -PreviewAfterBuild`

## 3. 上线前本地预览自测
```powershell
node Tools/WebGL/preview-webgl.mjs
```
- 普通玩家视角：`http://127.0.0.1:4173/`
- 评审直达视角：`http://127.0.0.1:4173/?review=1`

重点检查 4 项：
1. 点击“点击进入转潮”后，标题背景音乐和开场视频 `opening.mp4` 有画面、有声音；
2. 键位操作流畅，按 `Esc` 打开暂停页，点击**章节直达**可任意切章、顶部潮珠可切换章内 1–5 关；
3. 底栏「全屏展示」与暂停页「画面 → 显示模式」全屏切换同步；
4. 用浏览器开发者工具切到手机尺寸刷新，确认显示精致的移动端海报引导页且不下载 WASM。

## 4. 一键部署到腾讯云 EdgeOne Pages（国内免备案直连）
首次部署登录一次：
```powershell
npx -y edgeone login
```
一键发布（后续每次改完重新出包，跑这一行即可覆盖更新）：
```powershell
.\Tools\WebGL\deploy-edgeone.ps1 -ProjectName waterturn-demo
```

## 5. 分享链接参数说明
| 链接参数 | 效果 |
| :--- | :--- |
| 无参数（`https://你的地址/`） | 正常完整玩家体验（开场视频 → 教学 → 逐章解锁） |
| `?review=1` | **评审直达模式**：全部 5 章 + 隐藏关解锁，大厅可任意进章，按 `Esc` 点「章节直达」一键跳关，底栏显示评审提示徽章 |
| `?review=1&skipintro=1` | 评审直达 + 跳过首次开场视频，最快进入大厅 |
| `?desktop=1` | 强制在平板/触屏设备上跳过移动端引导页直接加载游戏 |
