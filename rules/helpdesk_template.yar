/*
    AIO Tools IT Helpdesk - YARA rule template.

    This file is a harmless starting point: the condition is always false, so it
    never matches anything. Replace it with vetted rules from a source you trust
    (verify hashes before importing), or write your own IOC rules here.

    Layout convention used by YaraScannerPanel:
      rules\*.yar                 -> category "(root)"
      rules\ransomware\*.yar      -> category "ransomware"
      rules\webshells\*.yar       -> category "webshells"
      rules\powershell\*.yar      -> category "powershell"
      rules\persistence\*.yar     -> category "persistence"
      rules\lolbins\*.yar         -> category "lolbins"

    Engine: release ZIPs bundle the official yara64.exe in tools\ beside Optimizer.exe.
    Official releases: https://github.com/VirusTotal/yara/releases
*/

rule Helpdesk_Template_Never_Matches
{
    meta:
        description = "Template rule - replace with vetted IOC rules"
        author = "AIO Tools IT Helpdesk"
        severity = "info"

    strings:
        $placeholder = "AIO_TOOLS_TEMPLATE_PLACEHOLDER" ascii

    condition:
        // $placeholder must be referenced: YARA rejects unreferenced strings.
        // "and false" keeps this template from ever matching.
        $placeholder and false
}
