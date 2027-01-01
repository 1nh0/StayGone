# StayGone V4.0 experimental — Windows 10 and 11 preview

StayGone checks for the return of Microsoft Edge and OneDrive on Windows. Alerts are the default. Windows integration testing is pending.

## Start here

Use a disposable Windows VM with a snapshot. In the packaged ZIP, extract the folder and run StayGone.exe as a normal user. Exit any earlier version first. Review any existing automatic removal choices before upgrading. V4 is unsigned. The prior VM experiment used a different Edge launch mechanism and does not validate V4.

| Mode on the Overview page | Edge Stable | OneDrive |
|---|---|---|
| Monitor only (initial state) | Alert on return. Choosing it restores owned changes | Alert on return. Choosing it restores owned changes |
| Protect | Request managed Edge Update installation policy | Disable sync for all users |
| Strict | Protect plus deny execute for the Interactive group on the detected machine browser file | Protect plus remove OneDriveSetup from the default profile Run key |

Strict is experimental. Edge may already be running, a different copy can launch, and replacing the file can remove the rule. The rule affects the underlying file including any hard links. It does not redirect launches or target WebView2. Protected file permissions can prevent changes. No ownership takeover is attempted. OneDrive Strict affects future profiles. Other setup paths remain possible. Close Edge and confirm backups before changing sync.

Restore all attempts both apps independently. It turns off this user's automatic removal and repair. It does not reinstall apps, restore synced files, or change existing user profiles. Check the results before deleting V4 or switching back to an earlier version. On failure, check Debug log, preserve backups and retry Monitor only. A partial change can survive a failed action. Revert the VM snapshot if necessary.

Backups under HKLM\SOFTWARE\StayGone\Policies record original absence for policy values, the Edge path and before/after access descriptors, and the original OneDrive startup string and registry type. Conflicting values are left for manual review. Do not delete these backups while protection is enabled.

Policy notifications are paired with two-second checks for settings, Edge permissions and the default hive modification time. A changed timestamp is inconclusive. Use Verify startup for an elevated live check. Optional repair requests elevation once on newly detected missing owned policies or an Edge descriptor reverted to its original state. Profile timestamp changes alone never trigger writes. A cancelled repair can be retried by selecting the desired mode. The app must be running to detect changes. No setting proves enforcement.

See [Windows test checklist](WINDOWS-TEST.md) before deployment.

## Build and test

Clone this repository or extract its source ZIP. On Windows with .NET Framework 4.8, run `build.cmd` in the repository root. It compiles `StayGone.exe`, then builds and runs the rules tests. Launch the unsigned `StayGone.exe` as a normal user.

The optional [Windows compatibility check](WindowsCheck/Check.ps1) runs from `WindowsCheck/Check.cmd`. It examines Edge settings and a temporary copy of the default profile, then writes StayGone-check.txt to the desktop. It does not test enforcement. Keep machine reports private.

## Use

1. Check the first scan on the Overview page. Installed means the app was there when first observed. Not installed means the monitored executable was missing. If an installed app is incorrectly shown as not installed, leave automatic removal off. Recent activity uses Present and Absent for the same two states.
2. Open Settings and enable Run at sign-in to resume after a restart. Closing the window leaves monitoring in the tray. Double-click the tray icon to reopen or choose Exit StayGone to stop.
3. Leave both Auto-remove boxes unchecked for alerts only. For automatic Edge removal, check Auto-remove if it returns on the Microsoft Edge card and confirm. The box is replaced by a note while a restriction is active. Each app has an independent setting. Remove now is a separate one-time action.
4. An observed absence followed by presence triggers a tray alert and, if enabled, one uninstall attempt. Windows notification settings may suppress popups. Check Activity for the last 100 events. If removal fails, review the message before retrying manually. Approve elevation only for the expected Microsoft setup program.

## Scope and risks

Checks every minute and on launch for the stable Edge browser and OneDrive in standard Program Files and current-user LocalAppData paths. It can miss installations outside those paths, changes between scans, or a removal and return while stopped. Temporary file disappearance during an upgrade can look like removal. It cannot infer intent, identify the installer responsible, or detect an update before the executable appears.

There is no region check. StayGone requests forced uninstall from the matching Microsoft-signed Edge browser installer. It never targets EdgeWebView or msedgewebview2.exe. OneDrive uses OneDriveSetup.exe. Machine-wide changes may affect all users and require UAC. Setup switches and locations can vary. Policy, an unavailable installer, or signature verification failure can prevent removal. No fallback deletes folders. Absent verifies only executable disappearance. Edge-dependent apps may break. Ensure files are synced and separately backed up before removing OneDrive.

