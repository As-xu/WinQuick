# 清空构建产物
# 处理逻辑：先杀 sing-box 释放文件占用，再删除 bin/obj

$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin = Join-Path $projectDir "bin"
$obj = Join-Path $projectDir "obj"

# 1. 终止所有 sing-box 进程
$procs = Get-Process -Name "sing-box" -ErrorAction SilentlyContinue
if ($procs) {
    Write-Host "正在终止 sing-box 进程..." -ForegroundColor Yellow
    $procs | ForEach-Object {
        Stop-Process -Id $_.Id -Force
        Write-Host "  已终止 PID $($_.Id)"
    }
    Start-Sleep -Seconds 1
} else {
    Write-Host "没有运行中的 sing-box 进程" -ForegroundColor Gray
}

# 2. 删除 bin 和 obj
foreach ($dir in @($bin, $obj)) {
    if (Test-Path $dir) {
        Write-Host "正在删除 $dir ..." -ForegroundColor Yellow
        Remove-Item -Path $dir -Recurse -Force -ErrorAction Stop
        Write-Host "  已删除" -ForegroundColor Green
    } else {
        Write-Host "$dir 不存在，跳过" -ForegroundColor Gray
    }
}

Write-Host "`n清理完成" -ForegroundColor Green
