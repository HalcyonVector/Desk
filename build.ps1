# Builds Desk.exe with the C# compiler included in Windows.
param([string]$Out = 'app')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dest = Join-Path $root $Out
$net = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $net 'csc.exe'
$winmd = Join-Path $env:WINDIR 'System32\WinMetadata' # Windows' own media controls
$source = Get-ChildItem "$root\src" -Recurse -Filter *.cs | ForEach-Object FullName
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item "$root\lib\*" $dest -Force
robocopy "$root\page" "$dest\page" /MIR /NJH /NJS /NDL /NFL /NP | Out-Null
& $csc /nologo /target:winexe /platform:x64 /optimize+ "/out:$dest\Desk.exe" "/win32manifest:$root\src\app.manifest" "/win32icon:$root\src\desk.ico" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:Microsoft.CSharp.dll `
  "/r:$net\System.Runtime.dll" "/r:$net\System.Runtime.WindowsRuntime.dll" "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll" `
  "/r:$winmd\Windows.Media.winmd" "/r:$winmd\Windows.Foundation.winmd" "/r:$winmd\Windows.Storage.winmd" "/r:$winmd\Windows.Graphics.winmd" "/r:$winmd\Windows.Globalization.winmd" "/r:$winmd\Windows.Devices.winmd" `
  "/r:$winmd\Windows.UI.winmd" "/r:$winmd\Windows.ApplicationModel.winmd" "/r:$winmd\Windows.Networking.winmd" "/r:$winmd\Windows.Data.winmd" "/r:$winmd\Windows.System.winmd" /r:System.Numerics.dll "/r:$net\System.Numerics.Vectors.dll" `
  "/r:$root\lib\Microsoft.Web.WebView2.Core.dll" "/r:$root\lib\Microsoft.Web.WebView2.WinForms.dll" $source
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
