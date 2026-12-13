# Disk Steward

A native Windows app that frees disk space and shows what the machine is doing:
cache cleanup, app uninstall with leftover cleanup, a disk usage tree and a
live system monitor. Built with WPF and WPF-UI (Fluent) on .NET 10, in English
and Arabic. Runs as the normal user, no elevation.

![The Monitor page](docs/images/monitor.png)

## Contents

- [Requirements](#requirements)
- [Build and run](#build-and-run)
- [Features](#features)
- [Safety](#safety)
- [License](#license)
- [Docs](#docs)

## Requirements

- Windows 10 22H2 or Windows 11, x64.
- The .NET 10 SDK version pinned in `global.json`.

## Build and run

| Script | Purpose |
|---|---|
| `run.bat` | Run the app in Debug |
| `build.bat` | Publish `DiskSteward.exe` to `artifacts\publish\win-x64` |
| `test.bat` | Run all tests (the pre-commit hook runs them too) |
| `package.bat` | Test, build and create the MSI in `artifacts\installer` |

Pass `--no-pause` to skip the final key press.

## Features

- **Monitor** (start page): a health line, CPU, memory and network with
  one-minute charts, drive capacity and the top processes grouped by name,
  sampled every 2 seconds while the page is open. Keep awake holds off sleep
  for a set time or until turned off.
- **Clean:** scans on open. 76 cache locations in six groups: system, browsers,
  apps, graphics drivers, developer tools and AI tools (old Claude Code chats,
  Codex sessions, Cursor caches; Claude Code memory is never offered). Each
  item is marked safe to remove or worth a review first.
- **Apps:** installed apps with icons, sorted by name, size or install date,
  with search. Uninstall runs the app's own uninstaller, waits until Windows no
  longer lists it, then offers its leftover folders, unticked. Store apps are
  not listed.
- **Analyze:** a tree of drives and folders with used space against capacity.
  Folders list at once and measure in the background. Locked rows show why
  they cannot be removed.
- **Optimize:** two non-admin steps: flush the DNS cache, or restart Explorer
  to let go of stale icons and locked shell files. Nothing is deleted.
- **Purge:** pick a folder of projects and their build output (node_modules,
  bin, obj, target, dist and similar) is listed, unticked, for the Recycle Bin.
- **Installers:** installer files left in Downloads and on the Desktop, with
  their age and size, unticked.
- **Settings:** theme, accent colour, language and Arabic-Indic digits. Theme
  and accent apply at once; a language change asks for a restart.

| Clean | Apps | Analyze |
|---|---|---|
| ![Clean](docs/images/clean.png) | ![Apps](docs/images/apps.png) | ![Analyze](docs/images/analyze.png) |

## Safety

Nothing is removed without ticking it and confirming. Every removal goes through
`SafeRemover`, which asks Windows to move the item to the Recycle Bin,
resolves junctions and links to the real path, and re-checks `ProtectedPaths`
(Windows, Program Files, ProgramData, drive roots, the profile and its known
folders, system files such as the page file). A drive without a usable Recycle
Bin (not fixed local storage, or switched off for the drive, or disabled by
policy) is refused rather than deleted from, and an item larger than the bin
prompts before Windows destroys it. AI chat logs are copied to a recovery
folder first. Store apps are handed to Windows Settings to remove, never
removed by the app.

## License

[MIT](LICENSE).

## Docs

- [docs/architecture.md](docs/architecture.md) - projects and dependencies.
- [docs/localization.md](docs/localization.md) - Arabic and English strings.
- [docs/release.md](docs/release.md) - release checklist.
- [docs/testing.md](docs/testing.md) - the test routes and live checks.
- [docs/database.md](docs/database.md), [docs/known-issues.md](docs/known-issues.md),
  [docs/decisions/](docs/decisions/).
