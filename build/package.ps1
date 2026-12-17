param(
    [string]$Runtime = 'win-x64',
    [string]$Output = 'publish/LittleTips-win-x64'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root $Output

if (-not (Test-Path $source)) {
    throw "未找到发布目录：$source，请先执行 build/publish.ps1"
}

# 缺一不可的运行时文件：缺失时 WinUI 3 自包含程序无法启动
$required = @(
    'LittleTips.exe',
    'LittleTips.dll',
    'resources.pri',
    'Microsoft.ui.xaml.dll',
    'Microsoft.WindowsAppRuntime.Bootstrap.dll',
    'Assets/builtin-scenarios.json',
    'Assets/templates/import-template.csv',
    'Assets/templates/import-template.xlsx',
    'Assets/templates/import-template-array.json',
    'Assets/templates/import-template-scenario.json'
)

foreach ($relative in $required) {
    $path = Join-Path $source $relative
    if (-not (Test-Path $path)) {
        throw "发布目录缺少必需文件：$relative"
    }
}

$version = (Get-Content (Join-Path $root 'src/LittleTips/LittleTips.csproj') -Raw |
    Select-String -Pattern '<Version>([^<]+)</Version>').Matches.Groups[1].Value
if ([string]::IsNullOrWhiteSpace($version)) { $version = '1.0.0' }

$zip = Join-Path $root "publish/LittleTips-$Runtime-v$version.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }

Compress-Archive -Path (Join-Path $source '*') -DestinationPath $zip -Force

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
$size = [Math]::Round((Get-Item $zip).Length / 1MB, 2)

Write-Host "==> 分发包：$zip"
Write-Host "==> 体积：$size MB"
Write-Host "==> SHA256：$hash"
