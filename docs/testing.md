# Testing

## The normal route

`test.bat` builds the solution and runs the three xUnit v3 suites through `dotnet test` on
Microsoft.Testing.Platform. That is what the pre-commit hook and CI run.

## When `dotnet test` cannot run

Some constrained automation shells cannot complete the MTP handshake: `dotnet test` exits 5 with
"Zero tests ran" after a clean build, while the same test executables pass when started directly.
That is a property of the shell, not of the suite. Use:

```
pwsh tools/test-direct.ps1
```

It builds the solution and runs `DiskSteward.Core.Tests.exe`, `DiskSteward.Data.Tests.exe` and
`DiskSteward.App.Tests.exe`, prints each suite's totals and exits 1 on any failure.

## The removal guard, live

The Recycle Bin guard depends on Windows behavior that unit tests cannot fully stand in for. The
check mounts a scratch VHD, recycles a file on it, confirms the volume is offered, sets the
volume's `NukeOnDelete`, confirms the volume is now refused, then removes the key, detaches the
VHD and deletes it:

```
pwsh tools/verify-recycle-bin.ps1 -Letter Z
```

It needs an elevated shell and a Release build of Core, and it prints PASS or FAIL. Nothing outside
the scratch volume and its one registry key is touched.

## UI capture

A Debug build with `DISKSTEWARD_SANDBOX=<folder>`, `DISKSTEWARD_PAGE=<page>` and
`DISKSTEWARD_OFFSCREEN=1` renders pages against fake data; adding `DISKSTEWARD_SNAPSHOTS=<folder>`
writes a PNG every 300 ms. In a session without desktop composition the navigation rail can render
white even though the theme resources resolve correctly, so treat those captures as page-content
evidence only.
