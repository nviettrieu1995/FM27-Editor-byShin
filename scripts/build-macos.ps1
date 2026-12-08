param(
    [switch]$SkipTests,
    [string]$Version = "3.11.0",
    [string[]]$Rids = @("osx-arm64", "osx-x64")
)

$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Version '$Version' must match semantic format MAJOR.MINOR.PATCH (e.g. 3.10.0)."
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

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

function Write-IcnsFromPng {
    param(
        [string]$PngPath,
        [string]$IcnsPath
    )
    $pngBytes = [System.IO.File]::ReadAllBytes($PngPath)
    if ($pngBytes.Length -lt 24) { throw "Invalid PNG asset: $PngPath" }

    # Big-endian IHDR width at offset 16..19 determines canonical Apple OSType
    $width = ([uint32]$pngBytes[16] -shl 24) -bor ([uint32]$pngBytes[17] -shl 16) -bor ([uint32]$pngBytes[18] -shl 8) -bor [uint32]$pngBytes[19]
    $osType = switch ($width) {
        128 { "ic07" }
        256 { "ic08" }
        512 { "ic09" }
        1024 { "ic10" }
        default { "ic08" }
    }

    $chunkLen = [uint32](8 + $pngBytes.Length)
    $totalLen = [uint32](8 + $chunkLen)
    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    try {
        $bw.Write([System.Text.Encoding]::ASCII.GetBytes("icns"))
        $bw.Write([byte](($totalLen -shr 24) -band 0xFF))
        $bw.Write([byte](($totalLen -shr 16) -band 0xFF))
        $bw.Write([byte](($totalLen -shr 8) -band 0xFF))
        $bw.Write([byte]($totalLen -band 0xFF))

        $bw.Write([System.Text.Encoding]::ASCII.GetBytes($osType))
        $bw.Write([byte](($chunkLen -shr 24) -band 0xFF))
        $bw.Write([byte](($chunkLen -shr 16) -band 0xFF))
        $bw.Write([byte](($chunkLen -shr 8) -band 0xFF))
        $bw.Write([byte]($chunkLen -band 0xFF))
        $bw.Write($pngBytes)
        $bw.Flush()
        [System.IO.File]::WriteAllBytes($IcnsPath, $ms.ToArray())
    } finally {
        $bw.Dispose()
        $ms.Dispose()
    }
}

function Set-ZipCentralDirectoryUnixHost {
    param([string]$ZipPath)
    $bytes = [System.IO.File]::ReadAllBytes($ZipPath)
    $minStart = [Math]::Max(0, $bytes.Length - 65560)
    $eocdPos = -1
    for ($i = $bytes.Length - 22; $i -ge $minStart; $i--) {
        if ($bytes[$i] -eq 0x50 -and $bytes[$i + 1] -eq 0x4B -and $bytes[$i + 2] -eq 0x05 -and $bytes[$i + 3] -eq 0x06) {
            $commentLen = [BitConverter]::ToUInt16($bytes, $i + 20)
            if ($i + 22 + $commentLen -eq $bytes.Length) {
                $eocdPos = $i
                break
            }
        }
    }
    if ($eocdPos -lt 0) { throw "Invalid ZIP archive (missing EOCD): $ZipPath" }

    $cdEntries = [BitConverter]::ToUInt16($bytes, $eocdPos + 10)
    $cdOffset = [BitConverter]::ToUInt32($bytes, $eocdPos + 16)
    if ($cdEntries -eq 0xFFFF -or $cdOffset -eq [uint32]::MaxValue) {
        throw "ZIP64 archives are not supported by Set-ZipCentralDirectoryUnixHost: $ZipPath"
    }
    $pos = [long]$cdOffset
    for ($e = 0; $e -lt $cdEntries; $e++) {
        if ($pos + 46 -gt $eocdPos -or $bytes[$pos] -ne 0x50 -or $bytes[$pos + 1] -ne 0x4B -or $bytes[$pos + 2] -ne 0x01 -or $bytes[$pos + 3] -ne 0x02) {
            throw "Corrupt ZIP Central Directory record at $pos in $ZipPath"
        }
        # Byte +5 of Central Directory header is version-made-by HostSystem (3 = UNIX) so macOS unzip preserves +x
        $bytes[$pos + 5] = 0x03
        $nameLen = [BitConverter]::ToUInt16($bytes, $pos + 28)
        $extraLen = [BitConverter]::ToUInt16($bytes, $pos + 30)
        $commentLen = [BitConverter]::ToUInt16($bytes, $pos + 32)
        $pos += 46 + $nameLen + $extraLen + $commentLen
    }
    [System.IO.File]::WriteAllBytes($ZipPath, $bytes)
}

