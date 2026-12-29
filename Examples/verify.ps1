param([switch]$MusicBenchmark,[switch]$EmptyIdle,[switch]$Panels,[switch]$Search,[switch]$LabelProbe,[switch]$Labels,[switch]$MusicStyle,[switch]$Rotation,[string]$OutputFolder=(Join-Path $PSScriptRoot 'test-output'))
$ErrorActionPreference='Stop'
$folder=(New-Item -ItemType Directory -Path $OutputFolder -Force).FullName
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root=Split-Path -Parent $PSScriptRoot
$src=foreach($dir in 'Engine','App','Countdown','Music','Search','Clock','Tests'){
    (Get-ChildItem -LiteralPath "$root\$dir" -File -Filter '*.cs' | Where-Object Name -ne 'Program.cs').FullName
}
$mediaRefs = & "$root\Music\References.ps1"
if($LabelProbe){
    & $compiler @mediaRefs /nologo /platform:x64 /optimize+ /codepage:65001 "/out:$folder\LabelProbe.exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll $src "$PSScriptRoot\LabelProbe.cs"
    if($LASTEXITCODE){throw 'Probe compilation failed'}
    & "$folder\LabelProbe.exe"
    if($LASTEXITCODE){throw 'Probe failed'}
    return
}
& $compiler @mediaRefs /define:MUSIC_CHECKS /nologo /platform:x64 /optimize+ /codepage:65001 "/resource:$root\Engine\Fonts\Inter-Regular.gz,Inter-Regular.gz" "/resource:$root\Engine\Fonts\Inter-Bold.gz,Inter-Bold.gz" "/out:$folder\Verify.exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll $src "$PSScriptRoot\Verify.cs" "$PSScriptRoot\MusicChecks.cs" "$PSScriptRoot\CardComparisons.cs"
if($LASTEXITCODE){throw 'Check compilation failed'}
Push-Location -LiteralPath $folder
try {
    if ($Rotation) { & .\Verify.exe --rotation }
    elseif ($MusicStyle) { & .\Verify.exe --music-style }
    elseif ($Labels) { & .\Verify.exe --labels }
    elseif ($EmptyIdle) { & .\Verify.exe --empty-idle }
    elseif ($Search) { & .\Verify.exe --search }
    elseif ($Panels) { & .\Verify.exe --panels }
    elseif ($MusicBenchmark) { & .\Verify.exe --music-benchmark }
    else { & .\Verify.exe }
    if($LASTEXITCODE){throw 'Off-screen rendering checks failed'}
}finally{Pop-Location}
