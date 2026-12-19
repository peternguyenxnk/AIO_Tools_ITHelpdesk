# PDF Library Decision — PDFsharp-GDI 6.2.4 (MIT, pinned)

**Status:** implemented locally 2026-12-19 (P1 Enhance batch, v1.0.3 Preview),
pending CI (NuGet restore + MSBuild + packaging + `/selftest`) and Windows
smoke test. **Not released.** This document is the decision record the
Utilities batch deferred to (WAITING_LIST §1.11): pin the last MIT PDFsharp,
prove restore/packaging in CI, never cross into AGPL by accident.

## Decision

Use **PDFsharp-GDI 6.2.4 exactly** — no other version, no floating range —
for PDF Tools merge / extract pages / split every page / rotate / reorder /
compress / password-protect / remove-password (`Optimizer/PdfLibraryHelper.cs`,
pure page parsing in `Optimizer/PdfPageSelection.cs`). The dependency-free
subset (PDF info, images-to-PDF, extract embedded JPEGs in
`PdfToolsHelper.cs`) stays as-is.

## Evidence (primary sources, checked 2026-12-19)

### License — 6.2.4 is MIT, 6.5.0+ is AGPL/commercial

- The exact NuGet packages were downloaded from nuget.org and inspected:
  `PDFsharp` 6.2.4 and `PDFsharp-GDI` 6.2.4 nuspecs both declare
  `<license type="expression">MIT</license>`
  (https://licenses.nuget.org/MIT), owners "empira Software GmbH".
  Package SHA-256 (as downloaded by the agent):
  `pdfsharp.6.2.4.nupkg` `5647882339b327cbf6da9ea3f882efb335f8d602e6fd45323adf9e78da53cf67`,
  `pdfsharp-gdi.6.2.4.nupkg` `e7f5b705598f6f23fcea34789eef495f4333aad1c37a96edd0d369e09eb213df`.
- Vendor license page (docs.pdfsharp.net, "License of the PDFsharp
  projects"): "Version 6.5.0 and later • Version 7.0.0 Preview 2 and later —
  PDFsharp and MigraDoc are published under a Dual License consisting of
  AGPL and a commercial license." The vendor site (pdfsharp.com) adds that
  for 6.2 and older no further updates will be provided.
- Consequence: **6.2.4 is frozen** (no upstream fixes) and **any update past
  6.2.4 changes the license to AGPL-3.0/commercial** and requires a license
  call in code. That is an owner legal decision, never a routine package
  update. Guards against accidental update:
  1. `Optimizer/packages.config` pins `PDFsharp-GDI` `6.2.4` with a warning
     comment; `Optimizer/Optimizer.csproj` references carry the same warning.
  2. `Optimizer.Tests` asserts the exact pin and the absence of 6.5+/7.x
     PDFsharp entries whenever CI passes the repo root (it does).
  3. `LICENSES/PDFSHARP-MIT.txt` ships in the ZIP/installer (MIT requires
     the copyright + permission notice in copies).
- No AGPL code is used, linked, or copied. This is not legal advice; the
  owner may still choose a commercial license or a maintained MIT fork
  later (see Options).

### .NET Framework compatibility — GDI flavour, net462 asset

- `PDFsharp-GDI` 6.2.4 targets `net8.0-windows`, `net9.0-windows`,
  `net10.0-windows`, and **`net462`**; the vendor describes it as
  "PDFsharp for Windows Forms apps" relying on GDI+. This app is WinForms
  on .NET Framework 4.8, so the net462 asset is the intended path.
- The Core `PDFsharp` 6.2.4 package targets net8/9/10 + `netstandard2.0`
  (usable from net48, but the vendor directs WinForms/.NET Framework users
  to the GDI/WPF packages, and netstandard-on-net48 binding redirects are
  the more fragile route). Core was therefore not chosen.
- Assembly inspection (metadata of the shipped DLLs):
  `PdfSharp-gdi.dll` 6.2.4.0 (802,816 bytes) references mscorlib/System/
  System.Core/System.Drawing/System.Windows.Forms (all in net48),
  `PdfSharp.Shared` + `PdfSharp.System` 6.2.4.0 (same package),
  `System.ValueTuple` 4.0.2.0 and
  `System.Runtime.InteropServices.RuntimeInformation` 4.0.2.0 (in the
  .NET Framework 4.8 reference set), `System.Memory` 4.0.1.2, and
  `Microsoft.Extensions.Logging.Abstractions` 8.0.0.3.
  `PdfSharp.Shared`/`PdfSharp.System` reference Logging.Abstractions
  8.0.0.0, so one binding redirect (8.0.0.0 → 8.0.0.3) is expected;
  the project already sets `AutoGenerateBindingRedirects=true`.
- Exact transitive closure (all MIT, versions from the nuspecs of
  PDFsharp-GDI 6.2.4 and its dependencies), listed explicitly in
  `packages.config` (packages.config restore does not flatten for you)
  and referenced explicitly in `Optimizer.csproj` with CopyLocal:

  | Package | Version | DLL shipped beside exe |
  |---|---|---|
  | PDFsharp-GDI | 6.2.4 | PdfSharp-gdi.dll, PdfSharp.Shared.dll, PdfSharp.System.dll |
  | Microsoft.Extensions.Logging.Abstractions | 8.0.3 | Microsoft.Extensions.Logging.Abstractions.dll (net462) |
  | Microsoft.Extensions.DependencyInjection.Abstractions | 8.0.2 | Microsoft.Extensions.DependencyInjection.Abstractions.dll (net462) |
  | Microsoft.Bcl.AsyncInterfaces | 8.0.0 | Microsoft.Bcl.AsyncInterfaces.dll (net462) |
  | System.Threading.Tasks.Extensions | 4.5.4 | System.Threading.Tasks.Extensions.dll (net461) |
  | System.Memory | 4.5.5 | System.Memory.dll (net461) |
  | System.Buffers | 4.5.1 | System.Buffers.dll (net461) |
  | System.Numerics.Vectors | 4.5.0 | System.Numerics.Vectors.dll (net46) |
  | System.Runtime.CompilerServices.Unsafe | 4.5.3 | System.Runtime.CompilerServices.Unsafe.dll (net461) |

  Total added size ≈ 1.3 MB uncompressed. Only these 11 DLLs ship — the
  package's other satellites (Charting, BarCodes, Quality, Snippets,
  WPFonts, Cryptography) are not referenced and not copied.
  `System.Security.Cryptography.Pkcs` (a declared package dependency) is
  deliberately not referenced: metadata shows only the unused
  `PdfSharp.Cryptography` signature satellite needs it.
- DLL signing: assemblies are strong-named (PublicKey flag). Authenticode
  signing of the app exe (SignPath readiness batch) does not cover these
  DLLs; they ship as published by empira/Microsoft. If the owner later
  signs the whole staging tree, these files are included by
  `verify-package.ps1`'s required-entry list.

### NuGet restore in CI

- Both workflows already run `nuget restore` on `windows-latest` before
  MSBuild (`build.yml`, `ci.yaml`), and `packages.config` already existed
  (Newtonsoft.Json). Adding the pinned packages needs no workflow change:
  restore downloads them into `packages/`, MSBuild resolves the explicit
  HintPaths, CopyLocal puts the 11 DLLs in the build output.
- Offline behaviour: restore needs network on the CI runner (it already
  did for Newtonsoft). The shipped app itself is fully offline; PDF Tools
  make no network calls.
- Proof gates so a restore/packaging regression fails CI, not users:
  `scripts/package-release.ps1` throws if any of the 11 DLLs is missing
  from build output; `scripts/verify-package.ps1` requires all 11 DLLs +
  `LICENSES/PDFSHARP-MIT.txt` in the ZIP; the packaged `/selftest` checks
  the DLLs beside the exe and actually loads PDFsharp (creates a 1-page
  probe PDF in temp, reopens it, deletes it).

### APIs used (verified in the shipped 6.2.4 XML docs + by execution)

- Merge/extract/split/reorder: `PdfReader.Open(path, PdfDocumentOpenMode.Import)`,
  `PdfDocument.AddPage(page)`, `Save(path)`.
- Rotate: `PdfPage.Rotate` (multiple of 90, clockwise).
- Compress: `PdfDocument.Options.CompressContentStreams`,
  `NoCompression=false`, `FlateEncodeMode` BestSpeed/Default/BestCompression
  mapped to Fast/Balanced/Maximum. Honest limit: embedded JPEG images are
  not recompressed, so scanned PDFs may shrink little or grow slightly;
  the UI reports before/after sizes.
- Protect: `SecuritySettings.UserPassword`/`OwnerPassword` (same value) +
  `SecurityHandler.SetEncryptionToV5(true)` (AES-256, PDF 2.0 crypt filter).
- Remove password: open `PdfDocumentOpenMode.Modify` with the **owner**
  password, then `SecurityHandler.SetEncryptionToNoneAndResetPasswords()`.
  Verified by execution: a user-only password cannot open Modify mode
  ("To modify the document the owner password is required"), a wrong
  password throws `PdfReaderException`. No guessing/bypass is implemented;
  this is for the owner's own documents.
- Local functional proof (agent VM): the same API surface was compiled
  against the 6.2.4 Core netstandard2.0 assembly and run on .NET 8 —
  merge 3+2=5 pages, reorder widths 320,300 as ordered, rotate=90,
  compress at all three levels, AES-256 protect → reopen with password OK,
  no/wrong password throws, remove with owner password → unencrypted,
  remove with user password throws. The GDI net462 assembly itself cannot
  run on the Linux agent VM; its Windows runtime proof is the CI
  `/selftest` probe + owner Windows smoke test. No build is claimed.

## Safety rules in the implementation

- Originals are never modified or overwritten: every operation writes a
  new file, and an existing output name becomes a numbered copy
  (`PdfToolsHelper.UniquePath`), even if the user picked that name.
- Passwords are typed into a masked dialog, never logged/stored/shown.
  `AppLog` category `pdf` records operation, page count and sizes only.
- Reorder requires every page exactly once (typo cannot drop a page);
  extract/split/rotate selections are range-checked with beginner errors
  (`PdfPageSelection`, unit-tested).
- Encrypted inputs to merge/extract/etc. fail with a plain-language
  message telling the user to remove the password first.

## Remaining risks / honest limits

1. **Frozen upstream:** 6.2.4 gets no fixes. A future PDFsharp security
   issue would force the owner choice below.
2. **CI not yet run:** restore of the 9 new packages, MSBuild reference
   resolution (incl. the Logging.Abstractions binding redirect), CopyLocal,
   packaging, verify-package and `/selftest` probe are all pending the
   owner's push. Local evidence is Roslyn compile + the .NET 8 functional
   proof above, not an MSBuild/Windows run.
3. **Real-world PDFs:** object-stream/xref-stream, scanned, and
   producer-quirky PDFs need the Windows smoke test; PDFsharp 6 can import
   object-stream PDFs, but no claim is made for every producer.
4. Metadata editing and non-JPEG image extraction remain WAITING
   (not in this batch's scope).

## Owner options if this decision is ever revisited

1. **Stay on 6.2.4 MIT (current):** free, frozen, guards above.
2. **Buy the empira commercial license** and move to 6.5+/7.x: maintained,
   cost + license-key handling in code/build.
3. **Adopt AGPL** for the whole app: only if the owner wants the project
   itself under AGPL — a project-wide legal change, not a package update.
4. **Switch to a maintained MIT fork/alternative:** needs its own
   license/compatibility/packaging verification batch like this one.
5. **Drop the library** and return to the dependency-free subset:
   merge/split/rotate/reorder/compress/password disappear again.
