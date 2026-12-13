# Runs the three xUnit executables directly instead of through dotnet test, which fails with an
# MTP handshake (exit 5) in constrained automation shells. Builds first, then reports each
# suite and the totals. Exit code 1 when a suite fails or its executable is missing.
# Run exactly: pwsh tools/test-direct.ps1
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
dotnet build (Join-Path $repo 'DiskSteward.slnx') -c Release -m:1 -nodeReuse:false -v:q | Out-Null
$suites = @(
    @{ Name = 'Core'; Exe = 'tests\DiskSteward.Core.Tests\bin\Release\net10.0\DiskSteward.Core.Tests.exe' },
    @{ Name = 'Data'; Exe = 'tests\DiskSteward.Data.Tests\bin\Release\net10.0\DiskSteward.Data.Tests.exe' },
    @{ Name = 'App';  Exe = 'tests\DiskSteward.App.Tests\bin\Release\net10.0-windows10.0.19041.0\DiskSteward.App.Tests.exe' }
)
$total = 0
$failed = 0
$failedSuites = 0
foreach ($suite in $suites) {
    $exe = Join-Path $repo $suite.Exe
    if (-not (Test-Path $exe)) { "$($suite.Name): executable missing at $exe"; $failedSuites++; continue }
    $lines = & $exe 2>&1 | ForEach-Object { "$_" }
    $lineTotal = ($lines | Where-Object { $_ -match '^\s*total:\s*(\d+)' } | Select-Object -Last 1)
    $lineFailed = ($lines | Where-Object { $_ -match '^\s*failed:\s*(\d+)' } | Select-Object -Last 1)
    $suiteTotal = if ($lineTotal) { [int]($lineTotal -replace '^\s*total:\s*', '') } else { 0 }
    $suiteFailed = if ($lineFailed) { [int]($lineFailed -replace '^\s*failed:\s*', '') } else { 0 }
    $total += $suiteTotal
    $failed += $suiteFailed
    "$($suite.Name): $suiteTotal tests, $suiteFailed failed"
    if ($suiteFailed -gt 0 -or $suiteTotal -eq 0) { $failedSuites++ }
}
"total: $total tests, $failed failed"
if ($failed -gt 0 -or $failedSuites -gt 0) { exit 1 }
