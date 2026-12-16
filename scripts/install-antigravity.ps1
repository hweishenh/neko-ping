<#
.SYNOPSIS
  Builds (if needed) and installs NekoPing + the Antigravity plugin locally.
#>
[CmdletBinding()]
param(
    [switch]$EnableAutostart,
    [switch]$NoStart
)

$ErrorActionPreference = "Stop"

$RepoRoot = Split-Path -Parent $PSScriptRoot
$DistExe = Join-Path $RepoRoot "dist\NekoPing.exe"
$InstallDir = Join-Path $env:LOCALAPPDATA "NekoPing"
$PluginDir = Join-Path $env:USERPROFILE ".gemini\config\plugins\neko-ping"

# Stop running NekoPing cleanly before replacing binary
if (Test-Path (Join-Path $InstallDir "NekoPing.exe")) {
    try {
        & (Join-Path $InstallDir "NekoPing.exe") quit | Out-Null
        Start-Sleep -Milliseconds 350
    } catch {}
}
Get-Process -Name "NekoPing" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 200

if (-not (Test-Path $DistExe)) {
    & (Join-Path $PSScriptRoot "build.ps1")
}

# 1. Install NekoPing binary & default skins to %LOCALAPPDATA%\NekoPing
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Force $DistExe (Join-Path $InstallDir "NekoPing.exe")

$TargetSkins = Join-Path $InstallDir "skins"
if (Test-Path $TargetSkins) {
    Remove-Item -Recurse -Force $TargetSkins
}
Copy-Item -Recurse -Force (Join-Path $RepoRoot "skins") $TargetSkins

# 2. Install Antigravity Plugin bundle to ~/.gemini/config/plugins/neko-ping
New-Item -ItemType Directory -Force -Path $PluginDir | Out-Null
Copy-Item -Recurse -Force (Join-Path $RepoRoot "adapters\antigravity\*") $PluginDir

# 3. Optional Windows autostart
if ($EnableAutostart) {
    Set-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "NekoPing" -Value "`"$(Join-Path $InstallDir 'NekoPing.exe')`" --daemon"
}

Write-Host ""
Write-Host "NekoPing installed successfully!" -ForegroundColor Green
Write-Host "  App binary : $(Join-Path $InstallDir 'NekoPing.exe')"
Write-Host "  Plugin dir : $PluginDir"
Write-Host "  Config dir : $(Join-Path $env:USERPROFILE '.neko-ping')"

if (-not $NoStart) {
    Start-Process -FilePath (Join-Path $InstallDir "NekoPing.exe") -ArgumentList "--daemon"
    Write-Host "  Daemon     : Started (blue-purple catgirl is live on desktop & tray!)" -ForegroundColor Cyan
}
