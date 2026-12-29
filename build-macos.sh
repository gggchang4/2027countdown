#!/usr/bin/env bash
# Build both native architectures with the macOS SDK in the active Xcode installation.
set -euo pipefail
cd "$(dirname "$0")"
src=editions/claude
out=dist/claude-macos
app="$out/2027 Countdown.app"
resources="$app/Contents/Resources"
exe="$app/Contents/MacOS/Countdown2027"
temp=$(mktemp -d "${TMPDIR:-/tmp}/countdown.XXXXXXXX")
trap 'rm -rf "$temp"' EXIT
mkdir -p "$resources" "$app/Contents/MacOS"
cp "$src/macos/Info.plist" "$app/Contents/Info.plist"
cp "$src/assets/"{dial.icns,Clawd.png,Clawd.txt} "$resources/"
plutil -lint "$app/Contents/Info.plist"
sdk=$(xcrun --sdk macosx --show-sdk-path)
for arch in arm64 x86_64; do
    xcrun --sdk macosx swiftc -parse-as-library -swift-version 5 -O -sdk "$sdk" -target "$arch-apple-macos12.0" \
        -module-name Countdown2027 -framework AppKit shared/macos/*.swift "$src"/macos/*.swift \
        -o "$temp/$arch"
done
xcrun lipo -create "$temp/arm64" "$temp/x86_64" -output "$exe"
xcrun lipo "$exe" -verify_arch arm64 x86_64
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --verbose=2 "$app"
ditto -c -k --keepParent --norsrc "$app" "$out/Countdown2027-macOS-universal.zip"
echo "Built $app"
for option in "$@"; do
    case "$option" in
        --test) TZ=UTC "$exe" --self-test "$out/preview" ;;
        --run) open "$app" ;;
        *) echo "Usage: bash build-macos.sh [--test] [--run]" >&2; exit 2 ;;
    esac
done
