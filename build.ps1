<#
.SYNOPSIS
  Builds ListaryWinKey.exe, the portable zip and the installer.

.DESCRIPTION
  Needs nothing beyond Windows: it uses the C# compiler that ships with the
  .NET Framework. The installer step needs Inno Setup 6 (skipped with a warning
  if it isn't installed, or always with -SkipInstaller; -RequireInstaller makes
  a missing Inno Setup an error, so a release can't go out without it).

.EXAMPLE
  .\build.ps1 -Version 1.2.0
#>
[CmdletBinding()]
param(
    [string]$Version = '1.0.0',
    [switch]$SkipInstaller,
    [switch]$RequireInstaller
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version must look like 1.2.3, got '$Version'" }

$root = $PSScriptRoot
$obj  = Join-Path $root 'obj'
$bin  = Join-Path $root 'bin'
$dist = Join-Path $root 'dist'
foreach ($d in $obj, $bin, $dist) {
    if (Test-Path $d) { Remove-Item -Recurse -Force $d }
    New-Item -ItemType Directory $d | Out-Null
}

# --- compile -----------------------------------------------------------------
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'The .NET Framework 4 C# compiler (csc.exe) was not found.' }

$versionInfo = @"
using System.Reflection;
[assembly: AssemblyTitle("ListaryWinKey")]
[assembly: AssemblyDescription("Opens Listary when the Windows key is pressed on its own")]
[assembly: AssemblyProduct("ListaryWinKey")]
[assembly: AssemblyCopyright("MIT License")]
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@
Set-Content -Path (Join-Path $obj 'VersionInfo.cs') -Value $versionInfo -Encoding UTF8

$exe = Join-Path $bin 'ListaryWinKey.exe'
$sources = @(Get-ChildItem (Join-Path $root 'src\*.cs') | ForEach-Object FullName) + (Join-Path $obj 'VersionInfo.cs')
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /warnaserror+ `
    "/out:$exe" "/win32manifest:$(Join-Path $root 'src\app.manifest')" `
    /r:System.dll /r:System.Windows.Forms.dll @sources
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "Built $exe"

# --- startup task definition (schtasks wants UTF-16) --------------------------
$taskXml = Get-Content -Raw -Encoding UTF8 (Join-Path $root 'installer\ListaryWinKey.task.xml')
[IO.File]::WriteAllText((Join-Path $obj 'ListaryWinKey.task.xml'),
    "<?xml version=`"1.0`" encoding=`"UTF-16`"?>`r`n" + $taskXml, [Text.Encoding]::Unicode)

# --- portable zip -------------------------------------------------------------
$zip = Join-Path $dist "ListaryWinKey-$Version-portable.zip"
Compress-Archive -Path $exe, (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') -DestinationPath $zip
Write-Host "Built $zip"

# --- installer ----------------------------------------------------------------
if (-not $SkipInstaller) {
    $iscc = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1

    if ($iscc) {
        & $iscc /Q "/DAppVersion=$Version" (Join-Path $root 'installer\ListaryWinKey.iss')
        if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with exit code $LASTEXITCODE" }
        Write-Host "Built $(Join-Path $dist "ListaryWinKey-Setup-$Version.exe")"
    } elseif ($RequireInstaller) {
        throw 'Inno Setup 6 not found.'
    } else {
        Write-Warning 'Inno Setup 6 not found; skipped the installer.'
    }
}

# --- checksums ----------------------------------------------------------------
Get-ChildItem $dist -File | Where-Object Name -ne 'SHA256SUMS.txt' | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
} | Set-Content -Path (Join-Path $dist 'SHA256SUMS.txt') -Encoding ASCII
