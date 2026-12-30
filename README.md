# StayGone 0.1 — Windows 10 and 11 preview

Extract the entire ZIP to a permanent folder. Run StayGone.exe as a normal user with .NET Framework 4.8. The preview is unsigned and Windows may warn you. You can build from source with build.cmd using the .NET Framework compiler.

## Use

1. Check the first scan. Present means the app was already installed when first observed. Absent means the monitored executable was missing. If an installed app is incorrectly shown as absent, leave automatic removal off.
2. Enable Run at sign-in to resume after a restart. Closing the window leaves monitoring in the tray. Double-click the tray icon to reopen or choose Exit to stop.
3. Leave both boxes unchecked for alerts only. For automatic Edge removal, check Auto-remove on the Microsoft Edge row and confirm. Each app has an independent setting. Remove now is a separate one-time action.
4. An observed absence followed by presence triggers a tray alert and, if enabled, one uninstall attempt. Windows notification settings may suppress popups. Check Recent activity for the last 100 events. If removal fails, review the message before retrying manually. Approve elevation only for the expected Microsoft setup program.

## Scope and risks

Checks every minute and on launch for the stable Edge browser and OneDrive in standard Program Files and current-user LocalAppData paths. It can miss installations outside those paths, changes between scans, or a removal and return while stopped. Temporary file disappearance during an upgrade can look like removal. It cannot infer intent, identify the installer responsible, or detect an update before the executable appears.

There is no region check. StayGone requests forced uninstall from the matching Microsoft-signed Edge browser installer. It never targets EdgeWebView or msedgewebview2.exe. OneDrive uses OneDriveSetup.exe. Machine-wide changes may affect all users and require UAC. Setup switches and locations can vary. Policy, an unavailable installer, or signature verification failure can prevent removal. No fallback deletes folders. Absent verifies only executable disappearance. Edge-dependent apps may break. Ensure files are synced and separately backed up before removing OneDrive.

Preferences and history stay in HKCU\Software\StayGone. Sign-in is opt-in via HKCU\Software\Microsoft\Windows\CurrentVersion\Run (StayGone value). To uninstall, disable sign-in, exit, then delete the extracted folder. Delete the StayGone preferences key if you want to clear history and rules.

## Validation and roadmap

Compiled with Mono and tested state transitions and argument generation. Windows integration is untested. In a disposable Windows VM, verify initial state, manual uninstall followed by a scan, reinstall alerts, restart persistence, cancellation, automatic removal, and WebView2 operation before relying on it.

Phase 2 will track restored startup entries, scheduled tasks, default browser associations and privacy settings. These features are not included yet.
