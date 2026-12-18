# Windows, Unity 6000.6.10f1 bundled .NET SDK. Does not start the Unity player.
param([string]$Sdk = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Data\DotNetSdk")
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$srcRoot = Join-Path $PSScriptRoot '..\UnityApp\Assets\Scripts'
$compiler = Join-Path $Sdk 'sdk\8.0.318\Roslyn\bincore\csc.dll'
$refs = @(Get-ChildItem "$Sdk\packs\Microsoft.NETCore.App.Ref\8.0.21\ref\net8.0\*.dll" | ForEach-Object {"/r:$($_.FullName)"})
$folder = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ("WhaleTests-"+[Guid]::NewGuid().ToString('N')))
function Invoke-WhaleCheck([string]$test,[string[]]$src){
    $files = @($src | ForEach-Object {Join-Path $srcRoot "$_.cs"})
    $assembly = Join-Path $folder.FullName "$test.dll"
    $config = Join-Path $folder.FullName "$test.runtimeconfig.json"
    try {
        & "$Sdk\dotnet.exe" $compiler /warn:0 /nologo /optimize+ /nostdlib /target:exe "/out:$assembly" @refs "$PSScriptRoot\$test.cs" @files
        if($LASTEXITCODE){throw "$test compile failed"}
        '{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}' | Set-Content -LiteralPath $config -Encoding ascii
        $inputs = @()
        if($test -eq "CheckDesk"){$inputs = @(Join-Path $srcRoot '..\StreamingAssets\Cast')}
        & "$Sdk\dotnet.exe" $assembly @inputs
        if($LASTEXITCODE){throw "$test failed"}
    } finally {
        foreach($file in @($assembly,$config)){
            if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}
        }
    }
}
try {
    Invoke-WhaleCheck CheckChatter @('Ai/UserAddress','Ai/CompanionMode','Ai/ChatTypes','Ai/ChatSession','Ai/KeyStore','Ai/Initiative','Ai/AgentWorkspace','Ai/PersonaTable','Ai/ConversationPace','CastGesture')
    Invoke-WhaleCheck CheckRelease @('Ai/UserAddress','Ai/KeyStore','PomodoroCore','PomodoroStore','Ai/ModelChoice','Ai/ChatTypes','Ai/ProviderConfig')
    Invoke-WhaleCheck CheckSpeechPlacement @('Ai/SpeechPlacement')
    Invoke-WhaleCheck CheckChat @('Ai/UserAddress','Ai/AiService','Ai/ModelChoice','Ai/ChatSession','Ai/IChatTransport','Ai/ChatTypes','Ai/ProviderConfig')
    Invoke-WhaleCheck CheckModes @('PomodoroCore','Ai/ConversationPace')
    Invoke-WhaleCheck CheckDesk @('FocusMotion','PortraitFrame')
    Invoke-WhaleCheck CheckStudyLight @('StudyLight','EveningSurfaces')
    Invoke-WhaleCheck CheckTurn @('FocusMotion')
    Invoke-WhaleCheck CheckGestures @('CastGesture')
    Invoke-WhaleCheck CheckPortrait @('CastFace')
    Invoke-WhaleCheck CheckHair @('HairMotion','CastFace')
    Invoke-WhaleCheck CheckWorkspace @('Ai/AgentWorkspace')
    Invoke-WhaleCheck CheckGemini @('../Editor/TestGemini','Ai/GeminiProvider','Ai/ChatTypes','Ai/IChatTransport','Ai/SseParser')
    Invoke-WhaleCheck CheckAgentFlow @('Ai/UserAddress','Ai/AgentWorkspace','Ai/ProjectAgent','Ai/IChatTransport','Ai/ChatTypes')
    Invoke-WhaleCheck CheckCompanion @('Ai/UserAddress','../../../Tools/NoteStubs','Ai/KeyStore','Ai/Initiative','Ai/AgentWorkspace','Ai/PersonaTable','Ai/ConversationPace')
    Invoke-WhaleCheck CheckInitiative @('Ai/UserAddress','../../../Tools/NoteStubs','Ai/KeyStore','Ai/Initiative','Ai/AgentWorkspace','Ai/PersonaTable','Ai/ConversationPace')
} finally {
    [IO.Directory]::Delete($folder.FullName)
}
