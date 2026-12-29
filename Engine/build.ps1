param([string]$Output=(Join-Path $PSScriptRoot 'Glasshouse.Rendering.dll'))
$ErrorActionPreference='Stop'
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src=(Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File).FullName
& $compiler /nologo /target:library /optimize+ /platform:x64 /codepage:65001 "/resource:$PSScriptRoot\Fonts\OFL.txt,OFL.txt" "/resource:$PSScriptRoot\Fonts\Inter-Regular.gz,Inter-Regular.gz" "/resource:$PSScriptRoot\Fonts\Inter-Bold.gz,Inter-Bold.gz" "/out:$Output" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $src
if($LASTEXITCODE){throw 'Engine compilation failed'}
