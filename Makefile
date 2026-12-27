export DEVELOPER_DIR ?= /Applications/Xcode.app/Contents/Developer
XCODE = xcodebuild -project AppHiLite.xcodeproj -scheme AppHiLite -destination 'platform=macOS,arch=$(shell uname -m)' -derivedDataPath build
APP = build/Build/Products/Release/AppHiLite.app

.PHONY: all run test
all:
	$(XCODE) -configuration Release build
	@codesign -dr - "$(APP)" 2>&1 | grep -q '^designated => .*anchor apple' || { echo "Expected an Apple-signed identity. Refusing to replace AppHiLite with an ad hoc build."; exit 1; }
	ditto "$(APP)" AppHiLite.app
	codesign --verify --strict AppHiLite.app

run: all
	open AppHiLite.app

test:
	$(XCODE) -configuration Debug test
