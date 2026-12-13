# Live check of the removal guard on a scratch volume, end to end through DiskSteward.Core.
# Mounts a temporary VHD, recycles a file there, confirms the volume is offered, turns on the
# volume's NukeOnDelete, confirms it is refused, then removes the key, detaches the VHD and
# deletes it. Needs an elevated shell (the VHD mount) and a Release Core build.
# Run exactly: pwsh tools/verify-recycle-bin.ps1 [-Letter Z] [-SizeMB 300]
param([string]$Letter = 'Z', [int]$SizeMB = 300)
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this as administrator: it mounts a scratch VHD.'
}
$repo = Split-Path $PSScriptRoot -Parent
$core = Join-Path $repo 'src\DiskSteward.Core\bin\Release\net10.0\DiskSteward.Core.dll'
if (-not (Test-Path $core)) { throw "Build Core first: dotnet build src\DiskSteward.Core -c Release" }
$id = [guid]::NewGuid().ToString('N')
$vhd = Join-Path $env:TEMP "ds-verify-$id.vhdx"
$probeDir = Join-Path $env:TEMP "ds-verify-probe-$id"
$volumeKey = $null
$attached = $false
$failed = $false
try {
    New-Item -ItemType Directory -Force -Path $probeDir | Out-Null
    $csproj = @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0-windows10.0.19041.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include="DiskSteward.Core">
      <HintPath>$core</HintPath>
    </Reference>
  </ItemGroup>
</Project>
"@
    Set-Content -Path (Join-Path $probeDir 'probe.csproj') -Value $csproj -Encoding utf8
    $program = @"
using DiskSteward.Core.Safety;
var path = args[0];
if (args.Length > 1 && args[1] == "recycle")
{
    new WindowsRecycleBin().MoveToRecycleBin([path]);
    Console.WriteLine("recycled");
    return;
}
Console.WriteLine(new RecycleBinAvailability().IsAvailable(path) ? "available" : "unavailable");
"@
    Set-Content -Path (Join-Path $probeDir 'Program.cs') -Value $program -Encoding utf8
    dotnet build (Join-Path $probeDir 'probe.csproj') -c Release -m:1 -nodeReuse:false -v:q | Out-Null
    $probe = Join-Path $probeDir 'bin\Release\net10.0-windows10.0.19041.0\probe.exe'
    $dp = @"
create vdisk file="$vhd" maximum=$SizeMB type=expandable
select vdisk file="$vhd"
attach vdisk
create partition primary
format fs=ntfs quick label=DSVerify
assign letter=$Letter
exit
"@
    $dp | diskpart | Out-Null
    Start-Sleep -Seconds 2
    if (-not (Test-Path "${Letter}:\")) { throw 'the scratch volume did not mount' }
    $attached = $true
    $guid = (Get-Volume -DriveLetter $Letter).UniqueId
    $file = "${Letter}:\ds-verify.txt"
    Set-Content -Path $file -Value 'verify'
    & $probe recycle $file | Out-Null
    $before = (& $probe "${Letter}:\ds-verify2.txt").Trim()
    $brace = $guid.Substring($guid.IndexOf('{')).TrimEnd('\')
    $volumeKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\$brace"
    New-Item -Path $volumeKey -Force | Out-Null
    New-ItemProperty -Path $volumeKey -Name 'NukeOnDelete' -Value 1 -PropertyType DWord -Force | Out-Null
    $after = (& $probe "${Letter}:\ds-verify2.txt").Trim()
    "volume $guid with a bin: $before"
    "volume with NukeOnDelete=1: $after"
    if ($before -ne 'available') { $failed = $true; 'FAIL: a volume with a usable bin was not offered' }
    if ($after -ne 'unavailable') { $failed = $true; 'FAIL: a volume set to delete permanently was not refused' }
}
finally {
    if ($volumeKey -and (Test-Path $volumeKey)) { Remove-Item $volumeKey -Recurse -Force; "removed $volumeKey" }
    if ($attached) {
        $detach = @"
select vdisk file="$vhd"
detach vdisk
exit
"@
        $detach | diskpart | Out-Null
        'detached the scratch VHD'
    }
    Remove-Item $vhd -Force -ErrorAction SilentlyContinue
    Remove-Item $probeDir -Recurse -Force -ErrorAction SilentlyContinue
}
if ($failed) { exit 1 }
'PASS: the removal guard offers a usable volume and refuses a bin set to delete permanently'
