# 建工程骨架 + 装依赖 + 出第一张图
# 用法：在装好 Unity 编辑器之后运行
#   pwsh -File Tools/bootstrap_project.ps1

$ErrorActionPreference = "Stop"
$Proj = "D:\AI\DSHWS\WhaleFocus\UnityApp"

function Find-Unity {
    $root = "C:\Program Files\Unity\Hub\Editor"
    if (-not (Test-Path $root)) { return $null }
    $exes = Get-ChildItem $root -Directory | ForEach-Object {
        Join-Path $_.FullName "Editor\Unity.exe"
    } | Where-Object { Test-Path $_ }
    if (-not $exes) { return $null }
    # 取版本号最大的那个
    $best = $exes | Sort-Object { [version](([regex]::Match($_, 'Editor\\(\d+\.\d+\.\d+)').Groups[1].Value)) } -Descending | Select-Object -First 1
    return $best
}

$unity = Find-Unity
if (-not $unity) {
    Write-Output "MISSING: 没找到 Unity.exe，编辑器还没装好"
    exit 1
}
Write-Output "UNITY: $unity"

if (Test-Path $Proj) {
    Write-Output "EXISTS: $Proj 已存在，跳过创建"
} else {
    Write-Output "CREATE: $Proj"
    & $unity -batchmode -quit -createProject $Proj -logFile "$env:TEMP\unity_create.log"
    if ($LASTEXITCODE -ne 0) {
        Write-Output "FAILED: 建工程失败，日志 $env:TEMP\unity_create.log"
        exit 1
    }
}

$manifest = Join-Path $Proj "Packages\manifest.json"
if (Test-Path $manifest) {
    $raw = Get-Content -Raw -Encoding UTF8 $manifest
    Write-Output "MANIFEST: $manifest"
    Write-Output $raw
} else {
    Write-Output "MISSING manifest"
}

Write-Output "OK: 引擎路径 = $unity"
Write-Output "OK: 工程路径 = $Proj"