function New-MacZipWithUnixPermissions {
    param(
        [string]$SourceRoot,
        [string]$ZipPath,
        [string]$ExecutableRelativePath
    )
    if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }
    $zipStream = [System.IO.File]::Open($ZipPath, [System.IO.FileMode]::Create)
    $archive = New-Object System.IO.Compression.ZipArchive($zipStream, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $rootFull = (Resolve-Path $SourceRoot).Path.TrimEnd('\', '/')
        $files = Get-ChildItem -Path $rootFull -Recurse -File
        foreach ($f in $files) {
            $rel = $f.FullName.Substring($rootFull.Length + 1).Replace('\', '/')
            $entry = $archive.CreateEntry($rel, [System.IO.Compression.CompressionLevel]::Optimal)
            $isExec = ($rel -eq $ExecutableRelativePath)
            # Unix regular file mode shifted left 16 bits: 0100755 for Mach-O binary, 0100644 for resources
            $unixMode = if ($isExec) { 0x81ED -shl 16 } else { 0x81A4 -shl 16 }
            $entry.ExternalAttributes = $unixMode
            $inStream = [System.IO.File]::OpenRead($f.FullName)
            $outStream = $entry.Open()
            try {
                $inStream.CopyTo($outStream)
            } finally {
                $outStream.Dispose()
                $inStream.Dispose()
            }
        }
    } finally {
        $archive.Dispose()
        $zipStream.Dispose()
    }
    Set-ZipCentralDirectoryUnixHost -ZipPath $ZipPath
}

$plistSrc = Join-Path $repoRoot 'src\ShinryoOrigin.Desktop\Assets\Info.plist'
$iconPng = Join-Path $repoRoot 'src\ShinryoOrigin.Desktop\Assets\icon.png'
$plistRaw = Get-Content $plistSrc -Raw -Encoding UTF8
$plistContent = [regex]::Replace(
    $plistRaw,
    '(<key>CFBundleShortVersionString</key>\s*<string>)[^<]*(</string>)',
    "`${1}$Version`${2}"
)
$plistContent = [regex]::Replace(
    $plistContent,
    '(<key>CFBundleVersion</key>\s*<string>)[^<]*(</string>)',
    "`${1}$Version`${2}"
)

foreach ($rid in $Rids) {
    $stageDir = Join-Path $repoRoot "dist\ShinryoFM27-Origin-v$Version-$rid"
    $rawDir = Join-Path $stageDir "_raw"
    $appBundle = Join-Path $stageDir "ShinryoFM27-Origin.app"
    $contentsDir = Join-Path $appBundle "Contents"
    $macOsDir = Join-Path $contentsDir "MacOS"
    $resDir = Join-Path $contentsDir "Resources"

    if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
    New-Item -ItemType Directory -Force -Path $macOsDir, $resDir | Out-Null

    & $dotnet publish "$repoRoot\src\ShinryoOrigin.Desktop\ShinryoOrigin.Desktop.csproj" `
        -c Release `
        -r $rid `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -p:UseSharedCompilation=false `
        -p:Version=$Version `
        -o $rawDir
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    # Place executable Mach-O binary & native libs strictly inside Contents/MacOS/ (no data/ subfolder in MacOS/)
    Get-ChildItem $rawDir -File | Where-Object { $_.Extension -ne '.pdb' } | ForEach-Object {
        Copy-Item $_.FullName (Join-Path $macOsDir $_.Name) -Force
    }
    $rawDataDir = Join-Path $rawDir 'data'
    if (Test-Path $rawDataDir) {
        Copy-Item $rawDataDir (Join-Path $resDir 'data') -Recurse -Force
    }
    Remove-Item -Recurse -Force $rawDir

    [System.IO.File]::WriteAllText((Join-Path $contentsDir 'Info.plist'), $plistContent, [System.Text.UTF8Encoding]::new($false))
    Write-IcnsFromPng -PngPath $iconPng -IcnsPath (Join-Path $resDir 'AppIcon.icns')
    Copy-Item (Join-Path $repoRoot 'LICENSE') (Join-Path $stageDir 'LICENSE') -Force

    $macNotes = @"
ShinryoFM27-Origin v$Version (macOS $rid)
=========================================
100% Clean-Room MIT Build for MacBook (Apple Silicon & Intel).

- Local Vault: ~/Library/Application Support/ShinryoFM27-Origin/
- If macOS shows "unidentified developer" on first launch (unsigned/ad-hoc build),
  run once in Terminal:
    xattr -cr /Applications/ShinryoFM27-Origin.app
- Includes Sandbox Demo (20 clubs) out of the box.
- Live RAM attachment works with desktop macOS Steam builds when task permissions allow;
  Apple Arcade Touch enforces macOS App Sandbox + Hardened Runtime.
"@
    [System.IO.File]::WriteAllText((Join-Path $stageDir 'READ-ME-MAC.txt'), $macNotes, [System.Text.UTF8Encoding]::new($false))

    $binPath = Join-Path $macOsDir 'ShinryoFM27-Origin'
    $hash = (Get-FileHash $binPath -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText((Join-Path $stageDir 'SHA256SUMS.txt'), "$hash  ShinryoFM27-Origin.app/Contents/MacOS/ShinryoFM27-Origin`n", [System.Text.UTF8Encoding]::new($false))

    $zipPath = Join-Path $repoRoot "dist\ShinryoFM27-Origin-v$Version-$rid.zip"
    New-MacZipWithUnixPermissions -SourceRoot $stageDir -ZipPath $zipPath -ExecutableRelativePath "ShinryoFM27-Origin.app/Contents/MacOS/ShinryoFM27-Origin"

    $releaseDir = Join-Path $repoRoot "dist\release-v$Version"
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null
    $friendlyName = if ($rid -eq 'osx-arm64') {
        "ShinryoFM27-Origin-v$Version-MacBook-AppleSilicon-M1-M2-M3-M4.zip"
    } elseif ($rid -eq 'osx-x64') {
        "ShinryoFM27-Origin-v$Version-MacBook-Intel-OldMac.zip"
    } else {
        "ShinryoFM27-Origin-v$Version-$rid.zip"
    }
    $friendlyMacZip = Join-Path $releaseDir $friendlyName
    Copy-Item $zipPath $friendlyMacZip -Force

    Write-Output "Published macOS ($rid) bundle: $appBundle"
    Write-Output "Packaged macOS ($rid) zip:    $zipPath"
    Write-Output "Release macOS ($rid) zip:     $friendlyMacZip"
    Write-Output ("SHA256SUMS ($rid): $hash")
}
