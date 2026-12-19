# Windows compatibility checklist

Legacinator remains a .NET Framework 4.8 WPF application for Windows 10 or later. CI builds that executable on Windows, runs the portable rule tests on Linux and Windows, and uploads `Legacinator.exe` with `Legacinator.exe.config`. It cannot safely remove drivers on a shared runner. Use a disposable virtual machine and a snapshot for every destructive check below.

Take the snapshot after installing the fixture and before launching Legacinator. Restore it after each fix. Do not run two remediation cases on the same dirty machine.

## Every run

- Launch the signed or locally built executable and confirm the elevation prompt appears.
- Confirm the process targets .NET Framework 4.8 and does not require a separately installed modern .NET runtime.
- Let the first scan finish. A clean machine shows “No issues detected” inline. Populated HidHide lists appear separately as optional maintenance.
- Expand a list, select an entry, and press F5. Check that the timestamp changes, the list stays open, and selection clears. Repeat with Recheck. Rapid presses must not start overlapping scans.
- With Narrator, check that scan progress and completion are announced, severity is spoken, and each Review or Details toggle names its product and row. Press F5 from a row and verify focus returns to Recheck. Cancel an action and verify the original control regains focus.
- Check keyboard navigation, long paths, scrolling, and the minimum window size at 100%, 150% and 200% scaling. Verify Open log and About.
- Cancel each destructive action. Confirm that settings and drivers are unchanged. In a snapshot, remove one selected HidHide entry, then clear the other list. Verify the untouched entries after each operation.
- Change a list externally after expanding it. Confirm the stale selection is rejected and the displayed entries refresh.
- Repeat with the network disconnected. The scan still completes, and a failed update check does not report that an update is available.
- Run once from a normal parent process and once from a parent whose process name contains `updater`.

## Logging checks

- Start without `Legacinator.ini` and check for a clean startup. A malformed or unreadable file should log a warning and allow detection to continue.
- Check zero, one and multiple findings in `Legacinator.log`. Issue and maintenance counts should each use the correct singular or plural.
- A current BthPS3 or DsHidMini device should produce no version mismatch message. A v1 device with a newer installed binary should still log the conflict and skip cleanup.
- During the fixture tests below, check for one completion per updater file written. Verify device removal and package deletion requests have distinct outcomes. Failed or skipped operations must not log success.

## Current-driver negatives

These installs must not produce a removal action or change the driver:

- Current ViGEmBus
- Current HidHide
- BthPS3 version 2 or newer
- DsHidMini version 2 or newer

## Legacy fixtures

For each row, record the row text, then test detection only, a manual action, and updater-parent mode where a fix is queued.

| Fixture | Expected result |
| --- | --- |
| ScpToolkit DS3, DS4, Bluetooth, and virtual bus leftovers | Each supported remnant is detected. Removal stays inside the known ScpToolkit INF set. |
| HidGuardian class filter and root device | The class filter and root device are detected and can be removed. |
| ViGEmBus pre-Gen1 | The deprecated driver row appears and removal completes. |
| Outdated ViGEmBus Gen1 | The version is shown and only that outdated Gen1 driver is removed. |
| HP ViGEmBus fork | Detection offers the mitigation link and does not remove the device. |
| Outdated HidHide, stale updater INI, and populated HidHide lists | Driver, updater, and configuration-wipe results are separate and affect only HidHide. |
| BthPS3 version 1 profile, filter, null PDO, and legacy updater task | Only version 1 components and the legacy updater task or INI are removed. |
| DsHidMini version 1 USB and Bluetooth devices | Only version 1 devices and their bound packages are removed. |
| Stale ViGEmBus updater INI for both the current and old file names | One action updates both stale files. A second scan queues no work. |

## Mixed installations and partial failures

- Install current and outdated Gen1 instances in both enumeration orders. Check that the current instance and its package survive. Repeat after upgrading the outdated instance between scan and click.
- Record published INF names before and after each cleanup. Include unrelated unbound packages with similar names, multiple SCP instances sharing a package, and a device rebound to a different class. Confirm unrelated packages survive.
- Deny removal of the HidGuardian upper filter. Confirm cleanup stops with the device and package intact if the filter remains or verification fails. Repeat with the filter already absent and confirm device cleanup proceeds.
- Deny removal of one device sharing a package with another. Confirm the package remains and the application reports incomplete cleanup.
- Test both ViGEmBus INI names with only one stale or corrupt file. Test manual and updater-parent launches. Verify corrupt files are backed up before replacement, healthy files remain byte-for-byte unchanged, and a second run creates no further backups.
- Deny deletion of the BthPS3 updater task. Check the log and verify updater mode reports failure.
- Run the release build with only the executable and its config in a clean directory. Confirm startup and detection work offline.

## Unused packages

- Stage BthPS3 null PDO v1 and v3 together with no device bound. Only v1 should appear, under optional maintenance. Check the original name, published name, version and repository path.
- Cancel removal and recheck. Both packages must remain. Repeat with a disconnected device bound to v1 and confirm the action disappears.
- Bind or replace a package between detection and confirmation. Confirm the stale action fails without uninstalling the new package or device.
- Export the v1 package, confirm removal, and compare the published INF inventory and Bluetooth filter registration. Only the selected package should disappear. Recheck after cleanup and confirm the result stays absent.
- Confirm updater-parent mode leaves staged packages alone.

## Failure and rollback

- Force the phantom-device refresh to exceed its timeout once. Legacinator writes `SkipDeviceRefresh=true` to `Legacinator.ini`, exits with code `-1`, and skips that refresh on the next launch.
- If updater mode completes its queued fixes, it exits with code `0`. If one of those fixes throws, it exits with code `-2`.
- Restore the snapshot after every destructive case and confirm the non-target current drivers are unchanged.
