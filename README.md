# StayGone V2 — Windows 10 and 11 preview

StayGone checks for the return of Microsoft Edge and OneDrive on Windows. Alerts are the default. Windows integration testing is pending.

## Build and test

Clone this repository or extract its source ZIP. On Windows with .NET Framework 4.8, run `build.cmd` in the repository root. It compiles `StayGone.exe`, then builds and runs the rules tests. Launch the unsigned `StayGone.exe` as a normal user.

The optional [Windows compatibility check](WindowsCheck/Check.ps1) runs from `WindowsCheck/Check.cmd`. It examines Edge settings and a temporary copy of the default profile, then writes StayGone-check.txt to the desktop. It does not test enforcement. Keep machine reports private.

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

## V2 diagnostics and upgrade

Exit the old copy from the tray before replacing StayGone.exe. Keep the same location if Run at sign-in is enabled. Prior state and auto-removal choices carry over. Turn off auto-removal before intentionally reinstalling an app you want to keep.

Open Live debug and press Scan now. Save debug exports up to 2,000 session lines, including local paths that can reveal a username. Review before sharing. The trace shows process counts, read-only checks for the Edge IFEO Debugger and OneDrive DisableFileSyncNGSC values, file probes, decisions, signature verification, setup launch arguments, exit code and follow-up checks. It does not capture internal installer logs.

For Edge, StayGone uses the browser product version to locate Application\<version>\Installer\setup.exe. It requests --uninstall --msedge --channel=stable --verbose-logging --force-uninstall and adds --system-level for a machine install. Close Edge first. For OneDrive, quit syncing after verifying backups. StayGone uses the matching local OneDriveSetup.exe with /uninstall and adds /allusers for machine installs. It does not terminate processes, write blocking policies or edit other user profiles. It checks the current account and machine locations, stopping at the first matching executable. No guarantee covers every user profile.

## Protection and latest returns

Open Protection to request an elevated machine-wide change. The Edge Stable installation setting uses Edge Update Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062} = 0. This targets policy-aware Edge Update installations on supported managed PCs. Windows servicing, standalone installation paths and unmanaged PCs may ignore it. It does not disable updates for an installed browser.

OneDrive offers a separate optional sync restriction (DisableFileSyncNGSC = 1). This affects every user and does not prevent reinstallation. Verify backups first. No executable redirection or default profile modification is used.

Block and Allow switch off auto-removal for that app in this account. Active restrictions suppress automatic removal. Existing external values are preserved. StayGone tracks ownership in HKLM\\SOFTWARE\\StayGone\\Policies. Allow clears the matching StayGone value, without launching an installer. Identical settings applied later by another administrator are indistinguishable. Use Allow before removing StayGone. Changes may require sign-out or restart.

Latest returns shows the last detected return per app from HKCU\\Software\\StayGone, including local paths, policy state and executable metadata. Reopen the tab to refresh. Detection requires a prior absent scan. The report cannot prove who installed the app. No report is uploaded.
