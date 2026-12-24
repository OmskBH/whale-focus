[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
Set-Location -LiteralPath $root

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '未找到 dotnet。请先安装 .NET 9 SDK。'
}

$csproj = Join-Path $root 'src\WhaleFocus\WhaleFocus.csproj'
$projectText = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
if ($projectText -notmatch '<Version>([^<]+)</Version>') {
    throw '无法读取 WhaleFocus.csproj 中的 <Version>。'
}
$projectVersion = $Matches[1].Trim()
if ($projectVersion -ne $Version) {
    throw "版本不一致：-Version 为 $Version，项目版本为 $projectVersion。"
}

function Invoke-Dotnet {
    param([string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet 执行失败（退出码 $LASTEXITCODE）：dotnet $($Arguments -join ' ')"
    }
}

$artifacts = [IO.Path]::GetFullPath((Join-Path $root 'artifacts'))
if ($artifacts -ne (Join-Path $root 'artifacts')) {
    throw "拒绝清理意外路径：$artifacts"
}
if (Test-Path -LiteralPath $artifacts) {
    Remove-Item -LiteralPath $artifacts -Recurse -Force
}
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null

if (-not $SkipTests) {
    Write-Host '==> 运行核心计时逻辑测试'
    Invoke-Dotnet @(
        'run',
        '--project', (Join-Path $root 'tests\WhaleFocus.Tests\WhaleFocus.Tests.csproj'),
        '-c', 'Release'
    )
}

$publishDir = Join-Path $artifacts '_publish'
Write-Host "==> 发布 win-x64 自包含便携版（v$Version）"
Invoke-Dotnet @(
    'publish', $csproj,
    '-c', 'Release',
    '-r', 'win-x64',
    '--self-contained', 'true',
    '-p:PublishSingleFile=true',
    '-p:EnableCompressionInSingleFile=true',
    '-p:DebugType=None',
    '-p:DebugSymbols=false',
    "-p:Version=$Version",
    '-o', $publishDir
)

$builtExe = Join-Path $publishDir 'WhaleFocus.exe'
if (-not (Test-Path -LiteralPath $builtExe)) {
    throw "发布目录中未找到 $builtExe"
}

$exeName = '鲸鱼专注.exe'
$exeOut = Join-Path $artifacts $exeName
foreach ($published in Get-ChildItem -LiteralPath $publishDir -File) {
    $targetName = if ($published.Name -eq 'WhaleFocus.exe') { $exeName } else { $published.Name }
    Copy-Item -LiteralPath $published.FullName -Destination (Join-Path $artifacts $targetName)
}
if (-not (Test-Path -LiteralPath (Join-Path $artifacts 'PresentationNative_cor3.dll'))) {
    throw '发布目录缺少 WPF 原生运行库；请检查 .NET 9 SDK 与 win-x64 运行包。'
}

Write-Host '==> 生成便携 ZIP'
$stage = Join-Path $artifacts '_stage'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
foreach ($runtimeFile in Get-ChildItem -LiteralPath $artifacts -File) {
    Copy-Item -LiteralPath $runtimeFile.FullName -Destination (Join-Path $stage $runtimeFile.Name)
}
Copy-Item -LiteralPath (Join-Path $root '使用说明.txt') -Destination (Join-Path $stage '使用说明.txt')
Copy-Item -LiteralPath (Join-Path $root 'docs\preview-ready.png') -Destination (Join-Path $stage '预览图.png')
Copy-Item -LiteralPath (Join-Path $root 'docs\preview-resting.png') -Destination (Join-Path $stage '提醒效果预览.png')
Copy-Item -LiteralPath (Join-Path $root 'docs\preview-settings.png') -Destination (Join-Path $stage '设置界面预览.png')

$zipName = "鲸鱼专注-v$Version-win-x64.zip"
$zipOut = Join-Path $artifacts $zipName
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zipOut -CompressionLevel Optimal

Remove-Item -LiteralPath $stage -Recurse -Force
Remove-Item -LiteralPath $publishDir -Recurse -Force

$hashLines = @()
foreach ($file in @($zipOut)) {
    $hash = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    $hashLines += "$hash  $(Split-Path -Leaf $file)"
}
$checksums = Join-Path $artifacts 'SHA256SUMS.txt'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllLines($checksums, [string[]]$hashLines, $utf8NoBom)

Write-Host ''
Write-Host '构建完成：'
Get-ChildItem -LiteralPath $artifacts -File | Select-Object Name, Length | Format-Table -AutoSize
Get-Content -LiteralPath $checksums -Encoding UTF8
