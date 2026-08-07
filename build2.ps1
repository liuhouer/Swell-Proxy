# build.ps1

$ErrorActionPreference = "Stop"
$outDir = ".\publish_output"

# 1. 清理并创建全新的输出目录
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
New-Item -ItemType Directory -Path $outDir | Out-Null

Write-Host "====== [1/2] 编译并发布 Swell.Updater (Native AOT) ======" -ForegroundColor Cyan
dotnet publish AnywhereWinUI.Updater/AnywhereWinUI.Updater.csproj `
  -c Release `
  -r win-x64 `
  -o "$outDir"

Write-Host "`n====== [2/2] 编译并发布 Swell Proxy 主程序 (单文件瘦身版) ======" -ForegroundColor Cyan
# 注意：如果你的主项目文件在根目录下，请去掉前面的 AnywhereWinUI/ 路径前缀
dotnet publish AnywhereWinUI.csproj `
  -c Release `
  -r win-x64 `
  --self-contained true `
  /p:PublishSingleFile=true `
  /p:IncludeNativeLibrariesForSelfExtract=true `
  /p:EnableCompressionInSingleFile=true `
  /p:PublishTrimmed=true `
  /p:TrimMode=partial `
  /p:PublishReadyToRun=false `
  -o "$outDir"

Write-Host "`n====== 打包完成！======" -ForegroundColor Green
Write-Host "产物存储在: $(Resolve-Path $outDir)"

Get-ChildItem $outDir | Select-Object Name, @{Name="Size(MB)";Expression={"{0:N2}" -f ($_.Length / 1MB)}}