param([string]$Mode = "normal", [int]$X = 1348, [int]$Y = 331, [string]$Text = "")
$ErrorActionPreference = "Stop"
$out = Join-Path ([IO.Path]::GetTempPath()) "WhaleFocus-Probe"
New-Item -ItemType Directory -Force -Path $out | Out-Null
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class MouseProbe {
 [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
 [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
 [StructLayout(LayoutKind.Sequential)] public struct Rect { public int L,T,R,B; }
 [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h,ref Point p);
 [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect r);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
}
'@
[MouseProbe]::SetProcessDPIAware() | Out-Null
$env:WF_NO_TRAY = if ($Mode -eq "tray-off") { "1" } else { "0" }
$env:WF_NO_BORDERLESS = if ($Mode -eq "borderless-off") { "1" } else { "0" }
$p = Start-Process "$PSScriptRoot/../Build/WhaleFocus.exe" -ArgumentList "-logFile `"$out/mouse-$Mode.log`"" -PassThru
try {
 Start-Sleep -Seconds 8
 $p.Refresh()
 $h = $p.MainWindowHandle
 if ($h -eq 0) { throw "No player window" }
 [MouseProbe]::SetForegroundWindow($h) | Out-Null
 $origin = New-Object MouseProbe+Point
 [MouseProbe]::ClientToScreen($h,[ref]$origin) | Out-Null
 $rect = New-Object MouseProbe+Rect
 [MouseProbe]::GetClientRect($h,[ref]$rect) | Out-Null
 if ($Mode -eq "chat") { $Y = $rect.B - 135 }
 function Shot($name) {
  $bmp = New-Object Drawing.Bitmap($rect.R,$rect.B)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($origin.X,$origin.Y,0,0,$bmp.Size)
  $bmp.Save("$out/mouse-$Mode-$name.png")
  $g.Dispose(); $bmp.Dispose()
 }
 Shot "before"
 [MouseProbe]::SetCursorPos(($origin.X+$X),($origin.Y+$Y)) | Out-Null
 $xy = [IntPtr](($Y -shl 16) -bor $X)
 [MouseProbe]::PostMessageW($h,0x200,[IntPtr]::Zero,$xy) | Out-Null
 Start-Sleep -Milliseconds 300
 if (![MouseProbe]::PostMessageW($h,0x201,[IntPtr]1,$xy)) { throw "Mouse down failed" }
 Start-Sleep -Milliseconds 150
 if (![MouseProbe]::PostMessageW($h,0x202,[IntPtr]::Zero,$xy)) { throw "Mouse up failed" }
 Start-Sleep -Milliseconds 300
 foreach ($ch in $Text.ToCharArray()) {
  [MouseProbe]::PostMessageW($h,0x102,[IntPtr][int]$ch,[IntPtr]1) | Out-Null
 }
 Start-Sleep -Seconds 3
 Shot "after"
 Write-Output "$Mode hwnd=$h client=$($rect.R)x$($rect.B) click=$X,$Y"
} finally {
 Stop-Process -Id $p.Id -ErrorAction SilentlyContinue
 Remove-Item Env:WF_NO_TRAY,Env:WF_NO_BORDERLESS
}
