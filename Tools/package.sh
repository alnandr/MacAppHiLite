#!/bin/bash
# Build the universal beta separately from the local development app.
set -euo pipefail
cd "$(dirname "$0")/.."
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"
identity="${SIGNING_IDENTITY:?Set SIGNING_IDENTITY to a Developer ID Application certificate}"
dmgbuild="${DMGBUILD:-build/dmg-tools/bin/dmgbuild}"
if [[ ! -x "$dmgbuild" ]]; then
    echo "Install dmgbuild as described in README.md" >&2
    exit 1
fi

xcodebuild -project AppHiLite.xcodeproj -scheme AppHiLite -configuration Release \
    -destination 'generic/platform=macOS' -derivedDataPath build/distribution \
    'ARCHS=arm64 x86_64' ONLY_ACTIVE_ARCH=NO CODE_SIGNING_ALLOWED=NO \
    PRODUCT_BUNDLE_IDENTIFIER=com.davepl.MacAppHiLite build

mkdir -p build/releases
stage="$(mktemp -d "$PWD/build/releases/staging.XXXXXX")"
app="$stage/AppHiLite.app"
ditto build/distribution/Build/Products/Release/AppHiLite.app "$app"
version="$(plutil -extract CFBundleShortVersionString raw "$app/Contents/Info.plist")"
file="MacAppHiLite-$version-beta.dmg"
lipo "$app/Contents/MacOS/AppHiLite" -verify_arch arm64 x86_64
cmp license.md "$app/Contents/Resources/license.md"
codesign --force --sign "$identity" --options runtime --timestamp "$app"
codesign --verify --strict --verbose=2 "$app"
codesign -dv --verbose=2 "$app" 2>&1 | grep '^Authority=Developer ID Application:'
xcrun swift Tools/Installer.swift "$stage" "$version"
"$dmgbuild" -s Tools/dmg-settings.py -D "stage=$stage" "AppHiLite Beta $version" "$stage/$file"
codesign --force --sign "$identity" --identifier com.davepl.MacAppHiLite.dmg --timestamp "$stage/$file"
codesign --verify --verbose=2 "$stage/$file"
hdiutil verify "$stage/$file"
# Inspect the actual packaged copy, including metadata applied by Finder tooling.
mount_dir="$(mktemp -d /private/tmp/AppHiLite.XXXXXX)"
hdiutil attach -readonly -nobrowse -mountpoint "$mount_dir" "$stage/$file"
trap 'hdiutil detach "$mount_dir"' EXIT
test "$(readlink "$mount_dir/Applications")" = /Applications
codesign --verify --strict --deep "$mount_dir/AppHiLite.app"
cmp license.md "$mount_dir/AppHiLite.app/Contents/Resources/license.md"
hdiutil detach "$mount_dir"
trap - EXIT
rmdir "$mount_dir"
mv "$stage/$file" "build/releases/$file"
echo "Signed image ready for notarization at build/releases/$file"
