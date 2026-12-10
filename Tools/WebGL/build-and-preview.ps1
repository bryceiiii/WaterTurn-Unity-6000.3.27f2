param(
    [string]$UnityExe = "D:\UnityEditor\6000.3.27f2\6000.3.27f2\Editor\Unity.exe",
    [switch]$PreviewAfterBuild,
    [switch]$ReviewMode
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$LockFile = Join-Path $RepoRoot "Temp\UnityLockfile"

if (Test-Path $LockFile) {
    Write-Warning "检测到 Unity Editor 正在运行（存在 Temp\UnityLockfile）。"
    Write-Host "请直接在已打开的 Unity 顶部菜单点击：" -ForegroundColor Cyan
    Write-Host "  WaterTurn -> WebGL -> 2. 一键构建 WebGL 发布包" -ForegroundColor Yellow
    Write-Host "（或者关闭 Unity Editor 后再运行本脚本执行命令行构建。）"
    exit 1
}

if (-not (Test-Path $UnityExe)) {
    Write-Error "未找到 Unity 可执行文件：$UnityExe，请通过 -UnityExe 参数指定路径。"
    exit 1
}

$WebGLModuleDir = Join-Path (Split-Path (Split-Path $UnityExe -Parent) -Parent) "Editor\Data\PlaybackEngines\WebGLSupport"
if (-not (Test-Path $WebGLModuleDir)) {
    Write-Error "尚未检测到 WebGLSupport 模块（$WebGLModuleDir）。请先在 Unity Hub 中为 6000.3.27f2 安装 Web Build Support。"
    exit 1
}

$LogDir = Join-Path $env:TEMP "WaterTurn-WebGL-Logs"
New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
$LogFile = Join-Path $LogDir ("webgl-build-" + (Get-Date -Format "yyyyMMdd-HHmmss") + ".log")

Write-Host "正在命令行构建 WebGL（日志文件：$LogFile）..." -ForegroundColor Cyan
$proc = Start-Process -FilePath $UnityExe -ArgumentList @(
    "-batchmode",
    "-quit",
    "-nographics",
    "-projectPath", $RepoRoot,
    "-buildTarget", "WebGL",
    "-executeMethod", "WaterTurn.Editor.WebGLBuildTools.BuildWebGLBatch",
    "-logFile", $LogFile
) -Wait -PassThru

if ($proc.ExitCode -ne 0) {
    Write-Error "WebGL 构建失败（退出码 $($proc.ExitCode)），请查看日志：$LogFile"
    exit $proc.ExitCode
}

Write-Host "WebGL 构建完成！" -ForegroundColor Green
if ($PreviewAfterBuild) {
    $nodeArgs = @("Tools/WebGL/preview-webgl.mjs")
    if ($ReviewMode) { $nodeArgs += "--review" }
    Push-Location $RepoRoot
    try { & node @nodeArgs } finally { Pop-Location }
}
