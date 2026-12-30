# Windows PowerShell 5.1. Inspect existing settings only.
$ErrorActionPreference = 'Stop'
$lines = New-Object 'System.Collections.Generic.List[string]'
function Report([string]$message) {
    $lines.Add($message)
    Write-Host $message
}
Report "StayGone compatibility check | $(Get-Date -Format s)"
Report "Windows build $([Environment]::OSVersion.Version) | 64-bit process $([Environment]::Is64BitProcess)"
Report 'This checks prerequisites only. It does not launch Edge or create a user.'
try {
    $base = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    $key = "$base\Image File Execution Options\msedge.exe"
    if (Test-Path -LiteralPath $key) {
        $entry = Get-Item -LiteralPath $key
        Report "Edge Debugger value present: $($entry.GetValueNames() -contains 'Debugger')"
        Report "Edge filter enabled: $($entry.GetValue('UseFilter',0) -eq 1)"
    } else { Report 'Edge image-specific settings key absent.' }
    Report "Proposed redirect target exists: $(Test-Path -LiteralPath "$env:SystemRoot\System32\systray.exe" -PathType Leaf)"
    $found = @(@(${env:ProgramFiles(x86)},$env:ProgramFiles,$env:LOCALAPPDATA) | Where-Object { $_ } | Select-Object -Unique | Where-Object { Test-Path -LiteralPath "$_\Microsoft\Edge\Application\msedge.exe" })
    Report "Standard locations containing the Edge browser: $($found.Count)"
} catch { Report "Edge check inconclusive: $($_.Exception.Message)" }
$folder = $null
$hive = $null
$run = $null
try {
    $profile = (Get-Item -LiteralPath "$base\ProfileList").GetValue('Default')
    if (!$profile) { throw 'Default profile path unavailable.' }
    Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
public static class StayGoneProbe {
    [DllImport("advapi32.dll", CharSet=CharSet.Unicode)]
    public static extern int RegLoadAppKey(string file, out SafeRegistryHandle result, int access, int flags, int reserved);
}
'@
    $folder = New-Item -ItemType Directory -Path (Join-Path $env:LOCALAPPDATA ([guid]::NewGuid().ToString()))
    $copy = Join-Path $folder.FullName 'snapshot.dat'
    Copy-Item -LiteralPath (Join-Path $profile 'NTUSER.DAT') -Destination $copy -Force
    [Microsoft.Win32.SafeHandles.SafeRegistryHandle]$handle = $null
    $code = [StayGoneProbe]::RegLoadAppKey($copy,[ref]$handle,0x20019,1,0)
    if ($code -ne 0) { throw "Private snapshot load failed with Windows code $code." }
    $hive = [Microsoft.Win32.RegistryKey]::FromHandle($handle)
    $run = $hive.OpenSubKey('Software\Microsoft\Windows\CurrentVersion\Run',$false)
    if ($run -and ($run.GetValueNames() -contains 'OneDriveSetup')) {
        Report 'Default profile contains OneDriveSetup. The proposed change targets an existing startup entry.'
    } else { Report 'No OneDriveSetup Run entry in this snapshot. The proposed deletion has no target.' }
} catch { Report "Default profile check inconclusive: $($_.Exception.Message)" }
finally {
    if ($run) { $run.Dispose() }
    if ($hive) { $hive.Dispose() }
    if ($handle) { $handle.Dispose() }
    if ($folder) {
        try { Remove-Item -LiteralPath $folder.FullName -Recurse -Force }
        catch { Report "Temporary copy cleanup failed. Remove $($folder.FullName) manually." }
    }
}
Report 'No live registry values were changed. Review errors for local paths before sharing.'
$report = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'StayGone-check.txt'
$lines | Set-Content -LiteralPath $report -Encoding UTF8
Write-Host "Report saved to $report"
