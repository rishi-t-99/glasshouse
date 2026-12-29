param(
    [string]$Output=(Join-Path $PSScriptRoot 'Glasshouse.exe'),
    [string]$Icon=(Join-Path $PSScriptRoot 'assets\Glasshouse.ico'),
    # Adds the --test, --drag-test and --preview diagnostics.
    [switch]$Checks
)
$ErrorActionPreference='Stop'
$compiler="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fonts=Join-Path $PSScriptRoot 'Engine\Fonts'
$folders='Engine','App','Countdown','Music','Search','Clock'
$extra=@()
if($Checks){$folders+='Tests';$extra+='/define:CHECKS'}
$src=foreach($folder in $folders){
    (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $folder) -Filter '*.cs' -File).FullName
}
$mediaRefs = & "$PSScriptRoot\Music\References.ps1"
& $compiler @mediaRefs @extra /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 "/win32icon:$Icon" "/resource:$PSScriptRoot\Music\Lucide-LICENSE.txt,Lucide-LICENSE.txt" "/resource:$fonts\OFL.txt,OFL.txt" "/resource:$fonts\Inter-Regular.gz,Inter-Regular.gz" "/resource:$fonts\Inter-Bold.gz,Inter-Bold.gz" "/out:$Output" /reference:System.Runtime.Serialization.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $src
if($LASTEXITCODE){throw 'Glasshouse compilation failed'}
