# <img src="assets/NSS-128x128.png" align="left" />Nefarius™ Legacinator

[![.NET](https://github.com/nefarius/Legacinator/actions/workflows/build.yml/badge.svg)](https://github.com/nefarius/Legacinator/actions/workflows/build.yml) [![GitHub All Releases](https://img.shields.io/github/downloads/nefarius/Legacinator/total)](https://somsubhra.github.io/github-release-stats/?username=nefarius&repository=Legacinator)

The one and only Legacinator.

## About

Ever wondered why that darn game controller just won't show up in games, Steam or your favourite emulator? Machine
crashes once you plug in a DualShock 3/4? Struggling with getting that lid off of your pickles jar? Well, I can't help
you with that, but for the game controller issues, read on!

The Legacinator is a .NET Framework 4.8 application that has one task: it scans your machine for traces of
known legacy (outdated, potentially faulty) device drivers (leftovers
from [ScpToolkit](https://github.com/nefarius/ScpToolkit), outdated [ViGEmBus](https://github.com/nefarius/ViGEmBus) copies
etc.) and provides a solution to the user.

## Features

- Detects and removes drivers from [ScpToolkit](https://github.com/nefarius/ScpToolkit) installations
- Detects and removes [HidGuardian](https://github.com/nefarius/HidGuardian)
- Detects and removes outdated versions of [ViGEmBus](https://github.com/nefarius/ViGEmBus)
- Detects outdated versions and links to the latest installer for [HidHide](https://github.com/nefarius/HidHide)
- Detects and removes major version 1 of [DsHidMini](https://github.com/nefarius/DsHidMini)
- Detects and removes major version 1 of [BthPS3](https://github.com/nefarius/BthPS3)
- Detects the [HP fork of ViGEmBus from 2018](https://github.com/nefarius/ViGEmBus/issues/99) and offers mitigation
  instructions
- Detects and fixes [outdated updater agent configuration](https://docs.nefarius.at/projects/ViGEm/End-of-Life/).
- Offers wiping the [HidHide](https://github.com/nefarius/HidHide) configuration parameters

## Environment

This tool was built for **Windows 10** or later. Anything lower might work but is not supported. It requires .NET Framework 4.8 and administrator privileges.

Automated builds produce the .NET Framework 4.8 executable and run the portable detection tests. Snapshot-backed
Windows 10 and Windows 11 checks are listed in
[docs/windows-compatibility-checklist.md](docs/windows-compatibility-checklist.md).

## Building and testing

Use the .NET 10 SDK selected by `global.json` and the .NET Framework 4.8 targeting pack on Windows.

```sh
dotnet restore Legacinator.sln
dotnet build Legacinator.sln -c Release --no-restore
dotnet test Legacinator.sln -c Release --no-build
```

Keep `bin/Release/Legacinator.exe` and its `.exe.config` together. For portable tests alone, run
`dotnet test tests/Legacinator.Core.Tests -c Release`. Restore checks direct and transitive dependencies
and fails on high or critical NuGet advisories.

## Signed releases

Set the Actions variable `SIGN_RELAY_SERVER` to the HTTPS relay URL and the Actions secret
`SIGN_RELAY_CI_TOKEN` to the relay CI token. Pull requests exercise SignRelay in dry-run mode
with dummy credentials. Pushes to master keep the unsigned CI artifact.

Push a stable tag such as `v1.12.4` on the intended release commit. After both test jobs pass,
the workflow checks the MinVer file version against the tag, signs the tested executable through
[SignRelay](https://github.com/nefarius/SignRelay) and verifies its Authenticode signature.
Review the generated notes and publish the draft manually. The draft keeps the direct
`Legacinator.exe` download and adds `Legacinator.zip` with the signed executable and its config.

## Unattended runs

Run from an elevated process with a writable working directory. Windows may prompt for elevation
otherwise. With no arguments Legacinator keeps its usual GUI and updater-launch behavior.

| Command | Behavior |
| --- | --- |
| `Legacinator.exe --silent` | Scan and log findings without applying fixes. |
| `Legacinator.exe --silent --repair-updaters` | Scan, repair ViGEmBus and HidHide updater configurations if needed, then rescan after repairs. |

Both commands skip the splash screen, dialogs, online release check, device refresh and automatic
parent-process updater mode. Findings and the exit code go to `Legacinator.log` in the working directory.
Corrupt configs are backed up beside the original before replacement with defaults. An incomplete
initial scan blocks repairs. Driver and package removal, BthPS3 updater deletion and HidHide list
changes remain interactive.

Legacinator is a Windows GUI executable. In PowerShell, wait for it to finish to get the exit code.

```powershell
$run = Start-Process .\Legacinator.exe -ArgumentList '--silent' -Wait -PassThru
$run.ExitCode
```

| Exit code | Meaning |
| --- | --- |
| 0 | No issues remain. Optional maintenance does not count as an issue. |
| 1 | Issues need attention. |
| 2 | Invalid arguments. No scan ran. |
| 3 | Scan incomplete, repair failed or a configuration still needs repair after the rescan. |

## Cleanup behavior

Driver removal targets packages bound to detected devices. Unused legacy packages have a separate, optional action.
Check `Legacinator.log` if a device is skipped or a package is retained. When a parent process name contains
`updater`, Legacinator skips the device refresh and release check and automatically applies queued updater
repairs, then exits without offering driver removal. When replacing a corrupt ViGEmBus updater configuration,
Legacinator saves the original alongside it with a unique `.bak` suffix. Launch Legacinator directly for interactive cleanup.

## Reviewing results

Use **Recheck** or **F5** to run another scan. Expand **Details** to inspect affected devices or configuration files.
Driver removal applies to matching components in that row. Review the confirmation before proceeding.

Populated HidHide lists appear under **Optional maintenance**. They do not count as issues.
Choose **Review** to copy paths or device IDs, select individual entries or clear the list. Rechecking preserves
expanded lists and clears selections. If a list changes outside Legacinator, review the new entries before retrying.

### Unused driver packages

Legacinator checks for unbound v1 BthPS3 profile, filter and null PDO packages, v1 DsHidMini packages,
and ViGEmBus or HidHide packages below the existing legacy thresholds. It requires a recognized Nefarius
provider, class, INF name, version and matching driver file or catalog. Disconnected devices count as bindings.
Packages with a registered matching driver service or class filter are skipped. Unrecognized packages are left alone.

Under **Optional maintenance**, use **Details** to review a package, then **Remove package** to remove that
one version. A staged package can be useful for rollback or a future device. Keep its installer if you might
need it again. Legacinator rechecks eligibility after confirmation, requests removal without force and verifies
the result. This action never runs in updater mode.

## Download

👉 [Get the latest signed release from here](../../releases/latest). Use at your own risk. No support provided
whatsoever.

## Sources & 3rd party credits

- [MahApps.Metro](https://github.com/MahApps/MahApps.Metro)
- [ControlzEx](https://github.com/ControlzEx/ControlzEx)
- [Fody Costura](https://github.com/Fody/Costura)
- [Nefarius.Utilities.DeviceManagement](https://github.com/nefarius/Nefarius.Utilities.DeviceManagement)
- [INI File Parser](https://github.com/rickyah/ini-parser)
