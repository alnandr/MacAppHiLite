# Packaging a macOS beta

The publisher needs a Developer ID Application certificate and a validated Apple notarytool profile for the same team. Keep keys, account details and credentials outside the repository. Use a Mac with Xcode and Python 3 installed.

1. Update the version and build number in `project.yml`, regenerate with `xcodegen generate` and run `make test`.
2. Prepare the disk image tooling once.

   ```sh
   python3 -m venv build/dmg-tools
   build/dmg-tools/bin/python -m pip install dmgbuild==2.0.0
   ```

3. Set `SIGNING_IDENTITY` to the Developer ID Application identity in your keychain. Run `Tools/package.sh`. It builds a separate universal app, checks the license and architectures, signs the app and packages it in a signed DMG under `build/releases/`.
4. Run `Tools/notarize.sh build/releases/MacAppHiLite-0.9-beta.dmg`, substituting the actual version. The script uses the `AppHiLite-notary` profile by default. Set `NOTARY_PROFILE` to use a different profile. It waits for acceptance, staples and validates the ticket, checks Gatekeeper, and generates a SHA-256 checksum of the final image.
5. Mount the image read-only and verify the copied app, Applications link, license, version, and signing identity. Check the app on a Mac without a previous installation. Publish the DMG and matching checksum with a tag pointing to the tested commit. Keep the notary response and staging files private.
