# Automating a Range of Operations Based on a Template

To automate a range of operations using a provided template, follow these steps:

1. **Download the Template**: Obtain the template file for your Windows version:
-
  [Windows 7](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/blob/master/templates/template-windows7.json)
-
  [Windows 8.1](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/blob/master/templates/template-windows8.json)
-
  [Windows 10](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/blob/master/templates/template-windows10.json)
-
  [Windows 11](https://github.com/nguyenthephuong/AIO_Tools_ITHelpdesk/blob/master/templates/template-windows11.json)

2. **Edit the Template**: Customize the template configuration according to your needs.

3. **Execute AIO Tools IT Helpdesk**: Run the executable with the edited template configuration using the
  command: `AIO_Helpdesk_Tools_1.0.2.exe /config=template.json`

## Template Configuration Options

### WindowsVersion (required)

- Should match your actual Windows version. Available values: `7 | 8 | 10 | 11`

### Cleaner

- Choose target folders for cleaning by marking them as `true` .

### Pinger

- Choose DNS provider:
- Available values:
  `Automatic | Custom | Cloudflare | OpenDNS | Quad9 | Google | AlternateDNS | Adguard | CleanBrowsing | CleanBrowsing (adult filter)`
- If you choose `Custom` , you should define at least one primary IPv4 and IPv6 DNS servers. Alternative DNS
  serves are optional.
- Set FlushDNSCache to `true` to perform DNS cache flushing. Example:

#### Using pre-defined options:

 ```
 "Pinger": {
     "SetDNS": "Cloudflare",
     "CustomDNSv4": [],
     "CustomDNSv6": [],
     "FlushDNSCache": true
 }
 ```

#### Using `Custom`:

 ```
 "Pinger": {
     "SetDNS": "Custom",
     "CustomDNSv4": ["3.3.3.3"],
     "CustomDNSv6": ["::1"],
     "FlushDNSCache": true
 }
 ```

### ProcessControl

- Prevent processes from running by providing filenames.
- Allow previously prevented processes to run again.
- **BlockExtensions**: Block execution of specific file extensions by redirecting their file association.
  Available actions: `OpenWithNotepad` (default), `OpenWithBlocker` , `DenyExecute` , `RunInSandbox` .
- All lists are **user-customizable** — users can tick checkboxes or manually add items in the UI. No hardcoded
  defaults.
- Example template structure:

```
"ProcessControl": {
    "Prevent": [],
    "Allow": [],
    "BlockExtensions": [],
    "BlockExtensionAction": "OpenWithNotepad"
}
```

### Hosts

- Mark `IncludeWwwCname` to `true` in order to automatically adding an extra `www.` record for each entry.
- Entries in the `Remove` list should be the domain names you want remove from the hosts file.
- Entries in the `Block` list route to `0.0.0.0` , effectively blocking access.
- Entries in the `Add` list are added. Example:

 ```
 "HostsEditor": {
     "IncludeWwwCname": true,
     "Block": ["youtube.com", "google.com"],
     "Remove": ["facebook.com"]
     "Add": [
         {
             "Domain": "test.com",
             "IPAddress": "192.168.1.5"
         },
         {
             "Domain": "test2.com",
             "IPAddress": "192.168.1.9"
         }
     ]
 }
 ```

### RegistryFix

- Enable core Windows components by marking them as `true` . Use for repairing computers from malicious
  actions.

### Integrator

- `TakeOwnership` : Add or remove "Take Ownership" option in right-click menu. (`false`)
- `OpenWithCMD` : Add or remove "Open CMD here" option in right-click menu. (`false`)

### AdvancedTweaks

- Caution: These tweaks are technical, avoid unless you understand them.
- `UnlockAllCores` : Leave `null` or `false` .
- `DisableHPET` : Enable or disable High Precision Event Timer.
- `EnableLoginVerbose` : Enable or disable Detailed Login Screen.
- `EnableRegistryBackups` : Enable periodic backups of Registry.

#### SvchostProcessSplitting

- Mark `true` to reduce svchost.exe processes for optimal memory.
- Mark `false` to enable process splitting for optimal performance.

### Tweaks

- Mark options to apply as `true` .
- Mark options to reset as `false` .
- Mark options to ignore as `null` .

### PostAction

- Final action after template execution:
- Mark `Restart` as `true` to restart and apply changes.
- Configure `RestartType` for different restart types (`Normal` or `SafeMode` ).

**Note**: Review and customize the template configuration carefully before executing.

## Silent Weekly Report (`/sendreport`)

```powershell
AIO_Helpdesk_Tools_1.0.2.exe /sendreport
```

Generates the ISO/IEC 27001 audit report with no UI and dispatches it to
every enabled + valid Report & Dispatch channel (delivery-logged; failures
queue for offline retry, due retries are also attempted). It also notes the
asset change-diff count and refreshes the local asset baseline snapshot.
Handled before the single-instance check, so it works while the GUI is open.
This is the command the **Asset & Schedule > Weekly Schedule** tab registers
in Windows Task Scheduler (`schtasks.exe /create /sc WEEKLY /d <day> /st
<HH:mm> /it /rl HIGHEST /f`): no password is stored, it runs only while the
user is logged on (off/logged-out weeks are skipped), and highest privileges
are required by the app's `requireAdministrator` manifest.

Exit codes: `0` sent to all attempted channels, `3` generated but at least
one channel failed (queued for retry), `2` generated locally but no
enabled+valid channel configured, `1` report generation failed.

## Silent Weekly YARA Scan (`/yarascan`)

```powershell
AIO_Helpdesk_Tools_1.0.2.exe /yarascan
```

Runs a silent recursive YARA scan of the Downloads folder and the Startup
folders with every rule in `rules\` and the bundled `tools\yara64.exe`
(no UI; handled before the single-instance check, so it works while the GUI
is open). Results are saved as JSON + HTML under
`%APPDATA%\AIO_Tools_ITHelpdesk\yara-scans\` (plus a `latest.json`
pointer). A summary is dispatched to every enabled + valid Report &
Dispatch channel through the delivery log / offline retry queue **only when
there are matches or scan errors**; a clean scan stays local. Matches are
never quarantined automatically - quarantine is a manual, confirmed action
in the YARA Scanner tab. This is the command the **YARA Scanner > Rule Pack
& Weekly Scan** tab registers in Windows Task Scheduler
(`schtasks.exe /create /sc WEEKLY /d <day> /st <HH:mm> /it /rl HIGHEST /f`):
no password is stored, it runs only while the user is logged on
(off/logged-out weeks are skipped), and highest privileges are required by
the app's `requireAdministrator` manifest.

Exit codes: `0` scan completed with no matches, `4` matches found, `3` scan
completed but at least one dispatch failed (queued for retry), `1` scan
could not run (engine, rules or targets missing, or results could not be
saved).
