# Run only against a closed copy of WhaleFocus. Never operate on another process.
[CmdletBinding()]
param(
 [Parameter(Mandatory=$true)][string]$PlayerDirectory,
 [string]$LogFolder=[System.IO.Path]::GetTempPath(),
 [switch]$TrayExit,
 [ValidateRange(0,25)][int]$SettleSeconds=0
)
$ErrorActionPreference='Stop'
$appDir=(Resolve-Path -LiteralPath $PlayerDirectory).Path
$log=Join-Path (Resolve-Path -LiteralPath $LogFolder).Path ('WhaleWindow-'+[guid]::NewGuid().ToString('N')+'.log')
"Player log $log"
if($env:WF_NO_TRAY -eq '1'){throw 'Tray disabled in test environment'}
if(!('WfExam' -as [type])){Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public class WfExam{
 [DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]public static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]public static extern int GetWindowLongW(IntPtr h,int i);
 [DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
}
'@
}
$p=Start-Process "$appDir\WhaleFocus.exe" -WorkingDirectory $appDir -ArgumentList @('-wfSmoke','-wfWindowCheck','-noaudio','-screen-fullscreen','0','-logFile',('"'+$log+'"')) -WindowStyle Hidden -PassThru
for($i=0;$i -lt 80;$i++){
 Start-Sleep -Milliseconds 350
 $p.Refresh()
 if($p.HasExited){throw 'early exit'}
 if((Test-Path $log) -and (Select-String -Quiet -Path $log -SimpleMatch 'Tray OK')){break}
}
Start-Sleep -Milliseconds 1000
$p.Refresh()
$h=$p.MainWindowHandle
[uint32]$owner=0
[void][WfExam]::GetWindowThreadProcessId($h,[ref]$owner)
if($owner -ne $p.Id){throw "not test app $h"}
$hex=[regex]::Match((Get-Content $log -Raw),'receiver=0x([A-Fa-f0-9]+)').Groups[1].Value
$tray=[IntPtr][Convert]::ToInt64($hex,16)
[void][WfExam]::GetWindowThreadProcessId($tray,[ref]$owner)
if($owner -ne $p.Id){throw "invalid tray receiver $tray"}
function Show-TestState([string]$step){
 $style=[WfExam]::GetWindowLongW($h,-16)
 $visible=($step -ne 'tray-hide')
 if(($style -band 0xCF0000) -ne 0xCF0000 -or [WfExam]::IsWindowVisible($h) -ne $visible -or
    [WfExam]::IsIconic($h) -ne ($step -eq 'minimize') -or
    ($step -ne 'start' -and [WfExam]::IsZoomed($h) -ne ($step -eq 'maximize'))){
    throw "Invalid native caption or display state after $step"
 }
 "$step captionAndAllButtons=$(($style -band 0xCF0000) -eq 0xCF0000) visible=$([WfExam]::IsWindowVisible($h)) minimized=$([WfExam]::IsIconic($h)) maximized=$([WfExam]::IsZoomed($h))"
}
function Send-TestCommand([string]$step,[int]$code,[uint32]$message=0x112){
 $target=if($message -eq 0x111){$tray}else{$h}
 if(![WfExam]::PostMessage($target,$message,[IntPtr]$code,[IntPtr]::Zero)){throw $step}
 Start-Sleep -Milliseconds 1400
 Show-TestState $step
}
if([WfExam]::IsZoomed($h)){Send-TestCommand 'normalize' 0xF120}
Show-TestState 'start'
Send-TestCommand 'maximize' 0xF030
Send-TestCommand 'restore' 0xF120
Send-TestCommand 'minimize' 0xF020
Send-TestCommand 'back' 0xF120
if($SettleSeconds){Start-Sleep -Seconds $SettleSeconds}
Send-TestCommand 'tray-hide' 5101 0x111
Send-TestCommand 'tray-show' 5101 0x111

$timer=[Diagnostics.Stopwatch]::StartNew()
if($TrayExit){
 Send-TestCommand 'tray-hide' 5101 0x111
 $timer.Restart()
 [void][WfExam]::PostMessage($tray,0x111,[IntPtr]5103,[IntPtr]::Zero)
}else{
 [void][WfExam]::PostMessage($h,0x112,[IntPtr]0xF060,[IntPtr]::Zero)
}
"close=$($p.WaitForExit(25000)) took=$($timer.ElapsedMilliseconds) exit=$($p.ExitCode)"
Select-String -Path $log -Pattern 'Budget |Window frame|Tray OK|SMOKE |Exception|error CS' |ForEach-Object {$_.Line.Substring(0,[Math]::Min(135,$_.Line.Length))}|Select-Object -First 18
"presentWarnings=$(@(Select-String -Path $log -SimpleMatch 'was called without').Count)"
if(!$p.HasExited -or $p.ExitCode -ne 0 -or $timer.Elapsed.TotalSeconds -gt 8){throw 'Unclean shutdown'}
$body=Get-Content -LiteralPath $log -Raw
foreach($marker in 'Tray OK','SMOKE phase=Focus','Budget desktop=False fps=10 camera=False','Budget desktop=True fps=\d+ camera=True'){
 if($body -notmatch $marker){throw "Missing marker $marker"}
}
if($body -match 'Exception:|SMOKE QUIT|Tray degraded|Window degraded|shader is not supported|missing script'){throw 'Unexpected player diagnostic'}
"PASS native window and shutdown"
