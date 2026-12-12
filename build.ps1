# 编译 WallpaperEngine-download-Fix（使用系统自带 csc，无需安装 Visual Studio）
#
#   .\build.ps1              编译 GUI 版
#   .\build.ps1 -Console     额外编译控制台诊断版 doctor-console.exe

param(
    [switch]$Console
)

$ErrorActionPreference = 'Stop'

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw '找不到 csc.exe，请安装 .NET Framework 4.x'
}

$src = Join-Path $PSScriptRoot 'WallpaperEngine-download-Fix.cs'
if (-not (Test-Path $src)) {
    throw "找不到源码: $src"
}

$gui = Join-Path $PSScriptRoot 'WallpaperEngine-download-Fix.exe'
& $csc /nologo /target:winexe /codepage:65001 /optimize+ /define:REQUIRE_ADMIN /win32manifest:"$PSScriptRoot\app.manifest" /out:"$gui" "$src"
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
Write-Host "OK -> $gui" -ForegroundColor Green

if ($Console) {
    $con = Join-Path $PSScriptRoot 'doctor-console.exe'
    & $csc /nologo /target:exe /codepage:65001 /optimize+ /out:"$con" "$src"
    if ($LASTEXITCODE -ne 0) { throw '控制台版编译失败' }
    Write-Host "OK -> $con" -ForegroundColor Green
}
