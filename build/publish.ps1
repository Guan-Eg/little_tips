param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$Output = 'publish/LittleTips-win-x64'
)

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/LittleTips/LittleTips.csproj'
$outputPath = Join-Path $root $Output

# dotnet build 只在自己的 SDK 目录下找 PRI/MSIX 打包任务，需要显式指向 VS 的任务目录
$tasksPath = $null
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path $vswhere) {
    $instances = & $vswhere -all -products * -format value -property installationPath
    foreach ($instance in $instances) {
        $candidate = Join-Path $instance 'MSBuild\Microsoft\VisualStudio\v17.0\AppxPackage'
        if (Test-Path (Join-Path $candidate 'Microsoft.Build.AppxPackage.dll')) {
            # 末尾用正斜杠：MSBuild 目标会把文件名直接拼在属性值后面
            $tasksPath = "$candidate/"
            break
        }
    }
}

$publishArgs = @(
    'publish', $project,
    '-c', $Configuration,
    '-r', $Runtime,
    '-p:Platform=x64',
    '--self-contained', 'true',
    '-p:WindowsPackageType=None',
    '-p:WindowsAppSDKSelfContained=true',
    '-p:PublishSingleFile=false',
    '-p:PublishTrimmed=false',
    '-p:GenerateAppxPackageOnBuild=false',
    '-o', $outputPath
)

if ($tasksPath) {
    Write-Host "==> 使用打包任务目录: $tasksPath"
    $publishArgs += "-p:AppxMSBuildToolsPath=$tasksPath"
} else {
    Write-Warning '未找到 VS 的 MSIX/PRI 打包任务（Microsoft.Build.AppxPackage.dll），resources.pri 将无法生成；请安装 Visual Studio 2022 / Build Tools 的「Windows 应用程序开发」工作负载。'
}

Write-Host "==> dotnet publish $Configuration $Runtime -> $outputPath"

dotnet @publishArgs

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish 失败，退出码 $LASTEXITCODE"
}

Write-Host "==> 发布完成：$outputPath"
