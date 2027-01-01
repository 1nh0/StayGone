# V4 Windows acceptance checks

Pending on Windows. Use a disposable VM snapshot for each build and architecture. Keep a separate administrator session available. Record the build, app versions, action, result and rollback for each step.

1. Build with build.cmd. Launch as standard user. Confirm notification-only defaults on a fresh account and check upgrade behavior separately.
2. Capture both policy values and types, the exact browser path and permissions, and the default profile startup value and type. Confirm the browser and an embedded WebView2 page work. Test an actual OneDrive first sign-in using a disposable account.
3. Cancel elevation for each action. Verify restrictions are unchanged. Test preexisting external policies and ensure they are preserved.
4. Apply Protect independently. Check effective policy and real behavior on both managed and unmanaged devices. Do not infer installation blocking from registry values.
5. Close all browser processes. Test Edge Strict, direct launch, shortcut, protocol links, Search, Widgets and embedded WebView2. Confirm Monitor only restores the original permissions and interactive launch. Check rejection when file permissions are outside administrator control.
6. Test OneDrive Strict, verify startup and complete a fresh interactive sign-in. Compare with the baseline account. Check unaffected existing profiles. Choose Monitor only and repeat with another new profile.
7. Test changed settings, including externally modified permissions. Verify alerts, optional repair and cancellation, reboot, reinstall, and update behavior. Check that no external change is silently overwritten.
8. Test Restore all after each partial failure. Compare original and final descriptors and registry values. Verify no StayGone temporary hive remains loaded. Restore the VM snapshot after testing.

## Window and Edge checks

- Exit the old tray app. Verify the version in Settings and that the window opens on Overview. Open Edge parts. Compare service states, visible EdgeUpdate tasks and WebView2 files with Windows tools.
- With no browser running and WebView2 active, verify Force close Edge stays disabled. Launch stable Edge in a disposable session, then cancel Force close Edge. Confirm it remains running.
- With no unsaved work, confirm Force close Edge. Check the reported count, other sessions and embedded WebView2 functionality. Test automatic Edge restart and inaccessible browser processes.
- Compare stopped/manual with disabled/disabled startup configurations in disposable fixtures. Check that a warning appears only for the latter. Verify unavailable PowerShell queries display incomplete results.
