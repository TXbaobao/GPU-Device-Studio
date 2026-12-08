# GPU Device Studio - 构建脚本
# 目标框架: .NET Framework 4.8（Windows 10 1903+ / Windows 11 系统自带）
# 产物: bin\Release\net48\GpuManager.exe（约 120 KB，单文件，零外部依赖）

$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot

# 图标不入库，缺失时用纯标准库脚本生成
if (-not (Test-Path 'Assets\app.ico')) {
    if (Get-Command python -ErrorAction SilentlyContinue) {
        Write-Host '生成图标 Assets\app.ico ...'
        python Assets\make_icon.py | Out-Null
    } else {
        Write-Warning '未找到 Python，跳过图标生成（exe 将不带图标，不影响功能）'
    }
}

Get-Process GpuManager -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

dotnet build GpuManager.csproj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw '构建失败' }

$exe = Join-Path $PSScriptRoot 'bin\Release\net48\GpuManager.exe'
$kb  = [math]::Round((Get-Item $exe).Length / 1KB)
Write-Host ''
Write-Host "输出: $exe"
Write-Host "体积: $kb KB"
Write-Host '依赖: 仅需系统自带的 .NET Framework 4.8（Win10 1903+ / Win11 默认启用）'
