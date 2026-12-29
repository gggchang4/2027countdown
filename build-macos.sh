#!/usr/bin/env bash
# Build both native architectures with the macOS SDK in the active Xcode installation.
set -euo pipefail
cd "$(dirname "$0")"
usage() { echo "Usage: bash build-macos.sh [--edition claude|codex] [--test] [--run]" >&2; exit 2; }
edition=claude
test_app=0
run_app=0
while [[ $# -gt 0 ]]; do
    case "$1" in
        --edition) [[ $# -gt 1 ]] || usage; edition="$2"; shift ;;
        --test) test_app=1 ;;
        --run) run_app=1 ;;
        *) usage ;;
    esac
    shift
done
case "$edition" in
    claude) title='2027 Countdown'; binary=Countdown2027; package=Countdown2027 ;;
    codex) title='2027 Countdown Codex'; binary=Countdown2027Codex; package=Countdown2027-Codex ;;
    *) usage ;;
esac
src="editions/$edition"
out="dist/$edition-macos"
app="$out/$title.app"
resources="$app/Contents/Resources"
exe="$app/Contents/MacOS/$binary"
temp=$(mktemp -d "${TMPDIR:-/tmp}/countdown.XXXXXXXX")
trap 'rm -rf "$temp"' EXIT
mkdir -p "$resources" "$app/Contents/MacOS"
cp "$src/macos/Info.plist" "$app/Contents/Info.plist"
cp "$src/assets/dial.icns" "$src/assets/"*.png "$resources/"
if [[ "$edition" == claude ]]; then cp "$src/assets/Clawd.txt" "$resources/"; fi
plutil -lint "$app/Contents/Info.plist"
sdk=$(xcrun --sdk macosx --show-sdk-path)
for arch in arm64 x86_64; do
    xcrun --sdk macosx swiftc -parse-as-library -swift-version 5 -O -sdk "$sdk" -target "$arch-apple-macos12.0" \
        -module-name "$binary" -framework AppKit shared/macos/*.swift "$src"/macos/*.swift \
        -o "$temp/$arch"
done
xcrun lipo -create "$temp/arm64" "$temp/x86_64" -output "$exe"
xcrun lipo "$exe" -verify_arch arm64 x86_64
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --verbose=2 "$app"
ditto -c -k --keepParent --norsrc "$app" "$out/$package-macOS-universal.zip"
echo "Built $app"
if [[ "$test_app" == 1 ]]; then TZ=UTC "$exe" --self-test "$out/preview"; fi
if [[ "$run_app" == 1 ]]; then open "$app"; fi
