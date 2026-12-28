# 重新发布「Token Lens」绿色单文件 exe
# 用法：在源码根目录执行  .\build.ps1
# 要求：已安装 .NET 8 SDK（自动查找环境变量 DOTNET_EXE / 项目根目录 .dotnet / PATH / 常见安装目录）
# 产物：..\TokenLens\TokenLens.exe（覆盖），并同步 README.md 与 CHANGELOG.md
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "src\TokenLens\TokenLens.csproj"
$out  = Join-Path $root "_publish"
$dest = Join-Path (Split-Path $root -Parent) "TokenLens"

function Get-DotnetCandidates {
    $list = @()
    if ($env:DOTNET_EXE) { $list += $env:DOTNET_EXE }
    $localSdk = Join-Path $root ".dotnet\dotnet.exe"
    if (Test-Path $localSdk) { $list += $localSdk }
    if (Get-Command dotnet -ErrorAction SilentlyContinue) { $list += "dotnet" }
    if ($env:DOTNET_ROOT) { $list += (Join-Path $env:DOTNET_ROOT "dotnet.exe") }
    if ($env:ProgramFiles) { $list += (Join-Path $env:ProgramFiles "dotnet\dotnet.exe") }
    $pf86 = [Environment]::GetEnvironmentVariable("ProgramFiles(x86)")
    if ($pf86) { $list += (Join-Path $pf86 "dotnet\dotnet.exe") }
    if ($env:LOCALAPPDATA) { $list += (Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe") }
    if ($env:USERPROFILE) { $list += (Join-Path $env:USERPROFILE ".dotnet\dotnet.exe") }
    return $list | Select-Object -Unique
}

function Test-DotnetSdk([string]$exe) {
    try {
        $lines = @(& $exe --list-sdks 2>$null)
        foreach ($line in $lines) {
            if (([string]$line) -match '^\s*(\d+)\.' -and [int]$Matches[1] -ge 8) { return $true }
        }
    } catch { }
    return $false
}

$tried = @()
$dotnet = $null
foreach ($candidate in Get-DotnetCandidates) {
    if ($candidate -ne "dotnet" -and -not (Test-Path $candidate)) { continue }
    $tried += $candidate
    if (Test-DotnetSdk $candidate) { $dotnet = $candidate; break }
}
if (-not $dotnet) {
    if ($tried.Count -gt 0) {
        throw "找到 dotnet（$($tried -join '、')），但没有 .NET 8 或更高版本 SDK。请安装 .NET 8 SDK：https://dotnet.microsoft.com/download/dotnet/8.0 ；或设置环境变量 DOTNET_EXE 指向已安装 SDK 的 dotnet.exe"
    }
    throw "未找到 dotnet。请先安装 .NET 8 SDK（https://dotnet.microsoft.com/download/dotnet/8.0），或设置环境变量 DOTNET_EXE 指向 dotnet.exe"
}

& $dotnet publish $proj -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -o $out

if ($LASTEXITCODE -ne 0) { throw "发布失败" }

New-Item -ItemType Directory -Path $dest -Force | Out-Null
$destExe = Join-Path $dest "TokenLens.exe"
Copy-Item (Join-Path $out "TokenLens.exe") $destExe -Force
Copy-Item (Join-Path $root "README.md") (Join-Path $dest "README.md") -Force
Copy-Item (Join-Path $root "CHANGELOG.md") (Join-Path $dest "CHANGELOG.md") -Force
Remove-Item $out -Recurse -Force
Remove-Item (Join-Path $root "src\TokenLens\bin") -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $root "src\TokenLens\obj") -Recurse -Force -ErrorAction SilentlyContinue

$size = [math]::Round((Get-Item $destExe).Length / 1MB, 1)
Write-Host "完成：$destExe（$size MB）" -ForegroundColor Green
