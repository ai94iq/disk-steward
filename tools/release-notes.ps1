# Writes the body for one GitHub release: the CHANGELOG section for the version, then how to
# install it. Run exactly: pwsh tools/release-notes.ps1 -Version v1.2.3 [-Changelog <file>]
# [-OutFile artifacts/release-notes.md]
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$Changelog = "CHANGELOG.md",
    [string]$OutFile = "artifacts/release-notes.md"
)
$ErrorActionPreference = "Stop"
$tag = $Version -replace '^v', ''
$content = Get-Content $Changelog -Raw
$pattern = "(?ms)^## \[$([regex]::Escape($tag))\][^\r\n]*\r?\n(.*?)(?=^## \[|\z)"
if ($content -notmatch $pattern) { throw "CHANGELOG.md has no section for $tag" }
$section = $Matches[0].TrimEnd()
$msi = "DiskSteward-Setup-$tag.msi"
$body = @"
$section

### Install

Download $msi below, or build from source with the .NET SDK named in global.json
(build.bat publishes, package.bat builds the MSI). The MSI is unsigned, so Windows
SmartScreen may warn; the .sha256 file beside it holds its hash.
"@
New-Item -ItemType Directory -Force -Path (Split-Path $OutFile) | Out-Null
Set-Content -Path $OutFile -Value $body -Encoding utf8
"wrote $OutFile for $tag"
