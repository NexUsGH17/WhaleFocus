# 用法：powershell -File Tools/size_report.ps1
# 删锁 → 起 Unity batchmode → 跑 BuildSizeReport.Run → 把日志里 SIZE 行打到控制台

$ErrorActionPreference = "Stop"
$unity = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
$proj  = "D:\AI\DSHWS\WhaleFocus\UnityApp"
$log   = "D:\AI\DSHWS\WhaleFocus\docs\size_report.log"

if (Test-Path "$proj\Temp\UnityLockfile") { Remove-Item "$proj\Temp\UnityLockfile" -Force }

$proc = Start-Process -FilePath $unity -ArgumentList @(
  "-batchmode","-quit","-projectPath",$proj,
  "-executeMethod","BuildSizeReport.Run","-logFile",$log
) -Wait -PassThru -WindowStyle Hidden

if (Test-Path $log) {
  Select-String -Path $log -Pattern "SIZE " | ForEach-Object { $_.Line }
}

exit $proc.ExitCode
