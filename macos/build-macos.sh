#!/bin/bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUTPUT="$ROOT/dist-macos"
APP="$OUTPUT/Stefanie.app"
CONTENTS="$APP/Contents"
MACOS="$CONTENTS/MacOS"
RESOURCES="$CONTENTS/Resources"
BUILD="$OUTPUT/build"

rm -rf "$OUTPUT"
mkdir -p "$MACOS" "$RESOURCES" "$BUILD"

python3 "$ROOT/macos/extract_lyrics.py" \
  "$ROOT/KeyboardPet.cs" \
  "$RESOURCES/lyrics.json"

cp "$ROOT/assets/pet-spritesheet.png" "$RESOURCES/pet-spritesheet.png"
cp "$ROOT/macos/Info.plist" "$CONTENTS/Info.plist"
printf 'APPL????' > "$CONTENTS/PkgInfo"

SDK="$(xcrun --sdk macosx --show-sdk-path)"
COMMON=(
  -parse-as-library
  -O
  -sdk "$SDK"
  -framework AppKit
  -framework AVFoundation
  -framework ImageIO
  "$ROOT/macos/StefanieMac.swift"
)

xcrun swiftc "${COMMON[@]}" \
  -target arm64-apple-macos12.0 \
  -o "$BUILD/Stefanie-arm64"
xcrun swiftc "${COMMON[@]}" \
  -target x86_64-apple-macos12.0 \
  -o "$BUILD/Stefanie-x86_64"
lipo -create \
  "$BUILD/Stefanie-arm64" \
  "$BUILD/Stefanie-x86_64" \
  -output "$MACOS/Stefanie"
chmod +x "$MACOS/Stefanie"

ICON_SOURCE="$ROOT/assets/stefanie-icon-preview.png"
ICONSET="$BUILD/Stefanie.iconset"
mkdir -p "$ICONSET"
sips -z 16 16 "$ICON_SOURCE" --out "$ICONSET/icon_16x16.png" >/dev/null
sips -z 32 32 "$ICON_SOURCE" --out "$ICONSET/icon_16x16@2x.png" >/dev/null
sips -z 32 32 "$ICON_SOURCE" --out "$ICONSET/icon_32x32.png" >/dev/null
sips -z 64 64 "$ICON_SOURCE" --out "$ICONSET/icon_32x32@2x.png" >/dev/null
sips -z 128 128 "$ICON_SOURCE" --out "$ICONSET/icon_128x128.png" >/dev/null
sips -z 256 256 "$ICON_SOURCE" --out "$ICONSET/icon_128x128@2x.png" >/dev/null
sips -z 256 256 "$ICON_SOURCE" --out "$ICONSET/icon_256x256.png" >/dev/null
sips -z 512 512 "$ICON_SOURCE" --out "$ICONSET/icon_256x256@2x.png" >/dev/null
sips -z 512 512 "$ICON_SOURCE" --out "$ICONSET/icon_512x512.png" >/dev/null
sips -z 1024 1024 "$ICON_SOURCE" --out "$ICONSET/icon_512x512@2x.png" >/dev/null
iconutil -c icns "$ICONSET" -o "$RESOURCES/Stefanie.icns"

plutil -lint "$CONTENTS/Info.plist"
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"

STAGING="$BUILD/dmg"
mkdir -p "$STAGING"
cp -R "$APP" "$STAGING/Stefanie.app"
ln -s /Applications "$STAGING/Applications"
hdiutil create \
  -volname "Stefanie" \
  -srcfolder "$STAGING" \
  -ov \
  -format UDZO \
  "$OUTPUT/Stefanie-macOS.dmg"

ditto -c -k --sequesterRsrc --keepParent \
  "$APP" \
  "$OUTPUT/Stefanie-macOS.zip"

file "$MACOS/Stefanie"
shasum -a 256 \
  "$OUTPUT/Stefanie-macOS.dmg" \
  "$OUTPUT/Stefanie-macOS.zip"
