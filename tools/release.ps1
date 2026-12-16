param(
    [string]$Version = "",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$projectDir = Split-Path -Parent $PSScriptRoot
$workspaceRoot = Split-Path -Parent $projectDir
$csprojPath = Join-Path $projectDir "BusyCampfire.csproj"
$manifestPath = Join-Path $projectDir "BusyCampfire.json"
$verifyScript = Join-Path $workspaceRoot "verify_busycampfire.mjs"

# 读取当前版本号
$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = ($manifest.version -replace '^v', '')
}
$tag = "v$Version"

Write-Host "=== BusyCampfire 一键构建与发布 ($tag) ===" -ForegroundColor Cyan

# 1. 检查本地游戏版本
$sts2ReleaseInfo = "D:\Steam\steamapps\common\Slay the Spire 2\release_info.json"
if (Test-Path $sts2ReleaseInfo) {
    $gameInfo = Get-Content -LiteralPath $sts2ReleaseInfo -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Host "[INFO] 本地《杀戮尖塔 2》版本: $($gameInfo.version) (commit: $($gameInfo.commit))"
}

# 2. 编译并打包 PCK（本机若为 .NET 10+ 需开启 Major 前滚以运行 net9.0 版 StS2PckPacker）
if (-not $SkipBuild) {
    $env:DOTNET_ROLL_FORWARD = "Major"
    Write-Host "[STEP] 执行 Release 编译与 PCK 打包..."
    dotnet build $csprojPath -c Release --no-incremental --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet build 失败（退出码 $LASTEXITCODE）"
    }
}

$binDir = Join-Path $projectDir ".godot\mono\temp\bin\Release"
$releaseRoot = Join-Path $workspaceRoot "BusyCampfire-release-$tag"
$releaseModDir = Join-Path $releaseRoot "BusyCampfire"
$zipPath = Join-Path $workspaceRoot "BusyCampfire-$tag.zip"
$workshopPath = Join-Path $workspaceRoot "Steam-workshop-$tag.json"

# 3. 组装发布目录
Write-Host "[STEP] 生成发布目录: $releaseRoot"
if (Test-Path $releaseRoot) { Remove-Item -Recurse -Force $releaseRoot }
New-Item -ItemType Directory -Force -Path $releaseModDir | Out-Null

Copy-Item (Join-Path $binDir "BusyCampfire.dll") $releaseModDir
Copy-Item (Join-Path $binDir "BusyCampfire.pdb") $releaseModDir
Copy-Item (Join-Path $binDir "BusyCampfire.pck") $releaseModDir
Copy-Item $manifestPath $releaseModDir

# 4. 打包 ZIP（保持 BusyCampfire/ 正斜杠路径结构）
Write-Host "[STEP] 打包压缩包: $zipPath"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($fileName in @("BusyCampfire.dll", "BusyCampfire.json", "BusyCampfire.pck", "BusyCampfire.pdb")) {
        $src = Join-Path $releaseModDir $fileName
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $src, "BusyCampfire/$fileName", [System.IO.Compression.CompressionLevel]::Optimal
        ) | Out-Null
    }
} finally {
    $zip.Dispose()
}

# 5. 若工坊配置尚不存在，自动从最近版本模板复制并保留原工坊依赖 ID (3737335127)
if (-not (Test-Path $workshopPath)) {
    $latestWs = Get-ChildItem -LiteralPath $workspaceRoot -Filter "Steam-workshop-v*.json" |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
    if ($null -ne $latestWs) {
        Copy-Item $latestWs.FullName $workshopPath
        Write-Host "[WARN] 已从 $($latestWs.Name) 复制生成 $workshopPath，请记得更新其中的 changeNote。" -ForegroundColor Yellow
    }
}

# 6. 校验 DLL 文件版本号 + 执行 Node 端到端校验
$dllInfo = (Get-Item (Join-Path $releaseModDir "BusyCampfire.dll")).VersionInfo
Write-Host "[INFO] DLL FileVersion=$($dllInfo.FileVersion), ProductVersion=$($dllInfo.ProductVersion)"
if ($dllInfo.FileVersion -ne "$Version.0") {
    throw "BusyCampfire.dll FileVersion ($($dllInfo.FileVersion)) 与目标版本 ($Version.0) 不一致！"
}

if (Test-Path $verifyScript) {
    Write-Host "[STEP] 运行 verify_busycampfire.mjs 端到端校验..."
    node $verifyScript $Version
    if ($LASTEXITCODE -ne 0) {
        throw "verify_busycampfire.mjs 校验失败（退出码 $LASTEXITCODE）"
    }
}

Write-Host "=== 发布打包完成：$tag ===" -ForegroundColor Green
