#!/usr/bin/env bash
set -euo pipefail

VERSION="3.11.0"
RID=""
SKIP_TESTS=0

for arg in "$@"; do
  case "$arg" in
    --skip-tests) SKIP_TESTS=1 ;;
    osx-arm64|osx-x64) RID="$arg" ;;
    *)
      if [[ "$arg" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
        VERSION="$arg"
      else
        echo "Unknown argument: $arg" >&2
        exit 1
      fi
      ;;
  esac
done

if [[ -z "$RID" ]]; then
  RID="$(uname -m | sed 's/arm64/osx-arm64/; s/x86_64/osx-x64/')"
fi

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"

dotnet restore "$REPO_ROOT/ShinryoOrigin.slnx"
if [[ "$SKIP_TESTS" -eq 0 ]]; then
  dotnet test "$REPO_ROOT/ShinryoOrigin.slnx" -c Release --no-restore
fi

STAGE_DIR="$REPO_ROOT/dist/ShinryoFM27-Origin-v${VERSION}-${RID}"
RAW_DIR="$STAGE_DIR/_raw"
APP_BUNDLE="$STAGE_DIR/ShinryoFM27-Origin.app"
CONTENTS_DIR="$APP_BUNDLE/Contents"
MACOS_DIR="$CONTENTS_DIR/MacOS"
RES_DIR="$CONTENTS_DIR/Resources"

rm -rf "$STAGE_DIR"
mkdir -p "$MACOS_DIR" "$RES_DIR"

dotnet publish "$REPO_ROOT/src/ShinryoOrigin.Desktop/ShinryoOrigin.Desktop.csproj" \
  -c Release \
  -r "$RID" \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none \
  -p:DebugSymbols=false \
  -p:Version="$VERSION" \
  -o "$RAW_DIR"

# Keep non-Mach-O data files out of Contents/MacOS/ so codesign passes cleanly
find "$RAW_DIR" -maxdepth 1 -type f ! -name '*.pdb' -exec cp -f {} "$MACOS_DIR/" \;
if [[ -d "$RAW_DIR/data" ]]; then
  cp -R "$RAW_DIR/data" "$RES_DIR/data"
fi
rm -rf "$RAW_DIR"
chmod +x "$MACOS_DIR/ShinryoFM27-Origin"

cp "$REPO_ROOT/src/ShinryoOrigin.Desktop/Assets/Info.plist" "$CONTENTS_DIR/Info.plist"
if command -v plutil >/dev/null 2>&1; then
  plutil -replace CFBundleShortVersionString -string "$VERSION" "$CONTENTS_DIR/Info.plist"
  plutil -replace CFBundleVersion -string "$VERSION" "$CONTENTS_DIR/Info.plist"
elif command -v perl >/dev/null 2>&1; then
  perl -0777 -i -pe "s|(<key>CFBundleShortVersionString</key>\\s*<string>)[^<]*(</string>)|\${1}${VERSION}\${2}|g; s|(<key>CFBundleVersion</key>\\s*<string>)[^<]*(</string>)|\${1}${VERSION}\${2}|g" "$CONTENTS_DIR/Info.plist"
fi

if command -v sips >/dev/null 2>&1 && command -v iconutil >/dev/null 2>&1; then
  ICONSET="$STAGE_DIR/AppIcon.iconset"
  mkdir -p "$ICONSET"
  SRC_PNG="$REPO_ROOT/src/ShinryoOrigin.Desktop/Assets/icon.png"
  sips -z 16 16     "$SRC_PNG" --out "$ICONSET/icon_16x16.png" >/dev/null
  sips -z 32 32     "$SRC_PNG" --out "$ICONSET/icon_16x16@2x.png" >/dev/null
  sips -z 32 32     "$SRC_PNG" --out "$ICONSET/icon_32x32.png" >/dev/null
  sips -z 64 64     "$SRC_PNG" --out "$ICONSET/icon_32x32@2x.png" >/dev/null
  sips -z 128 128   "$SRC_PNG" --out "$ICONSET/icon_128x128.png" >/dev/null
  sips -z 256 256   "$SRC_PNG" --out "$ICONSET/icon_128x128@2x.png" >/dev/null
  sips -z 256 256   "$SRC_PNG" --out "$ICONSET/icon_256x256.png" >/dev/null
  sips -z 512 512   "$SRC_PNG" --out "$ICONSET/icon_256x256@2x.png" >/dev/null
  iconutil -c icns "$ICONSET" -o "$RES_DIR/AppIcon.icns"
  rm -rf "$ICONSET"
fi

if command -v codesign >/dev/null 2>&1; then
  codesign --force --deep --sign - "$APP_BUNDLE"
fi

cp "$REPO_ROOT/LICENSE" "$STAGE_DIR/LICENSE"
cat > "$STAGE_DIR/READ-ME-MAC.txt" <<EOF
ShinryoFM27-Origin v${VERSION} (macOS ${RID})
=========================================
100% Clean-Room MIT Build for MacBook (Apple Silicon & Intel).

- Local Vault: ~/Library/Application Support/ShinryoFM27-Origin/
- If macOS shows "unidentified developer" on first launch (unsigned/ad-hoc build),
  run once in Terminal:
    xattr -cr /Applications/ShinryoFM27-Origin.app
- Includes Sandbox Demo (20 clubs) out of the box.
- Live RAM attachment works with desktop macOS Steam builds when task permissions allow;
  Apple Arcade Touch enforces macOS App Sandbox + Hardened Runtime.
EOF
(cd "$STAGE_DIR" && shasum -a 256 "ShinryoFM27-Origin.app/Contents/MacOS/ShinryoFM27-Origin" > SHA256SUMS.txt)

ZIP_PATH="$REPO_ROOT/dist/ShinryoFM27-Origin-v${VERSION}-${RID}.zip"
rm -f "$ZIP_PATH"
if command -v ditto >/dev/null 2>&1; then
  ditto -c -k --sequesterRsrc "$STAGE_DIR" "$ZIP_PATH"
elif command -v zip >/dev/null 2>&1; then
  (cd "$STAGE_DIR" && zip -r -y -q "$ZIP_PATH" .)
else
  echo "Neither ditto nor zip found to archive $STAGE_DIR" >&2
  exit 1
fi
RELEASE_DIR="$REPO_ROOT/dist/release-v${VERSION}"
mkdir -p "$RELEASE_DIR"
if [[ "$RID" == "osx-arm64" ]]; then
  FRIENDLY_ZIP="$RELEASE_DIR/ShinryoFM27-Origin-v${VERSION}-MacBook-AppleSilicon-M1-M2-M3-M4.zip"
elif [[ "$RID" == "osx-x64" ]]; then
  FRIENDLY_ZIP="$RELEASE_DIR/ShinryoFM27-Origin-v${VERSION}-MacBook-Intel-OldMac.zip"
else
  FRIENDLY_ZIP="$RELEASE_DIR/ShinryoFM27-Origin-v${VERSION}-${RID}.zip"
fi
cp "$ZIP_PATH" "$FRIENDLY_ZIP"
echo "Built macOS bundle: $APP_BUNDLE"
echo "Packaged macOS zip: $ZIP_PATH"
echo "Release macOS zip:  $FRIENDLY_ZIP"
