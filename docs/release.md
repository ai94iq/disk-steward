# Release checklist

1. Move CHANGELOG `Unreleased` entries under the new version heading with today's date.
2. Bump `Version` in `Directory.Build.props` (MAJOR.MINOR.PATCH, always higher than the last shipped MSI).
3. Run `package.bat`.
4. Sign `DiskSteward.exe`, then rebuild and sign the MSI. Signing needs a code-signing
   certificate in the current user's store and `signtool.exe` from the Windows SDK; neither
   ships with the app or the repo. Without them the CI MSI is unsigned, which is what every
   release so far, up to v1.0.1, shipped. With a certificate:

   ```
   signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /a artifacts\publish\win-x64\DiskSteward.exe
   dotnet build installer\DiskSteward.Installer.wixproj -c Release -o artifacts\installer -v q
   signtool sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /a artifacts\installer\en-US\DiskSteward-Setup-X.Y.Z.msi
   ```

   The exe is signed before the MSI is packaged, so the MSI carries the signed exe; the MSI is
   then signed itself.
5. Test on a Windows 10 22H2 VM and on Windows 11, as a standard user: fresh install, upgrade from the previous MSI, launch, uninstall (user data must remain), downgrade blocked. Then run the removal guard check on a scratch volume, in an elevated shell: `pwsh tools/verify-recycle-bin.ps1` must print PASS.
6. Commit: `repo: build: release vX.Y.Z` with the changelog summary in the body.
7. Tag: `git tag -a vX.Y.Z -m "vX.Y.Z"`.
8. Push the tag: CI (`.github/workflows/ci.yml`) runs the tests, builds the MSI and attaches
   it to a GitHub release with a `.msi.sha256` file next to it. That MSI is unsigned; replace
   it with the signed one from step 4, and replace the `.sha256` file with the signed MSI's
   hash (`Get-FileHash <msi> -Algorithm SHA256`).

CI actions are pinned to full commit SHAs, with the release in a comment. To update one, look
up the commit of its latest release (`gh api repos/<owner>/<action>/releases/latest`) and
replace both. Repository settings that the workflow file cannot set: a tag ruleset that limits
who may create `v*` tags, and branch protection on `main`.
