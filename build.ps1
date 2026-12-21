# 重新发布「Token Lens」绿色单文件 exe
# 用法：在源码根目录执行  .\build.ps1
# 要求：已安装 .NET 8 SDK（自动查找 PATH / 常见安装目录；也可用环境变量 DOTNET_EXE 指定 dotnet.exe）
# 产物：..\TokenLens\TokenLens.exe（覆盖）
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "src\TokenLens\TokenLens.csproj"
$out  = Join-Path $root "_publish"
$dest = Join-Path (Split-Path $root -Parent) "TokenLens"

function Resolve-Dotnet {
    if ($env:DOTNET_EXE) {
        if (-not (Test-Path $env:DOTNET_EXE)) {
            throw "环境变量 DOTNET_EXE 指向的文件不存在：$env:DOTNET_EXE"
        }
        return $env:DOTNET_EXE
    }
    if (Get-Command dotnet -ErrorAction SilentlyContinue) { return "dotnet" }

    $candidates = @()
    if ($env:DOTNET_ROOT) { $candidates += (Join-Path $env:DOTNET_ROOT "dotnet.exe") }
    if ($env:ProgramFiles) { $candidates += (Join-Path $env:ProgramFiles "dotnet\dotnet.exe") }
    $pf86 = [Environment]::GetEnvironmentVariable("ProgramFiles(x86)")
    if ($pf86) { $candidates += (Join-Path $pf86 "dotnet\dotnet.exe") }
    if ($env:LOCALAPPDATA) { $candidates += (Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe") }
    if ($env:USERPROFILE) { $candidates += (Join-Path $env:USERPROFILE ".dotnet\dotnet.exe") }
    foreach ($candidate in $candidates) {
        if (Test-Path $candidate) { return $candidate }
    }
    throw "未找到 dotnet。请先安装 .NET 8 SDK（https://dotnet.microsoft.com/download/dotnet/8.0），或设置环境变量 DOTNET_EXE 指向 dotnet.exe"
}

$dotnet = Resolve-Dotnet
$sdkLines = @(& $dotnet --list-sdks 2>$null)
$hasSdk = $false
foreach ($line in $sdkLines) {
    if (([string]$line) -match '^\s*(\d+)\.' -and [int]$Matches[1] -ge 8) { $hasSdk = $true; break }
}
if (-not $hasSdk) {
    throw "找到 dotnet（$dotnet），但没有 .NET 8 或更高版本 SDK。请安装 .NET 8 SDK：https://dotnet.microsoft.com/download/dotnet/8.0 ；或设置环境变量 DOTNET_EXE 指向已安装 SDK 的 dotnet.exe"
}

& $dotnet publish $proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $out

if ($LASTEXITCODE -ne 0) { throw "发布失败" }

New-Item -ItemType Directory -Path $dest -Force | Out-Null
Copy-Item (Join-Path $out "TokenLens.exe") (Join-Path $dest "TokenLens.exe") -Force
Copy-Item (Join-Path $root "README.md") (Join-Path $dest "README.md") -Force
Copy-Item (Join-Path $root "CHANGELOG.md") (Join-Path $dest "CHANGELOG.md") -Force
Remove-Item $out -Recurse -Force
Remove-Item (Join-Path $root "src\TokenLens\bin") -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $root "src\TokenLens\obj") -Recurse -Force -ErrorAction SilentlyContinue

$size = [math]::Round((Get-Item (Join-Path $dest "TokenLens.exe")).Length / 1MB, 1)
Write-Host "完成：$dest\TokenLens.exe（$size MB）" -ForegroundColor Green
