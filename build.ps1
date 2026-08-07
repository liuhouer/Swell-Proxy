# build.ps1

$ErrorActionPreference = "Stop"
$outDir = ".\publish_output"

# 1. 清理并创建全新的输出目录
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Path $outDir | Out-Null

Write-Host "====== 编译并发布 Swell Proxy 主程序 (常规解压版) ======" -ForegroundColor Cyan
dotnet publish AnywhereWinUI.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  /p:PublishSingleFile=false `
  /p:PublishTrimmed=true `
  /p:TrimMode=partial `
  /p:PublishReadyToRun=false `
  -o "$outDir"

Write-Host "`n====== 打包完成！======" -ForegroundColor Green
Write-Host "产物存储在: $(Resolve-Path $outDir)"

# 统计输出目录总大小和可执行文件
$totalSize = (Get-ChildItem $outDir -Recurse | Measure-Object -Property Length -Sum).Sum / 1MB
Write-Host ("发布目录总体积: {0:N2} MB" -f $totalSize) -ForegroundColor Yellow