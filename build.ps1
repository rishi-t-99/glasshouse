param(
    [string]$Output=(Join-Path $PSScriptRoot 'Glasshouse.exe'),
    [string]$Icon=(Join-Path $PSScriptRoot 'assets\Glasshouse.ico')
)
$ErrorActionPreference='Stop'
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fonts=Join-Path $PSScriptRoot 'Engine\Fonts'
$src=foreach($folder in 'Engine','App','Countdown','Music','Search','Tests'){
    (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $folder) -Filter '*.cs' -File).FullName
}
$mediaRefs = & "$PSScriptRoot\Music\References.ps1"
& $compiler @mediaRefs /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 "/win32icon:$Icon" "/resource:$PSScriptRoot\Music\Lucide-LICENSE.txt,Lucide-LICENSE.txt" "/resource:$fonts\OFL.txt,OFL.txt" "/resource:$fonts\Inter.ttf,Inter.ttf" "/out:$Output" /reference:System.Runtime.Serialization.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $src
if($LASTEXITCODE){throw 'Glasshouse compilation failed'}
