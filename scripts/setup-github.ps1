param(
    [string]$Repository = ""
)

# 需要 GitHub CLI (https://cli.github.com/) 并已执行 gh auth login。
# 用法：powershell -ExecutionPolicy Bypass -File scripts\setup-github.ps1
# 指定仓库：powershell -ExecutionPolicy Bypass -File scripts\setup-github.ps1 -Repository owner/repo

$ErrorActionPreference = "Stop"
if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw "gh CLI 未安装。请先安装 GitHub CLI 并执行 gh auth login，再运行本脚本。"
}

$repoArgs = @()
if ($Repository) { $repoArgs += $Repository }

$description = "鲸鱼专注：会提醒护眼、起身和喝水的 Windows 悬浮桌宠计时器。.NET 9 / WPF，完全离线，含桌面悬浮窗、组合提醒和中文语音。"
$topics = @(
    "desktop-pet", "focus-timer", "break-reminder", "eye-care",
    "hydration-reminder", "sedentary-reminder", "productivity", "windows",
    "wpf", "dotnet", "csharp", "self-contained", "offline-app",
    "desktop-widget", "whale", "timer", "ai-assisted", "personal-project"
)

& gh repo edit @repoArgs --description $description --add-topic ($topics -join ",")
if ($LASTEXITCODE -ne 0) { throw "设置仓库简介或 topics 失败。" }

$labels = @(
    @("ui", "fbca04", "WPF 界面、托盘、动画、拖动与交互"),
    @("audio", "1d76db", "提示音、语音、混音、音量与播放"),
    @("timer-core", "5319e7", "计时状态机、提醒合并、休息与恢复"),
    @("packaging", "bfd4f2", "构建、发布工作流与安装包")
)
foreach ($label in $labels) {
    & gh label create $label[0] --color $label[1] --description $label[2] --force
    if ($LASTEXITCODE -ne 0) { throw "创建标签失败：$($label[0])" }
}

Write-Host "GitHub 仓库简介、topics 和新增标签已更新。"
Write-Host "下一步：推送 main 与 v1.4.1 标签，并确认 Actions 运行成功。"
