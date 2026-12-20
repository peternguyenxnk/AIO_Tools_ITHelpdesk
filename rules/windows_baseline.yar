/*
    AIO Tools IT Helpdesk - Windows baseline YARA rules.

    Low false-positive triage indicators only. A match is a reason to
    investigate (signer, path, SHA-256, parent process), NOT proof of
    malware and never a reason to auto-delete or auto-quarantine.
    Legitimate installers, debuggers, updaters and admin scripts can
    match the import / LOLBin rules - that is why severity is capped
    at "medium" and every rule documents its false positives.

    Design rules for this file:
      - PE rules require MZ magic uint16(0) == 0x5A4D + a filesize cap.
      - String rules require combinations, never a single generic word.
      - Every declared string is referenced in the condition.
      - YARA grammar guard (2026-12-19 owner error, YARA 4.5.5): a
        parenthesised "(expr & mask)" is a boolean primary in YARA, so
        "(expr & mask) == mask" is a syntax error ("unexpected ==").
        Test each named pe.SECTION_MEM_* flag with "& flag != 0"
        inside the for-loop body parentheses instead. CI packaging
        (scripts/package-release.ps1) compiles every rules/*.yar with
        the bundled engine, so an invalid rule fails the build.
*/

import "pe"

rule Baseline_PE_Process_Injection_Imports
{
    meta:
        description = "PE imports the classic VirtualAllocEx + WriteProcessMemory + CreateRemoteThread injection trio"
        author = "AIO Tools IT Helpdesk"
        severity = "medium"
        false_positive = "Debuggers, some installers/updaters, security tools"
        date = "2026-12-19"

    condition:
        uint16(0) == 0x5A4D and
        filesize < 20MB and
        pe.number_of_sections > 0 and
        pe.imports("kernel32.dll", "VirtualAllocEx") and
        pe.imports("kernel32.dll", "WriteProcessMemory") and
        pe.imports("kernel32.dll", "CreateRemoteThread")
}

rule Baseline_PE_RWX_Section
{
    meta:
        description = "PE has a section that is readable + writable + executable at once"
        author = "AIO Tools IT Helpdesk"
        severity = "low"
        false_positive = "Packed/protected legitimate binaries, some game/DRM components"
        date = "2026-12-19"

    condition:
        uint16(0) == 0x5A4D and
        filesize < 20MB and
        pe.number_of_sections > 0 and
        for any i in (0..pe.number_of_sections - 1) : (
            pe.sections[i].characteristics & pe.SECTION_MEM_READ != 0 and
            pe.sections[i].characteristics & pe.SECTION_MEM_WRITE != 0 and
            pe.sections[i].characteristics & pe.SECTION_MEM_EXECUTE != 0
        )
}

rule Baseline_PE_Encoded_PowerShell
{
    meta:
        description = "PE contains PowerShell encoded-command launch indicators"
        author = "AIO Tools IT Helpdesk"
        severity = "medium"
        false_positive = "Admin deployment tools that legitimately launch encoded PowerShell"
        date = "2026-12-19"

    strings:
        $ps1 = "powershell" ascii wide nocase
        $enc1 = "-encodedcommand" ascii wide nocase
        $enc2 = "-enc " ascii wide nocase
        $b64 = "FromBase64String" ascii wide nocase

    condition:
        uint16(0) == 0x5A4D and
        filesize < 10MB and
        $ps1 and
        ($enc1 or $enc2 or $b64)
}

rule Baseline_Encoded_PowerShell_Script
{
    meta:
        description = "Script/text combines PowerShell, encoded command and in-memory execution indicators"
        author = "AIO Tools IT Helpdesk"
        severity = "medium"
        false_positive = "Documented admin automation; check the script owner and signer"
        date = "2026-12-19"

    strings:
        $ps = "powershell" ascii wide nocase
        $enc = "-encodedcommand" ascii wide nocase
        $iex1 = "Invoke-Expression" ascii wide nocase
        $iex2 = "IEX(" ascii wide nocase
        $dl1 = "DownloadString" ascii wide nocase
        $dl2 = "DownloadFile" ascii wide nocase
        $b64 = "FromBase64String" ascii wide nocase

    condition:
        filesize < 5MB and
        $ps and $enc and
        1 of ($iex1, $iex2, $dl1, $dl2, $b64)
}

rule Baseline_LOLBin_Download_Indicators
{
    meta:
        description = "Known living-off-the-land download command combinations (certutil/bitsadmin/mshta/regsvr32)"
        author = "AIO Tools IT Helpdesk"
        severity = "medium"
        false_positive = "Admin scripts and software deployment; verify the URL/host and owner"
        date = "2026-12-19"

    strings:
        $certutil = "certutil" ascii wide nocase
        $urlcache = "-urlcache" ascii wide nocase
        $bitsadmin = "bitsadmin" ascii wide nocase
        $transfer = "/transfer" ascii wide nocase
        $mshta = "mshta" ascii wide nocase
        $http = "http" ascii wide nocase
        $regsvr = "regsvr32" ascii wide nocase
        $scrobj = "/i:http" ascii wide nocase

    condition:
        filesize < 5MB and
        (
            ($certutil and $urlcache) or
            ($bitsadmin and $transfer) or
            ($mshta and $http) or
            ($regsvr and $scrobj)
        )
}
