# 递归删除所有 bin 和 obj 文件夹，以及 .vs 隐藏目录
Get-ChildItem -Include bin,obj -Recurse -Force | Remove-Item -Recurse -Force
Remove-Item -Path .\.vs -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "源代码目录已恢复至最干净状态！" -ForegroundColor Green