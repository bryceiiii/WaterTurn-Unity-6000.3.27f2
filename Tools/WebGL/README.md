# WaterTurn（转潮）在线 WebGL 打包与发布指南

## 1. 一键构建 WebGL 包
在 Unity Editor 顶部菜单点击：
- **`WaterTurn → WebGL → 2. 一键构建 WebGL 发布包`**

脚本会自动完成：
- 套用自定义深海模板 `Assets/WebGLTemplates/WaterTurn`（全视口沉浸画布 + 无文字呼吸水光进度条 + 移动端海报引导页）；
- 开启 **Brotli 压缩 + Decompression Fallback + 文件名哈希防缓存**；
- 为 WebGL 平台单独配置音频 Vorbis 压缩和大贴图压缩（不影响桌面端画质与音质）；
- 输出到 `Builds/WebGL`（已被 `.gitignore` 忽略，不污染仓库），并自动生成 `edgeone.json` 与 `_headers`。

> 若未打开 Unity Editor，也可直接命令行运行：`.\Tools\WebGL\build-and-preview.ps1 -PreviewAfterBuild`

## 2. 上线前本地预览自测
```powershell
node Tools/WebGL/preview-webgl.mjs
```
打开 `http://127.0.0.1:4173/`，重点检查：
1. 加载阶段仅显示深海暗底 + 呼吸水光圆点 + 无文字细进度条，100% 后平滑淡出露出「转潮」标题页；
2. 标题页按任意键/点击后，开场视频 `opening.mp4` 与大厅音乐正常有声；
3. 按 `Esc` 打开暂停页：「画面 → 显示模式」可切换浏览器全屏，底部仅显示居中「重置进度」；
4. 用浏览器开发者工具切到手机尺寸刷新，确认显示移动端海报引导页且不下载 WASM。

## 3. 一键部署到腾讯云 EdgeOne Pages（国内免备案直连）
首次部署登录一次：
```powershell
npx -y edgeone login
```
一键发布（后续每次改完重新出包，跑这一行即可覆盖更新）：
```powershell
.\Tools\WebGL\deploy-edgeone.ps1 -ProjectName waterturn-demo
```