Preferences and history stay in HKCU\Software\StayGone. Sign-in is opt-in via HKCU\Software\Microsoft\Windows\CurrentVersion\Run (StayGone value). To uninstall, use Restore all and verify the result first, turn off Run at sign-in, exit, then delete the extracted folder. Delete the StayGone preferences key if you want to clear history and rules.

## Validation and roadmap

Compiled with Mono and tested state transitions and argument generation. Windows integration is untested. In a disposable Windows VM, verify initial state, manual uninstall followed by a scan, reinstall alerts, restart persistence, cancellation, automatic removal, and WebView2 operation before relying on it.

Phase 2 will track restored startup entries, scheduled tasks, default browser associations and privacy settings. These features are not included yet.

## Diagnostics and upgrade

Exit the old copy from the tray before replacing StayGone.exe. Keep the same location if Run at sign-in is enabled. Prior state and auto-removal choices carry over. Turn off auto-removal before intentionally reinstalling an app you want to keep.

Press Scan now on the Overview page, then open Debug log. Save debug exports up to 2,000 session lines, including local paths that can reveal a username. Review before sharing. The trace shows process counts, read-only checks for the Edge IFEO Debugger and OneDrive DisableFileSyncNGSC values, file probes, decisions, signature verification, setup launch arguments, exit code and follow-up checks. It does not capture internal installer logs.

For Edge, StayGone uses the browser product version to locate Application\<version>\Installer\setup.exe. It requests --uninstall --msedge --channel=stable --verbose-logging --force-uninstall and adds --system-level for a machine install. Close Edge first. For OneDrive, quit syncing after verifying backups. StayGone uses the matching local OneDriveSetup.exe with /uninstall and adds /allusers for machine installs. The uninstaller flow is separate from protection controls. It checks the current account and machine locations, stopping at the first matching executable. No guarantee covers every user profile.

## Protection and latest returns

Choose a mode on an app card in Overview to request an elevated machine-wide change. The Edge Stable installation setting uses Edge Update Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062} = 0. This targets policy-aware Edge Update installations on supported managed PCs. Windows servicing, standalone installation paths and unmanaged PCs may ignore it. It does not disable updates for an installed browser.

OneDrive offers a separate optional sync restriction (DisableFileSyncNGSC = 1). This affects every user and does not prevent reinstallation. Verify backups first. Strict additionally changes the default profile.

Protect, Strict and Monitor only switch off auto-removal for that app in this account. Active restrictions suppress automatic removal. Existing external values are preserved. StayGone tracks ownership in HKLM\\SOFTWARE\\StayGone\\Policies. Monitor only clears the matching StayGone value, without launching an installer. Identical settings applied later by another administrator are indistinguishable. Use Monitor only before removing StayGone. Changes may require sign-out or restart.

Latest returns, on the Activity page, shows the last detected return per app from HKCU\\Software\\StayGone, including local paths, policy state and executable metadata. Reopen the page to refresh. Detection requires a prior absent scan. The report cannot prove who installed the app. No report is uploaded.

## Edge parts

Exit the prior copy from the tray before launching this version. Settings shows the version, **StayGone 4.0**. A two-second timer counts processes in the current Windows session. Force close Edge requires confirmation and targets only verified msedge.exe paths in standard stable browser locations in that session. Force-closing can lose unsaved work. Edge may restart and inaccessible processes may remain. The post-action count appears in Activity. WebView2, SearchHost, WidgetService and updater services are excluded.

The window opens on Overview. Edge parts holds the component list. Scan now refreshes it, and the regular scan runs each minute. Read-only Windows PowerShell queries show service state and startup mode plus visible EdgeUpdate scheduled tasks. Changes to startup modes, task names or enabled settings and the highest detected WebView2 runtime version generate notifications. Both shared updaters disabled triggers a warning, which also appears on Overview. The app does not change services or tasks. The scanner uses local files and settings. It cannot establish patch availability, test browser launches or prove WebView2 functionality. An explicit deny and debugger setting are configuration indicators only.

### V4.0 redesign

V4.0 replaces the tabbed window with a side menu and an Overview page that shows overall status, warnings and the active mode for each app. Allow is now called Monitor only, and Kill Edge is now called Force close Edge. Scanning, protection and removal work as they did in 3.1.1. Saved preferences and backups carry over.

### 3.1.1 compatibility fix

The 3.1 Mono build referenced newer single-character Split and TrimEnd methods missing on .NET Framework 4.8 and 4.8.1. The hotfix uses character arrays and was compiled against Microsoft .NET Framework 4.8 reference assemblies. Tests inspect the built executable as well as the service and task field parser. For an upgrade, exit the running copy and replace the files in the existing folder so the sign-in shortcut continues to work.
