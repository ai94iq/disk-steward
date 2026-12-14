# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/). Versions follow [SemVer](https://semver.org/).

## [1.0.2] - 2026-12-14

### Added
- tools/test-direct.ps1 runs the three test suites directly for shells where dotnet test cannot
  complete the MTP handshake, and reports each suite plus the totals (275 tests at this version).
- tools/verify-recycle-bin.ps1 checks the removal guard against Windows on a scratch VHD: a usable
  volume is offered, a volume set to delete permanently is refused, and the key and VHD are removed.
- docs/testing.md records the normal test route, the direct route and the live guard check.

### Changed
- The release checklist ends the VM step with the live guard check, and the README links the testing
  page.

## [1.0.1] - 2026-12-13

### Fixed
- A volume whose Recycle Bin is set to delete permanently (NukeOnDelete) was still offered removal:
  the setting was read under the device path instead of the volume's brace GUID, so it never matched.
  A live test on a scratch VHD found it and now proves the refusal, and the key name is pinned by a
  test.

## [1.0.0] - 2026-12-13

### Stable
- First stable release. Seven pages (Monitor, Clean, Apps, Analyze, Optimize, Purge, Installers) plus
  Settings, English and Arabic, the Recycle Bin guard on every removal path, and 274 tests.
- Removal, path and link handling, protected folders, Store apps, the monitor readings and the
  maintenance steps were checked against Microsoft's own documentation. The fixes from that audit
  shipped in 0.2.1; the remaining checks live in the test suite.

## [0.2.1] - 2026-12-13

### Fixed
- A fixed drive whose Recycle Bin is switched off for the drive, or disabled by the
  NoRecycleFiles policy, is refused before any removal instead of deleting for good while the app
  says Recycled. The check asks the shell and the policy once per volume.
- An uninstall command that uses %variables% is expanded before it runs, so a per-user entry
  such as %ProgramFiles%\App\uninst.exe starts instead of doing nothing.
- Apps lists every removable package, not only Store-signed ones, and marks a sideloaded MSIX as
  a package. The date column says "Updated" for packages, because a Store update resets it.
- The Explorer restart reports failure when the shell did not come back, instead of success.
- Downloads and Desktop come from the shell known-folder API, so a Downloads folder moved to
  another drive is protected.
- A path over the shell's 259 character limit, or a \\?\ device path, is refused with a
  reason before the Recycle Bin call instead of an opaque hex code.
- Leftover, installer and purge scans check the drive is local before they stat a path, so a
  registry install folder or a picked root on a share is never opened over SMB.
- A battery reporting the documented unknown flag (255) is left out of Monitor.

### Changed
- Recycle calls are serialized: the shell does not document SHFileOperation as safe to enter
  twice at once, and Clean and Analyze can both recycle.

## [0.2.0] - 2026-12-13

### Added
- Optimize page: flush the DNS cache, or restart Explorer to clear stale shell icons and locked
  shell files. Both need no admin and neither deletes anything.
- Purge page: pick a folder of projects, and their build output (node_modules, bin, obj, target,
  dist and similar) is listed unticked and recycled on request.
- Installers page: installer files left in Downloads and on the Desktop, with age and size.
- Settings page: theme, accent colour, language and Arabic-Indic digits, saved as each one changes.
  Theme and accent apply at once; a language change asks for a restart.
- Apps lists Store packages beside registry apps. Removing one opens Windows Settings, where
  Windows removes it, instead of running anything itself.
- AI chat items are copied to `%LOCALAPPDATA%\DiskSteward\recovery` before they are recycled, so
  a chat can be read again after it left the Recycle Bin.
- Monitor shows the health score as a ring around the number.

### Changed
- Monitor reads bolder: the CPU, memory and health numbers are larger and
  take their load color (calm, caution, heavy) instead of plain text. Numbers
  across every page use tabular figures so columns line up as they update.
- Removed the Monitor "Live" badge.

### Security
- Apps reads an installed app's icon, and the leftover search probes a
  candidate folder, only when no part of the path is a junction or symlink,
  so a link planted in a shared-writable folder cannot redirect the probe to
  a network share.
- `SafeRemover` holds the folders above every path while it checks and
  recycles them, and checks each path again before its own attempt after a
  failed batch, so a folder swapped for a junction mid-removal cannot redirect
  it. A ticked item that is itself a junction or symlink is moved as a link,
  not opened to resolve it, so it cannot be followed to a network share.
- `C:\Users\Public` and every other profile folder on the machine are
  protected themselves, like your own profile; their contents stay removable.
- Device-namespace paths with no drive after the prefix (`\\?\GLOBALROOT\...`,
  `\\?\Volume{...}\...`) are refused instead of passing the lexical check.
- Apps only reads install folders and icons from plain local drive paths, so
  a registry entry pointing at a network share is never opened.
- The uninstall confirmation names the program that will run, and MSI
  entries run `msiexec.exe` from the System32 folder by full path.
- Clean skips a cache folder that sits under a junction or symlink below its
  base folder (such as `%LOCALAPPDATA%`), and a rule aimed at a protected
  folder lists nothing.

### Fixed
- An unquoted uninstall command with `.exe` inside a folder name (such as
  `v2.exe.d`) no longer splits at that folder.
- A cache item that vanishes while Clean scans is skipped instead of failing
  the whole location.
- Age-limited Clean locations (Temp, Cursor workspaces) keep a folder when
  anything inside it was written recently, not only its direct children.
- An unknown language name in `settings.json` falls back to the system
  language instead of stopping the app at launch.
- A database file that cannot be opened is no longer left locked by the
  failed connection.
- Keep awake goes back to Off on the Monitor page when a timed request runs
  out.
- A recycle Windows reports as done but that left an item on disk now
  reports that item as failed instead of recycled.

## [0.1.0] - 2026-10-16

### Added
- Monitor page: health line, CPU, memory and network with one-minute charts,
  drive capacity, top processes grouped by name, and Keep awake.
- Clean page: 76 cache locations in six groups (system, browsers, apps,
  graphics drivers, developer tools, AI tools), each marked safe to remove or
  worth a review.
- Apps page: installed apps with icons, sort by name, size or install date,
  search, uninstall through the app's own uninstaller, then unticked leftovers.
- Analyze page: drive and folder tree with used space against capacity and
  locked rows that say why they cannot be removed.
- Every removal goes to the Recycle Bin through `SafeRemover`, which resolves
  links and refuses protected paths and drives without a Recycle Bin.
- English and Arabic, light and dark themes, MSI installer.
