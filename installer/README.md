# Installer (Inno Setup)

`AIO_Helpdesk.iss` builds `AIO_Helpdesk_<Version>_Setup.exe` from the
release staging tree (`scripts/package-release.ps1` output: published
exe/config, `tools\`, `rules\`, `LICENSES\`, `SHA256SUMS.txt`).

Manual CI: Actions → **Build installer (Inno Setup, manual)**
(`.github/workflows/installer.yaml`). Local (Windows, Inno Setup
6.7+/7.x):

```powershell
ISCC.exe /DAppVersion=1.0.3 /DSourceDir=C:\path\to\package\AIO_Helpdesk_1.0.3 installer\AIO_Helpdesk.iss
```

Admin install to Program Files, Start-menu shortcuts, uninstall
preserves `{app}\logs` and any user `config.js`. The installer is
unsigned unless signing was applied first. Full owner guide:
[docs/RELEASE_SIGNING_INSTALLER.md](../docs/RELEASE_SIGNING_INSTALLER.md).
