param([switch]$MusicBenchmark,[string]$OutputFolder=(Join-Path $PSScriptRoot 'test-output'))
$ErrorActionPreference='Stop'
$folder=(New-Item -ItemType Directory -Path $OutputFolder -Force).FullName
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root=Split-Path -Parent $PSScriptRoot
$src=foreach($dir in 'Engine','Countdown','Music','Tests'){
    (Get-ChildItem -LiteralPath "$root\$dir" -File -Filter '*.cs' | Where-Object Name -ne 'Program.cs').FullName
}
$mediaRefs = & "$root\Music\References.ps1"
& $compiler @mediaRefs /define:MUSIC_CHECKS /nologo /platform:x64 /optimize+ /codepage:65001 "/resource:$root\Engine\Fonts\Inter.ttf,Inter.ttf" "/out:$folder\Verify.exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Runtime.Serialization.dll $src "$PSScriptRoot\Verify.cs" "$PSScriptRoot\MusicChecks.cs"
if($LASTEXITCODE){throw 'Check compilation failed'}
Push-Location -LiteralPath $folder
try {
    if ($MusicBenchmark) { & .\Verify.exe --music-benchmark } else { & .\Verify.exe }
    if($LASTEXITCODE){throw 'Off-screen rendering checks failed'}
}finally{Pop-Location}
