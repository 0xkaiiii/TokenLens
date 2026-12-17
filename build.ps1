# 重新发布「Token Lens」绿色单文件 exe
# 用法：在源码根目录执行  .\build.ps1
# 要求：已安装 .NET 8 SDK（dotnet 在 PATH 中，或用环境变量 DOTNET_EXE 指定 dotnet.exe）
# 产物：..\TokenLens\TokenLens.exe（覆盖）
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$proj = Join-Path $root "src\TokenLens\TokenLens.csproj"
$out  = Join-Path $root "_publish"
$dest = Join-Path (Split-Path $root -Parent) "TokenLens"

# 可用环境变量 DOTNET_EXE 指定 dotnet.exe；默认使用 PATH 中的 dotnet
$dotnet = if ($env:DOTNET_EXE) { $env:DOTNET_EXE } else { "dotnet" }
if (-not (Get-Command $dotnet -ErrorAction SilentlyContinue)) {
    throw "未找到 dotnet：请安装 .NET 8 SDK，或设置环境变量 DOTNET_EXE 指向 dotnet.exe"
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

