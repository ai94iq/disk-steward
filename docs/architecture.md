# Architecture

## Projects and dependencies

App uses Core and Data; Data uses Core; Core uses neither.

- **DiskSteward.Core** (net10.0): models, interfaces, scanners, safety rules, text helpers. Never WPF or SQL.
- **DiskSteward.Data** (net10.0): SQLite with Dapper, migrations and backups. Never WPF.
- **DiskSteward.App** (net10.0-windows10.0.19041.0): views, view models, app services, startup, resources.

## Startup flow

Settings, culture, logging, single instance, host, backup and migrate, main window. Each page loads its data when it is first opened and keeps it while the app runs.

## Data flow

A page ViewModel asks a Core service for data on a background thread and shows it. Nothing is written back except what the user picked. The SQLite file holds the schema version and the daily backup source, so no page waits on the database.

## Loading states

Every page ViewModel derives from `PageViewModel` (Idle, Loading, Loaded, Empty, Error) and shows `LoadStateOverlay`. Settings and Optimize have no load.

## Removal path

Clean, Apps leftovers, Analyze, Purge and Installers all end in `SafeRemover`, which resolves links, re-checks `ProtectedPaths` at the moment of removal, and refuses a drive whose bin is missing, switched off for the drive or disabled by policy (checked with SHQueryRecycleBin and the NoRecycleFiles and NukeOnDelete policies). AI chat items are copied to `%LOCALAPPDATA%\DiskSteward\recovery` before they leave. Store apps are removed in Windows Settings, never by the app, and Optimize deletes nothing.

## Feature map

| Feature | Folder | Notes |
|---|---|---|
| Monitor | Core/Monitor, App/Features/Monitor | sample every 2 seconds while the page is open; ring for health |
| Clean | Core/Clean, App/Features/Clean | 76 cache rules in six groups, unticked, Recycle Bin |
| Apps | Core/Apps, App/Features/Apps | registry and Store apps, vendor uninstaller, then leftovers |
| Analyze | Core/Analyze, App/Features/Analyze | drive tree, background measuring, locked rows |
| Optimize | Core/Optimize, App/Features/Optimize | DNS flush and Explorer restart, no admin |
| Purge | Core/Purge, App/Features/Purge | build output under one picked folder |
| Installers | Core/Leftovers, App/Features/Installers | installer files in Downloads and on the Desktop |
| Settings | App/Features/Settings | theme, accent, language, Arabic-Indic digits |
| Safety | Core/Safety | SafeRemover, ProtectedPaths, link resolution, folder pins |
