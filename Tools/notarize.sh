#!/bin/bash
# Use a validated notarytool Keychain profile. Never put credentials in the repo.
set -euo pipefail
cd "$(dirname "$0")/.."
export DEVELOPER_DIR="${DEVELOPER_DIR:-/Applications/Xcode.app/Contents/Developer}"
profile="${NOTARY_PROFILE:-AppHiLite-notary}"
dmg="${1:?Pass the path to the signed DMG}"
codesign --verify --verbose=2 "$dmg"
xcrun notarytool submit "$dmg" --keychain-profile "$profile" --wait --output-format plist > "$dmg.notary.plist"
plutil -p "$dmg.notary.plist"
[[ "$(plutil -extract status raw "$dmg.notary.plist")" == Accepted ]]
xcrun stapler staple "$dmg"
xcrun stapler validate "$dmg"
codesign --verify --verbose=2 "$dmg"
spctl --assess --type open --context context:primary-signature -vv "$dmg"
cd "$(dirname "$dmg")"
shasum -a 256 "$(basename "$dmg")" > "$(basename "$dmg").sha256"
