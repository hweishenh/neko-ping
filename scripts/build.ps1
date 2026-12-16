<#
.SYNOPSIS
  Zero-SDK build script for NekoPing.exe using Windows built-in .NET Framework 4.x csc.exe.
#>
[CmdletBinding()]
param(
    [string]$OutDir = ""
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutDir)) {
    $OutDir = Join-Path $RepoRoot "dist"
}

$FrameworkDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$CscPath = Join-Path $FrameworkDir "csc.exe"
$WpfDir = Join-Path $FrameworkDir "WPF"

if (-not (Test-Path $CscPath)) {
    throw "Built-in .NET Framework csc.exe not found at $CscPath"
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$OutExe = Join-Path $OutDir "NekoPing.exe"
$IconPath = Join-Path $RepoRoot "skins\antigravity-neko\app.ico"

$Sources = Get-ChildItem -Path (Join-Path $RepoRoot "src\NekoPing") -Filter "*.cs" | Select-Object -ExpandProperty FullName

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:x64",
    "/out:$OutExe",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Xaml.dll",
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:$WpfDir\UIAutomationClient.dll",
    "/r:$WpfDir\UIAutomationTypes.dll"
)

if (Test-Path $IconPath) {
    $ArgsList += "/win32icon:$IconPath"
}

$ArgsList += $Sources

Write-Host "Compiling NekoPing.exe with built-in .NET csc.exe..." -ForegroundColor Cyan
& $CscPath @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

# Copy default skins into dist/skins so dist/ is directly runnable
$DistSkins = Join-Path $OutDir "skins"
if (Test-Path $DistSkins) {
    Remove-Item -Recurse -Force $DistSkins
}
Copy-Item -Recurse -Force (Join-Path $RepoRoot "skins") $DistSkins

$SizeKB = [math]::Round((Get-Item $OutExe).Length / 1KB, 1)
Write-Host "Build succeeded: $OutExe ($SizeKB KB)" -ForegroundColor Green
