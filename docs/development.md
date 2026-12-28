# Development

Notes for building, testing and publishing Legacinator. End-user download and usage instructions live in the
[README](../README.md).

## Automated builds and compatibility testing

Automated builds produce the .NET Framework 4.8 executable and run the portable detection tests. Snapshot-backed
Windows 10 and Windows 11 checks are listed in
[windows-compatibility-checklist.md](windows-compatibility-checklist.md). The earlier maintenance pass is summarized
in [maintenance-audit.md](maintenance-audit.md).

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
