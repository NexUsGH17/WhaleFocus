param(
    [Parameter(Mandatory=$true)][string]$Method,
    [string]$Log = "",
    [int]$WaitSeconds = 900
)

# 多 agent 并行时串行化 Unity：等锁消失再跑，避免 UnityLockfile 冲突
$proj = "D:\AI\DSHWS\WhaleFocus\UnityApp"
$lock = Join-Path $proj "Temp\UnityLockfile"
$deadline = (Get-Date).AddSeconds($WaitSeconds)

while ((Test-Path $lock) -and ((Get-Date) -lt $deadline)) {
    Start-Sleep -Seconds 5
}
Remove-Item $lock -Force -ErrorAction SilentlyContinue

if (-not $Log) {
    $Log = "D:\AI\DSHWS\WhaleFocus\docs\unity-" + ($Method -replace '[^A-Za-z0-9]', '_') + ".log"
}

$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
& $unity -batchmode -quit -projectPath $proj -executeMethod $Method -logFile $Log
exit $LASTEXITCODE
