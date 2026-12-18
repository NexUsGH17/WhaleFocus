# Compile the Windows media adapter with the .NET Framework already on Windows.
param([string]$OutputDirectory,[switch]$Check)
$ErrorActionPreference='Stop'
if(!$OutputDirectory){$OutputDirectory=Join-Path (Split-Path -Parent $PSScriptRoot) 'Build'}
New-Item -Path $OutputDirectory -ItemType Directory -Force | Out-Null
$clr="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$md="$env:windir\System32\WinMetadata"
$refs=@("$clr\System.Runtime.dll","$clr\System.Runtime.WindowsRuntime.dll","$clr\System.Runtime.InteropServices.WindowsRuntime.dll","$clr\System.Web.Extensions.dll","$md\Windows.Media.winmd","$md\Windows.Foundation.winmd","$md\Windows.Storage.winmd")|ForEach-Object {
    if(!(Test-Path -LiteralPath $_)){throw "Missing Windows media reference $_"}
    "/reference:$_"
}
$out=Join-Path $OutputDirectory 'WhaleMusic.exe'
& "$clr\csc.exe" /nologo /platform:x64 /optimize+ /debug- /codepage:65001 /target:exe @refs "/out:$out" "$PSScriptRoot\WhaleMusic.cs"
if($LASTEXITCODE){throw 'WhaleMusic build failed'}

# Explicit opt-in because this briefly registers a silent Windows media session.
if($Check){
    $test=Join-Path $OutputDirectory 'CheckMusic.exe'
    & "$clr\csc.exe" /nologo /platform:x64 /optimize+ /debug- /codepage:65001 /target:exe @refs "/out:$test" "$PSScriptRoot\CheckMusic.cs"
    if($LASTEXITCODE){throw 'CheckMusic build failed'}
    & $test
    if($LASTEXITCODE){throw 'Desktop music check failed'}
}
