param(
    [switch]$SkipTests,
    [string]$Version = "1.0.0"
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$dotnet = if ($env:DOTNET_ROOT -and (Test-Path (Join-Path $env:DOTNET_ROOT 'dotnet.exe'))) {
    Join-Path $env:DOTNET_ROOT 'dotnet.exe'
} else {
    'dotnet'
}

& $dotnet restore "$repoRoot\ShinryoOrigin.slnx"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not $SkipTests) {
    & $dotnet test "$repoRoot\ShinryoOrigin.slnx" -c Release -p:UseSharedCompilation=false --no-restore
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$outDir = Join-Path $repoRoot 'dist\ShinryoFM27-Origin'
if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }

& $dotnet publish "$repoRoot\src\ShinryoOrigin.Desktop\ShinryoOrigin.Desktop.csproj" `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none `
    -p:DebugSymbols=false `
    -p:UseSharedCompilation=false `
    -p:Version=$Version `
    -o $outDir
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Get-ChildItem $outDir -Filter '*.pdb' | Remove-Item -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $repoRoot 'LICENSE') (Join-Path $outDir 'LICENSE') -Force

$exePath = Join-Path $outDir 'ShinryoFM27-Origin.exe'
$hash = (Get-FileHash $exePath -Algorithm SHA256).Hash.ToLowerInvariant()
[System.IO.File]::WriteAllText((Join-Path $outDir 'SHA256SUMS.txt'), "$hash  ShinryoFM27-Origin.exe`n", [System.Text.UTF8Encoding]::new($false))

$readme = @"
ShinryoFM27-Origin v$Version
============================
100% Clean-Room Original Football Manager 27 Live Editor & Tactical Analytics Suite.
Xây dựng mới hoàn toàn từ đầu · Giấy phép MIT (LICENSE).

- Thư mục dữ liệu riêng: %LocalApplicationData%\ShinryoFM27-Origin\
- Hỗ trợ kết nối trực tiếp FM27 trên Windows (game_plugin.dll: 27.0.0 -> 27.1.1)
  hoặc chạy chế độ Sandbox Demo ngay lập tức khi chưa mở game.
- Giữ nguyên thư mục data\ cùng cấp với ShinryoFM27-Origin.exe.
- Kiểm tra toàn vẹn file qua SHA256SUMS.txt.
"@
[System.IO.File]::WriteAllText((Join-Path $outDir 'READ-ME.txt'), $readme, [System.Text.UTF8Encoding]::new($true))

$zipPath = Join-Path $repoRoot "dist\ShinryoFM27-Origin-v$Version-win-x64.zip"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -CompressionLevel Optimal -Force

Write-Output "Published clean-room release to: $outDir"
Write-Output "Packaged portable zip to: $zipPath"
Get-ChildItem $outDir | Select-Object Name, Length, LastWriteTime
Write-Output ("SHA256SUMS.txt: $hash  ShinryoFM27-Origin.exe")
