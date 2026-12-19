# Legacinator maintenance audit

Reviewed master at `17c2aad`. The project already had a .NET 10 SDK build, a .NET Framework 4.8 Windows application, portable tests and active dependency maintenance. This pass retained that deployment model.

## Findings and changes

| Priority | Finding | Change |
| --- | --- | --- |
| High | An outdated Gen1 device could trigger removal of current instances. ViGEmBus, HidGuardian and SCP cleanup also searched the entire driver store by substring. | Recheck Gen1 identity and version for each instance. Snapshot candidates before removal, validate bound INF names and request non-forced package deletion only after device removal. |
| High | SCP accepted filenames such as backup copies and continued device removal after rejecting an INF. | Require an exact component filename or a numeric OEM INF basename. Check the SCP interface and libusbK class for USB devices, or the bus driver file for ScpVBus. |
| High | Shortened v2 and zero versions could be classified as v1. | Require major version 1 for BthPS3 and DsHidMini. A conflicting installed binary blocks cleanup. |
| High | PeNet resolved System.Security.Cryptography.Pkcs 8.0.1. NuGet reported GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7. | Pin 8.0.2 and check transitive dependencies on restore. Revisit the direct reference when PeNet upgrades. Align System.Text.Json at 9.0.16 to resolve MSB3277. |
| Medium | When both ViGEmBus INI files existed, repair could modify the wrong one. BthPS3 could report success after an updater deletion failed. | Track each stale or corrupt file separately, recheck before writing and propagate cleanup failures. |
| Medium | A synchronous release request could stall startup and tag parsing always removed the first character. | Use asynchronous HTTP with a five-second timeout and accept numeric tags with an optional v prefix. Skip this check in updater mode. |

## Validation and release risks

A Linux Release rebuild with SDK 10.0.401 produced the net48 executable with zero warnings and errors. The portable suite passed 70 cases, up from 48. NuGet reported no known vulnerabilities in the resolved graph. The executable's Costura manifest includes the core library and the updated assemblies.

Windows execution, elevation, live device enumeration, registry changes, driver package deletion and reboot behavior remain unverified. Run the [snapshot checklist](windows-compatibility-checklist.md) before release. In particular, verify real SCP packages against the stricter class and file checks. Older variants may be skipped. Unbound packages may remain by design.

The existing parent-process name heuristic still enables automatic updater repairs. Replacing it requires coordination with the launching updaters. The INF parser recognizes a subset of INF syntax, and individual detection errors can still be logged without producing a tile. A clean scan is limited to the supported detection rules.
