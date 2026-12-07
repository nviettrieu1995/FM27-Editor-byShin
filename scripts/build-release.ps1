param(
    [switch]$SkipTests,
    [string]$Version = "3.10.5"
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
if (Test-Path $outDir) {
    try {
        Remove-Item -Recurse -Force $outDir -ErrorAction Stop
    } catch {
        $outDir = Join-Path $repoRoot "dist\ShinryoFM27-Origin-v$Version"
        Write-Warning "dist\ShinryoFM27-Origin is currently locked by a running instance; publishing to $outDir instead."
        if (Test-Path $outDir) { Remove-Item -Recurse -Force $outDir }
    }
}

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
- Kiến trúc clean-room 100% MIT: không đóng gói bảng offset từ bên thứ ba.
  Khi kết nối trực tiếp FM27 đang chạy trên Windows, công cụ tự động quét PE32+/RTTI runtime
  và lưu hồ sơ cục bộ tại %LocalApplicationData%\ShinryoFM27-Origin\user-memory-profile.json
  (theo chuẩn schema sạch data\profile-schema.example.json) để đọc ghi trực tiếp từ save thật.
- Kiểm tra toàn vẹn file qua SHA256SUMS.txt.
"@
[System.IO.File]::WriteAllText((Join-Path $outDir 'READ-ME.txt'), $readme, [System.Text.UTF8Encoding]::new($true))

$zipPath = Join-Path $repoRoot "dist\ShinryoFM27-Origin-v$Version-win-x64.zip"
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Compress-Archive -Path "$outDir\*" -DestinationPath $zipPath -CompressionLevel Optimal -Force

$releaseDir = Join-Path $repoRoot "dist\release-v$Version"
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
$friendlyExe = Join-Path $releaseDir "ShinryoFM27-Origin-v$Version-Windows-64bit.exe"
$friendlyZip = Join-Path $releaseDir "ShinryoFM27-Origin-v$Version-Windows-Portable.zip"
Copy-Item $exePath $friendlyExe -Force
Copy-Item $zipPath $friendlyZip -Force

Write-Output "Published clean-room release to: $outDir"
Write-Output "Packaged portable zip to: $zipPath"
Write-Output "Release Windows .exe:      $friendlyExe"
Write-Output "Release Windows .zip:      $friendlyZip"
Get-ChildItem $outDir | Select-Object Name, Length, LastWriteTime
Write-Output ("SHA256SUMS.txt: $hash  ShinryoFM27-Origin.exe")
