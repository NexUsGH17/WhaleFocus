param([string]$OutputDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$ref=Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Speech" -Recurse -Filter System.Speech.dll |Select-Object -First 1
if(!$ref){throw 'Windows System.Speech is required'}
if(!$OutputDirectory){$OutputDirectory=Join-Path $root 'Build'}
$out=Join-Path $OutputDirectory 'WhaleVoice.exe'
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /optimize+ "/reference:$($ref.FullName)" "/out:$out" "$PSScriptRoot\WhaleVoice.cs"
if($LASTEXITCODE){throw 'voice build failed'}
