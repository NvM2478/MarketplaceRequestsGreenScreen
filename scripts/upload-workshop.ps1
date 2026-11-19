#Requires -Version 5.1
<#
.SYNOPSIS
    通过 Steam 官方 UGC 流程（steamcmd + workshop_build_item）发布创意工坊物品（通用版）。
.DESCRIPTION
    从本 Mod 目录的 manifest.xml 自动读取 ID、标题、版本。
    默认只生成 workshop_build.vdf 并打印命令，不执行上传（检查模式）。
    首次上传不要传 -PublishedFileId：steamcmd 会创建新物品并输出物品 ID。
    更新已有条目时传 -PublishedFileId <条目ID>，steamcmd 会一直更新同一条目。
    可见性：0 公开、1 好友、2 隐藏/私有、3 不公开(unlisted)。首次发布用 2。
    描述只读 Content\workshop_description.txt（中文、经用户确认）；
    不回退 manifest <Description>（中英混排且未经确认）。
    兼容 manifest 根元素 <Manifest>（新规范）与 <ModManifest>（历史写法）。
    本脚本必须放在目标 Mod 的 scripts\ 目录下运行。
#>
param(
    [string]$ContentDir = "",
    [string]$SteamCmd = "steamcmd.exe",
    [string]$Login = "",
    [string]$PublishedFileId = "",
    [string]$ChangeNote = "",
    [string]$Title = "",
    [string]$DescriptionFile = "",
    [string]$AppId = "4348910",
    [ValidateRange(0, 3)]
    [int]$Visibility = 0,
    [switch]$Publish
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot

# 读 manifest（显式 UTF-8；根元素兼容两种写法）。
$manifestPath = Join-Path $projectRoot "manifest.xml"
if (-not (Test-Path -LiteralPath $manifestPath)) { throw "缺少 manifest.xml：$manifestPath" }
[xml]$manifest = [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8)
$root = if ($null -ne $manifest.Manifest) { $manifest.Manifest }
        elseif ($null -ne $manifest.ModManifest) { $manifest.ModManifest }
        else { throw "manifest 根元素既不是 Manifest 也不是 ModManifest：$manifestPath" }
$modId = [string]$root.ID
if ([string]::IsNullOrWhiteSpace($modId)) { throw "manifest 缺少 <ID>：$manifestPath" }
$modVersion = [string]$root.ModVersion
$manifestTitle = [string]$root.Name

# 内容目录与必需文件。
if ([string]::IsNullOrWhiteSpace($ContentDir)) {
    $ContentDir = Join-Path $projectRoot ".workshop\$modId"
}
$contentFull = [System.IO.Path]::GetFullPath($ContentDir)
$preview = Join-Path $contentFull "preview.png"
$manifestInContent = Join-Path $contentFull "manifest.xml"

foreach ($required in @($preview, $manifestInContent)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "缺少上传所需文件：$required（先运行 scripts\package-workshop.ps1）"
    }
}

# 防御：内容目录里的每个 DLL 必须都在 manifest 的 <Assemblies> 里，不夹带未声明 DLL。
$declared = @($root.Assemblies.Assembly | ForEach-Object { [string]$_ } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
foreach ($file in (Get-ChildItem -LiteralPath $contentFull -Filter *.dll)) {
    if ($declared -notcontains $file.Name) {
        throw "内容目录存在未在 <Assemblies> 声明的 DLL：$($file.Name)"
    }
}

# 标题：默认取 manifest <Name>（惯例中英双语全文）。
if ([string]::IsNullOrWhiteSpace($Title)) {
    if ([string]::IsNullOrWhiteSpace($manifestTitle)) { throw "manifest 缺少 <Name>，请用 -Title 指定标题。" }
    $Title = $manifestTitle
}

# 描述：只读 Content\workshop_description.txt（中文、经用户确认的版本）。
# 不回退 manifest <Description>：那是中英混排且未经用户确认，写进 VDF 会违反"VDF 描述只写中文"策略。
if ([string]::IsNullOrWhiteSpace($DescriptionFile)) {
    $DescriptionFile = Join-Path $projectRoot "Content\workshop_description.txt"
}
if (-not (Test-Path -LiteralPath $DescriptionFile)) {
    throw "缺少工坊描述：$DescriptionFile（先在流程第 0 步生成描述并经用户确认）"
}
# PowerShell 5.1 对无 BOM UTF-8 的默认读取是 ANSI，这里显式按 UTF-8 读取。
$descriptionRaw = [System.IO.File]::ReadAllText($DescriptionFile, [System.Text.Encoding]::UTF8)
# Valve 的 workshop_build_item 使用 "description" 内联文本；多行描述折叠为单行，避免 VDF 解析问题。
$descriptionText = ($descriptionRaw -replace '\s+', ' ').Trim()

$workshopDir = Join-Path $projectRoot ".workshop"
New-Item -ItemType Directory -Path $workshopDir -Force | Out-Null
$vdfPath = Join-Path $workshopDir "workshop_build.vdf"

# VDF 使用正斜杠，避免 Steam 解析路径时受反斜杠转义影响。
$contentVdf = $contentFull.Replace('\', '/')
$previewVdf = $preview.Replace('\', '/')

# changenote 默认取 manifest 版本号，避免与程序集/说明不一致。
$note = if ([string]::IsNullOrWhiteSpace($ChangeNote)) { $modVersion } else { $ChangeNote -replace '[\r\n]+', ' ' }

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('"workshopitem"')
$lines.Add('{')
$lines.Add("    `"appid`" `"$AppId`"")
if (-not [string]::IsNullOrWhiteSpace($PublishedFileId)) {
    $lines.Add("    `"publishedfileid`" `"$PublishedFileId`"")
}
$lines.Add("    `"contentfolder`" `"$contentVdf`"")
$lines.Add("    `"previewfile`" `"$previewVdf`"")
$lines.Add("    `"title`" `"$Title`"")
$lines.Add("    `"description`" `"$descriptionText`"")
$lines.Add("    `"visibility`" `"$Visibility`"")
$lines.Add("    `"changenote`" `"$note`"")
$lines.Add('}')
# 无 BOM UTF-8，避免 Steam 解析 VDF 时把 BOM 当内容。
[System.IO.File]::WriteAllLines(
    $vdfPath,
    $lines,
    (New-Object System.Text.UTF8Encoding($false)))

Write-Host "上传配置：$vdfPath"
if ([string]::IsNullOrWhiteSpace($Login)) {
    $Login = "<你的Steam账号>"
}
$command = "`"$SteamCmd`" +login $Login +workshop_build_item `"$vdfPath`" +quit"

if (-not $Publish) {
    Write-Host "检查模式：未执行上传。把 VDF 内容拿给用户核对，确认后在交互式终端运行："
    Write-Host "  $command"
    Write-Host "首次上传请省略 -PublishedFileId；steamcmd 输出新物品 ID 后记录到发布说明。"
    return
}

if ($Login -eq "<你的Steam账号>") {
    throw "发布模式需要 -Login 指定 Steam 账号。"
}

Write-Host "开始上传：$command"
& $SteamCmd +login $Login +workshop_build_item $vdfPath +quit
if ($LASTEXITCODE -ne 0) {
    throw "steamcmd 退出码：$LASTEXITCODE"
}

Write-Host "上传命令已结束。请在 Steam 创意工坊核对条目 ID、版本与说明。"
