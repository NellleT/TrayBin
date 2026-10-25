# Builds bin\TrayBin.exe with the C# compiler that ships with .NET Framework 4.x (part of Windows).
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$src = Join-Path $root 'src'
$out = Join-Path $root 'bin'
$obj = Join-Path $root 'obj'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'csc.exe from .NET Framework 4.x not found' }

New-Item -ItemType Directory -Force $out, $obj | Out-Null

# The exe icon is drawn by the same code that draws the tray icons.
$painter = Get-Content -Raw -Encoding UTF8 (Join-Path $src 'IconPainter.cs')
Add-Type -TypeDefinition $painter -ReferencedAssemblies System.Drawing
$ico = Join-Path $obj 'TrayBin.ico'
[TrayBin.IconPainter]::SaveAppIcon($ico)

$sources = Get-ChildItem (Join-Path $src '*.cs') | ForEach-Object { $_.FullName }
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu `
    "/out:$(Join-Path $out 'TrayBin.exe')" `
    "/win32icon:$ico" `
    "/win32manifest:$(Join-Path $src 'app.manifest')" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    $sources
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }

Write-Host "OK: $(Join-Path $out 'TrayBin.exe')"
