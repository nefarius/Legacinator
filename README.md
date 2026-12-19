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

## Cleanup behavior

Driver removal targets packages bound to detected devices. Unbound driver-store copies may remain.
Check `Legacinator.log` if a device is skipped or a package is retained. When a parent process name contains
`updater`, Legacinator skips the device refresh and release check and automatically applies queued updater
repairs, then exits without offering driver removal. Launch Legacinator directly to use the removal tiles.

## Download

👉 [Get the latest signed release from here](../../releases/latest). Use at your own risk. No support provided
whatsoever.

## Screenshots

Screenshots might be outdated and not reflect the look and feel of the latest application version.

<details>

<summary>Usage examples</summary>

If you run the tool on a machine with legacy components, the window will fill up with one or more tiles listing
components found:

![vmware_YnimgAtbM5.png](assets/vmware_YnimgAtbM5.png)

Clicking them will either attempt an instant automatic fix or open a link to online articles on how to get rid of them
in a safe and supported way. A few more detection examples:

![vmware_arnOT51Aon.png](assets/vmware_arnOT51Aon.png)

![vmware_mSCDY29F9z.png](assets/vmware_mSCDY29F9z.png)

On a "clean" machine you simply get a success dialog:

![explorer_IQFdg4ziCh.png](assets/explorer_IQFdg4ziCh.png)

</details>

## Sources & 3rd party credits

- [MahApps.Metro](https://github.com/MahApps/MahApps.Metro)
- [ControlzEx](https://github.com/ControlzEx/ControlzEx)
- [Fody Costura](https://github.com/Fody/Costura)
- [Nefarius.Utilities.DeviceManagement](https://github.com/nefarius/Nefarius.Utilities.DeviceManagement)
- [INI File Parser](https://github.com/rickyah/ini-parser)
