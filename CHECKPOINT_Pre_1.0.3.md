## Pre_1.0.3 Checkpoint — Backup + State Freeze (2026-12-19)

> **State:** Pre_1.0.3 = pre-enhance v1.0.3 + selective UI fixes only (menu bar, version/build label, Overview
> blank fix, Windows Features rename). `version.txt` = `1.0.3` . Last owner-confirmed baseline remains `1.0.2`
> ; 1.0.3 is Preview, NOT released/confirmed.
>
> **Backup:** `_backup_Pre_1.0.3_2026-12-19/` local-only (never commit/push; `.gitignore` `_backup_*/` ), 473
> visible recursive entries + `.github/` + `.gitignore` , exclusions verified: no `01_OriginalSourceCode/` ,
> `02_ProjectDocuments/` , `00_Project_MGMT/` , `config.js` , `.git` , other backups, `bin` /`obj`/`package`.
>
> **Enhancements:** P0-P3 enhancements were reverted by owner order (menu scrambled); enhanced state preserved
> in local-only `_backup_v1.0.3_enhanced_scrambled_2026-12-19/` for selective re-apply one batch at a time with
> CI + menu smoke between batches.
>
> Enhance-only leftovers (e.g.
>
> `CatalogValidation.cs` ) must be staged as deletions (`git add -u`) — verify `git ls-files` has no
> enhance-only path before pushing.
>
> **Verification:** Roslyn csc (net48 refs, `/warn:4 /warnaserror` ) 176 csproj Compile files exit 0 zero
> warnings; EN/VN i18n 619/619; hover duplicate scan clean; sidebar/tab order diff-identical to pre-enhance (32
> tabs). Not verified: MSBuild/CI green, Windows 10/11 smoke from packaged ZIP, owner confirmation.
>
> **Pending / next:** (1) owner commit/push pending batches incl. enhance-leftover deletions + selective fixes
> + this checkpoint docs commit; (2) CI green, stamped artifact `AIO_Helpdesk_1.0.3_b<YYYYMMDD.HHmm>.<run>.zip`
> ; (3) Windows smoke (UAC, menu bar EN/VN, version/build, Overview not blank DPI 192, Windows Features
> suffixes, logs folder); (4) owner confirmation; (5) only then GitHub Release (clean `AIO_Helpdesk_1.0.3.zip`
> , Preview changelog finalized).
>
> **Commit names pending:** `Preview_1.0.3_Fix remove enhance leftover CatalogValidation` ,
> `Preview_1.0.3_Selective menu version overview Windows Features` ,
> `Preview_1.0.3_Checkpoint Pre_1.0.3 backup` (docs only; backup never committed).
