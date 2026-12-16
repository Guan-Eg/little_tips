# 刷新 Windows 对 exe 图标的缓存：重新打包后若任务栏 / 资源管理器仍显示旧图标，运行本脚本即可。
# Windows 按 exe 路径缓存图标；资源管理器进程重启后会重新从 exe 图标资源加载。
param(
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'

if (-not $Quiet) { Write-Host '==> 正在刷新图标缓存（资源管理器会短暂重启）...' }

Stop-Process -Name explorer -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 1200

if (-not (Get-Process -Name explorer -ErrorAction SilentlyContinue)) {
    Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe')
}

Start-Sleep -Milliseconds 1500

if (-not $Quiet) { Write-Host '==> 完成：任务栏与资源管理器将显示最新的 exe 图标' }
