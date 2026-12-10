param(
    [string]$ProjectName = "waterturn-demo",
    [string]$BuildDir = "Builds/WebGL",
    [ValidateSet("production", "preview")]
    [string]$Environment = "production"
)

$ErrorActionPreference = "Stop"
$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$FullBuildDir = Join-Path $RepoRoot $BuildDir

if (-not (Test-Path (Join-Path $FullBuildDir "index.html"))) {
    Write-Error "未找到 $FullBuildDir\index.html。请先在 Unity 中执行：WaterTurn -> WebGL -> 2. 一键构建 WebGL 发布包"
    exit 1
}

$files = Get-ChildItem -Path $FullBuildDir -Recurse -File
$totalMB = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 2)
$largest = $files | Sort-Object Length -Descending | Select-Object -First 1
$largestMB = [math]::Round($largest.Length / 1MB, 2)

Write-Host ""
Write-Host "=== WaterTurn -> EdgeOne Pages 部署前检查 ===" -ForegroundColor Cyan
Write-Host "构建目录：$FullBuildDir"
Write-Host "总包体：  $totalMB MB（共 $($files.Count) 个文件）"
Write-Host "最大文件：$($largest.Name) ($largestMB MB)"
if ($largestMB -gt 25) {
    Write-Warning "检测到单文件超过 25 MB，如平台提示超限请检查 WebGL 压缩与资源瘦身设置。"
}

Write-Host ""
Write-Host "正在调用 EdgeOne CLI 部署到项目 [$ProjectName] ($Environment)..." -ForegroundColor Green
Write-Host "（首次运行如未登录，请按终端提示执行一次 npx edgeone login）" -ForegroundColor DarkGray
Write-Host ""

Push-Location $RepoRoot
try {
    & npx -y edgeone pages deploy $BuildDir -n $ProjectName -e $Environment
    if ($LASTEXITCODE -ne 0) {
        Write-Host ""
        Write-Warning "如果提示未登录，请先执行一次：npx -y edgeone login"
        Write-Warning "登录完成后重新运行：.\Tools\WebGL\deploy-edgeone.ps1 -ProjectName $ProjectName"
        exit $LASTEXITCODE
    }

    Write-Host ""
    Write-Host "部署完成！分享链接时：" -ForegroundColor Green
    Write-Host "  • 普通展示链接：直接使用上方输出的 HTTPS 地址"
    Write-Host "  • 评审直达链接：在地址末尾加上 ?review=1（全章节解锁 + Esc 一键切章）"
    Write-Host "  • 跳过开场视频：在地址末尾加上 ?review=1&skipintro=1"
}
finally {
    Pop-Location
}
