; AIO Tools IT Helpdesk - Inno Setup installer (P1 readiness, 2026-12-19)
;
; Builds AIO_Helpdesk_<Version>_Setup.exe from the SAME staging tree
; the release ZIP uses (scripts/package-release.ps1 output folder):
;   AIO_Helpdesk_<Version>.exe + .exe.config, config.example.js,
;   PDFsharp-GDI 6.2.4 (MIT) DLL closure beside the exe (*.dll),
;   tools\yara64.exe + yara-release.json, rules\, LICENSES\,
;   SHA256SUMS.txt
; The portable ZIP stays the primary distribution; this installer is
; an additional, optional channel. It is NOT code-signed by itself -
; sign the exe (signpath.yaml) before staging and/or sign the Setup
; exe afterwards; see docs/RELEASE_SIGNING_INSTALLER.md.
;
; Usage (Windows, Inno Setup 6.7+ / 7.x, ISCC command-line compiler):
;   ISCC.exe /DAppVersion=1.0.3 /DSourceDir=C:\path\to\package\AIO_Helpdesk_1.0.3 installer\AIO_Helpdesk.iss
; Defaults below allow a bare compile only when a staging folder
; exists at ..\package\AIO_Helpdesk_<AppVersion> relative to this
; script; CI passes both defines explicitly (.github/workflows/
; installer.yaml, manual only).
;
; Syntax verified against the official Inno Setup documentation
; (jrsoftware.org/inno-setup/documentation, read 2026-12-19):
; [Setup] PrivilegesRequired/ArchitecturesAllowed/
; ArchitecturesInstallIn64BitMode (x64compatible since 6.3),
; [Files] Source/DestDir/Flags recursesubdirs+createallsubdirs+
; ignoreversion, [Dirs] Permissions users-modify +
; uninsneveruninstall, [Icons] {autoprograms}/{autodesktop},
; [Run] postinstall+skipifsilent+nowait. No [UninstallDelete] for
; logs: the logs folder is preserved on uninstall on purpose.

#ifndef AppVersion
  #define AppVersion "1.0.3"
#endif
#ifndef SourceDir
  #define SourceDir "..\package\AIO_Helpdesk_" + AppVersion
#endif

#define MyAppName "AIO Tools IT Helpdesk"
#define MyAppPublisher "Nguyen The Phuong"
#define MyAppURL "https://github.com/peternguyenxnk/AIO_Tools_ITHelpdesk"
#define MyAppExeName "AIO_Helpdesk_" + AppVersion + ".exe"

[Setup]
; AppId uniquely identifies this app for upgrades/uninstall.
; NEVER change it between releases, and never reuse it elsewhere.
AppId={{7225297B-187A-46AD-9D3D-590000069D59}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppVerName={#MyAppName} {#AppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}/issues
AppUpdatesURL={#MyAppURL}/releases
DefaultDirName={autopf}\AIO Tools IT Helpdesk
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
; The app itself requires administrator (app.manifest
; requireAdministrator) and installs for all users under Program
; Files, so Setup requires admin too. No per-user override: a
; mixed per-user/all-users install would split logs/config.
PrivilegesRequired=admin
; YARA engine is win64; x64compatible also allows Arm64 Windows 11
; (x64 emulation), per Inno Setup 6.3+ architecture identifiers.
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=..\package
OutputBaseFilename=AIO_Helpdesk_{#AppVersion}_Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName} {#AppVersion}
; Close a running copy before replacing files on upgrade.
CloseApplications=yes
RestartApplications=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
; Run logs live next to the exe when writable (AppLog). Grant users
; modify on logs only (not the whole install folder) and NEVER
; delete it on uninstall: logs are the troubleshooting record and
; must survive uninstall/reinstall. If this folder is still not
; writable, AppLog falls back to %APPDATA%\AIO_Helpdesk\logs.
Name: "{app}\logs"; Permissions: users-modify; Flags: uninsneveruninstall

[Files]
; Published exe + config (names must stay paired: .NET Framework
; loads <exe name>.exe.config beside the exe).
Source: "{#SourceDir}\{#MyAppExeName}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#SourceDir}\{#MyAppExeName}.config"; DestDir: "{app}"; Flags: ignoreversion
; Pinned PDFsharp-GDI 6.2.4 (MIT) runtime DLLs beside the exe
; (PDF Tools merge/split/rotate/compress/password). The staging
; tree contains exactly the 11-DLL closure asserted by
; scripts/verify-package.ps1; see docs/PDF_LIBRARY_DECISION.md.
Source: "{#SourceDir}\*.dll"; DestDir: "{app}"; Flags: ignoreversion
; Bundled YARA engine + manifest, rule pack, licences, checksums.
Source: "{#SourceDir}\tools\*"; DestDir: "{app}\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SourceDir}\rules\*"; DestDir: "{app}\rules"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SourceDir}\LICENSES\*"; DestDir: "{app}\LICENSES"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#SourceDir}\SHA256SUMS.txt"; DestDir: "{app}"; Flags: ignoreversion
; Example dispatch config ships as an example only. The user's real
; config.js is never installed, overwritten or deleted by Setup.
Source: "{#SourceDir}\config.example.js"; DestDir: "{app}"; Flags: ignoreversion skipifsourcedoesntexist

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autoprograms}\{#MyAppName} - Open logs folder"; Filename: "{app}\logs"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
; Optional first launch after install. The exe requests elevation
; itself (requireAdministrator), so UAC will prompt - expected.
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

; Deliberately NO [UninstallDelete] section: {app}\logs (and any
; user config.js placed beside the exe) must be preserved when the
; app is uninstalled. Inno Setup removes only files it installed
; plus its own uninstaller/registry entry; a non-empty {app} left
; behind containing logs/config is intentional and documented.
