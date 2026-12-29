# Source marks are shipped locally. The PNG masks are rasterized from the adjoining SVG paths.
foreach($asset in Get-ChildItem -LiteralPath "$PSScriptRoot\Icons" -File){
    if($asset.Extension -eq '.png'){"/resource:$($asset.FullName),source.$($asset.Name)"}
}
"/resource:$PSScriptRoot\..\THIRD_PARTY_NOTICES,THIRD_PARTY_NOTICES"
# Resolve Windows 11's own WinRT metadata and .NET Framework projections.
# These references are needed only when building the app and its tests.
$metadata = Join-Path $env:windir 'System32\WinMetadata'
foreach ($name in 'Foundation','Media','Storage','Devices') {
    $file = Join-Path $metadata "Windows.$name.winmd"
    if (!(Test-Path -LiteralPath $file)) { throw "Missing $file. Use x64 PowerShell on Windows 11." }
    "/reference:$file"
}
foreach ($name in 'System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.IO','System.Threading.Tasks','System.Threading') {
    $gac = "$env:windir\Microsoft.NET\assembly\GAC_MSIL\$name"
    $file = Get-ChildItem -Path "$gac\*\$name.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
    if (!$file) { $file = Get-Item -LiteralPath "$env:windir\Microsoft.NET\Framework64\v4.0.30319\$name.dll" }
    "/reference:$($file.FullName)"
}
