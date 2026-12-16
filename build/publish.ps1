param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$Output = 'publish/LittleTips-win-x64'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/LittleTips/LittleTips.csproj'
$outputPath = Join-Path $root $Output

Write-Host "==> dotnet publish $Configuration $Runtime -> $outputPath"

dotnet publish $project `
    -c $Configuration `
    -r $Runtime `
    -p:Platform=x64 `
    --self-contained true `
    -p:WindowsPackageType=None `
    -p:WindowsAppSDKSelfContained=true `
    -p:PublishSingleFile=false `
    -p:PublishTrimmed=false `
    -p:GenerateAppxPackageOnBuild=false `
    -o $outputPath

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失败，退出码 $LASTEXITCODE"
}

Write-Host "==> 发布完成：$outputPath"
