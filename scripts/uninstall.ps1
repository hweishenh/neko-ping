<#
.SYNOPSIS
  Cleanly stops and uninstalls NekoPing and its Antigravity plugin.
#>
[CmdletBinding()]
param(
    [switch]$RemoveConfig
)

$ErrorActionPreference = "Stop"

$InstallDir = Join-Path $env:LOCALAPPDATA "NekoPing"
$PluginDir = Join-Path $env:USERPROFILE ".gemini\config\plugins\neko-ping"
$ConfigDir = Join-Path $env:USERPROFILE ".neko-ping"

if (Test-Path (Join-Path $InstallDir "NekoPing.exe")) {
    try { & (Join-Path $InstallDir "NekoPing.exe") quit | Out-Null } catch {}
    Start-Sleep -Milliseconds 300
}
Get-Process -Name "NekoPing" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

Remove-ItemProperty -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run" -Name "NekoPing" -ErrorAction SilentlyContinue

if (Test-Path $InstallDir) {
    Remove-Item -Recurse -Force $InstallDir
    Write-Host "Removed $InstallDir" -ForegroundColor Yellow
}
if (Test-Path $PluginDir) {
    Remove-Item -Recurse -Force $PluginDir
    Write-Host "Removed $PluginDir" -ForegroundColor Yellow
}
if ($RemoveConfig -and (Test-Path $ConfigDir)) {
    Remove-Item -Recurse -Force $ConfigDir
    Write-Host "Removed $ConfigDir" -ForegroundColor Yellow
}

Write-Host "NekoPing uninstalled cleanly." -ForegroundColor Green
