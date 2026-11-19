#Requires -Version 5.1
<#
.SYNOPSIS
    构建 MarketplaceRequestsGreenScreen 并部署到游戏本地 Mods 目录。
.DESCRIPTION
    只复制 manifest.xml 与 DLL，不修改游戏原始文件。
    当前为组件验证版：把所有 EmporiumScreen 的发光临时改成绿色。
#>
param(
    [string]$GameDir = "D:\app\Steam\steamapps\common\Probably Stolen",
    [string]$Configuration = "Release",
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectRoot "MarketplaceRequestsGreenScreen.csproj"
& $Dotnet build $projectFile -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "构建失败，请先安装 .NET SDK，或用 -Dotnet 指定 dotnet.exe 完整路径。"
}

$builtDll = Join-Path $projectRoot "bin\$Configuration\MarketplaceRequestsGreenScreen.dll"
if (-not (Test-Path -LiteralPath $builtDll)) {
    throw "缺少构建产物：$builtDll"
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    throw "找不到游戏目录：$GameDir"
}

$modsDir = Join-Path $GameDir "Mods\MarketplaceRequestsGreenScreen"
New-Item -ItemType Directory -Path $modsDir -Force | Out-Null

Copy-Item -LiteralPath $builtDll -Destination (Join-Path $modsDir "MarketplaceRequestsGreenScreen.dll") -Force
Copy-Item -LiteralPath (Join-Path $projectRoot "manifest.xml") -Destination (Join-Path $modsDir "manifest.xml") -Force

Write-Host "已部署到：$modsDir"
Write-Host "启动游戏 → 标题画面 Mods → 启用 Marketplace Requests Green Screen → 重启游戏。"
