#!/bin/bash
set -euo pipefail
mkdir -p out
work=$(mktemp -d)
app="$work/image/Codex Pulse.app"
bin="$app/Contents/MacOS/CodexPulse"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$work/Pulse.iconset"
cp mac/Info.plist "$app/Contents/"
cp LICENSE "$app/Contents/Resources/"
for size in 16 32 128 256 512; do
  for scale in 1 2; do
    suffix=""
    if [[ $scale == 2 ]]; then suffix="@2x"; fi
    sips -s format png -z $((size*scale)) $((size*scale)) pulse.ico --out "$work/Pulse.iconset/icon_${size}x${size}${suffix}.png" >/dev/null
  done
done
iconutil -c icns "$work/Pulse.iconset" -o "$app/Contents/Resources/Pulse.icns"
for arch in arm64 x86_64; do
  xcrun swiftc -O -swift-version 5 -target "$arch-apple-macos13.0" mac/*.swift -o "$work/$arch"
done
lipo -create "$work/arm64" "$work/x86_64" -output "$bin"
lipo "$bin" -verify_arch arm64 x86_64
codesign --force --sign - "$app"
codesign --verify --strict "$app"
"$bin" --check
CODEX_HOME="$work/test-home" "$bin" --test-panel
ln -s /Applications "$work/image/Applications"
dmg=out/CodexPulse-macOS-Universal.dmg
hdiutil create -ov -volname "Codex Pulse" -srcfolder "$work/image" -format UDZO "$dmg"
hdiutil verify "$dmg"
hdiutil attach -readonly -nobrowse -mountpoint "$work/mount" "$dmg"
"$work/mount/Codex Pulse.app/Contents/MacOS/CodexPulse" --check
hdiutil detach "$work/mount"
