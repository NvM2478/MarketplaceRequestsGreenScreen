#Requires -Version 5.1
<#
.SYNOPSIS
    构建 Release 并生成 Steam 创意工坊上传内容目录（通用版，适配本工作区任意 Mod）。
.DESCRIPTION
    从本 Mod 目录的 manifest.xml 自动读取 ID 与 Assemblies 列表。
    上传内容目录包含：
      <Assemblies> 列出的全部 DLL
      manifest.xml
      preview.png（优先 Content\preview.png，其次 Mod 根目录）
      精确命名的资源目录（Textures/、Sounds/、Localization/、LootTables/、Books/，存在才复制）
    兼容 manifest 根元素 <Manifest>（新规范）与 <ModManifest>（历史写法）。
    本脚本必须放在目标 Mod 的 scripts\ 目录下运行。
#>
param(
    [string]$Configuration = "Release",
    [string]$OutputDir = "",
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$manifestPath = Join-Path $projectRoot "manifest.xml"
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "缺少 manifest.xml：$manifestPath（脚本必须放在 Mod 目录的 scripts\ 下）"
}

# PowerShell 5.1 对无 BOM UTF-8 的默认读取是 ANSI，这里显式按 UTF-8 读取。
[xml]$manifest = [System.IO.File]::ReadAllText($manifestPath, [System.Text.Encoding]::UTF8)

# 根元素兼容 <Manifest>（新规范）与 <ModManifest>（历史写法）。
$root = if ($null -ne $manifest.Manifest) { $manifest.Manifest }
        elseif ($null -ne $manifest.ModManifest) { $manifest.ModManifest }
        else { throw "manifest 根元素既不是 Manifest 也不是 ModManifest：$manifestPath" }

$modId = [string]$root.ID
if ([string]::IsNullOrWhiteSpace($modId)) { throw "manifest 缺少 <ID>：$manifestPath" }

$assemblies = @($root.Assemblies.Assembly | ForEach-Object { [string]$_ } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
if ($assemblies.Count -eq 0) { throw "manifest 缺少 <Assemblies> 或列表为空：$manifestPath" }

$csproj = Join-Path $projectRoot "$modId.csproj"
if (-not (Test-Path -LiteralPath $csproj)) {
    throw "缺少工程文件：$csproj（csproj 文件名必须与 manifest 的 <ID> 一致）"
}

& $Dotnet build $csproj -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "构建失败，请先安装 .NET SDK，或用 -Dotnet 指定 dotnet.exe 完整路径。"
}

# 工坊封面：优先 Content\preview.png，其次 Mod 根目录。
$preview = $null
foreach ($candidate in @((Join-Path $projectRoot "Content\preview.png"), (Join-Path $projectRoot "preview.png"))) {
    if (Test-Path -LiteralPath $candidate) { $preview = $candidate; break }
}
if ($null -eq $preview) {
    throw "缺少工坊封面：请先提供 Content\preview.png（建议 512x512 以上，小于 1 MB）。"
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $projectRoot ".workshop\$modId"
}
$staging = [System.IO.Path]::GetFullPath($OutputDir)
$rootFull = [System.IO.Path]::GetFullPath($projectRoot)
if (-not $staging.StartsWith($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "输出目录必须位于 Mod 工程目录内：$staging"
}

if (Test-Path -LiteralPath $staging) {
    Remove-Item -LiteralPath $staging -Recurse -Force
}
New-Item -ItemType Directory -Path $staging -Force | Out-Null

# 复制 <Assemblies> 列出的全部 DLL（缺一个都算构建/声明不一致，停下）。
foreach ($asm in $assemblies) {
    $dll = Join-Path $projectRoot "bin\$Configuration\$asm"
    if (-not (Test-Path -LiteralPath $dll)) {
        throw "缺少构建产物：$dll（检查 csproj 输出路径与 AssemblyName）"
    }
    Copy-Item -LiteralPath $dll -Destination (Join-Path $staging $asm)
}

Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $staging "manifest.xml")
Copy-Item -LiteralPath $preview -Destination (Join-Path $staging "preview.png")

# 精确命名的资源目录：游戏资源扫描不递归、目录名精确，存在才复制。
foreach ($dir in @("Textures", "Sounds", "Localization", "LootTables", "Books")) {
    $src = Join-Path $projectRoot $dir
    if (Test-Path -LiteralPath $src) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $staging $dir) -Recurse
    }
}

Write-Host "工坊内容目录已准备：$staging"
Write-Host "下一步：运行 scripts\upload-workshop.ps1 生成上传配置（检查模式），核对后再发布。"
