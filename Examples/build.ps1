param([string]$OutputFolder=(Join-Path $PSScriptRoot 'bin'))
$ErrorActionPreference='Stop'
$folder=(New-Item -ItemType Directory -Path $OutputFolder -Force).FullName
& "$PSScriptRoot\..\Engine\build.ps1" -Output "$folder\Glasshouse.Rendering.dll"
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /platform:x64 /optimize+ /codepage:65001 "/reference:$folder\Glasshouse.Rendering.dll" /reference:System.Drawing.dll "/out:$folder\NoteCard.exe" "$PSScriptRoot\NoteCard.cs"
if($LASTEXITCODE){throw 'Note example compilation failed'}
