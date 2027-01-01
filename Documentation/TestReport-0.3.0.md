# Merrill Converter - Test Report for Version 0.3.0

| | |
|---|---|
| Status | Version 0.3.0 is released (OP-176) and accepted (OP-177) by the project owner on 2026-12-30 |
| Date | 2026-12-30 |
| Basis | `Documentation/TestConcept.md`, section 7 |

A result is "passed" only when the test was executed on the commit named in
section 1; where a result comes from another build, the remark says so. The first
package of section 1 was built before the review of section 4; the second one contains
the corrections of that review. "Open" means not yet executed for this version. The
reports of the earlier versions are
[TestReport-0.2.0.md](TestReport-0.2.0.md) and
[TestReport-0.1.0.md](TestReport-0.1.0.md).

## 1. Object of the test

| Item | Value |
|------|-------|
| Version | 0.3.0 |
| Commit of the product | `89d9cadb234dd69a049699fdf109a8cab41ca85d` |
| Package of the release, used for the tests | `MerrillConverter-0.3.0-x64.msi`, 60,133,724 bytes, SHA-256 `e73d047201ae891e88986b51f436a108d8fa5267839e15d729ee778b14d56f66` |
| First package, replaced | Commit `a3216c0efae6709d9bc6efc3bc491db1c270fe13`, `MerrillConverter-0.3.0-x64.msi`, 60,133,724 bytes, SHA-256 `c784c85e235c4518b5a2fc3b8e895b0e344848ac5bf86e50fcd6e51550f82333` |
| Package for the test of the update | `MerrillConverter-0.4.0-x64.msi`, built from commit `a7c7aed`, which differs from the commit of the product only in this report, SHA-256 `7dd8dd38d6e466581e053025742cdbf97d0fb3700dd1e576c5a5be7da1428846` |
| Commit of the prototype that wrote the reference DNGs | `02b9f784ca1942d6204b7363befdba58fe5c9091` (reference DNGs of 2026-12-21) |

The program files of a package carry the commit in their product version.

## 2. Test environment

As for version 0.2.0 ([TestReport-0.2.0.md](TestReport-0.2.0.md), section 2).

## 3. Automated tests

Release version, with the real X3F files and the reference DNGs. Executed shortly
before the commit, with the same source code:

| Tests | Passed | Failed | Skipped |
|-------|--------|--------|---------|
| 1229, of them application 257, library 972 | 1229 | 0 | 0 |

## 4. Review of the changes

The changes since version 0.2.0 were reviewed on 2026-12-30 by two reviewers that
had not written them (Claude, as agents of their own), one for the code and one for
the documents. No finding concerns the image processing. Corrected after the first
package:

| Finding | Correction |
|---------|------------|
| When the run ended while the question about closing was open, the window stayed open after a yes, and the next run closed the application at its end without asking. The defect is also in version 0.2.0 | Corrected; TC-U-86 extended |
| A minimised large preview could not be brought back from the main window | The command restores it; TC-U-109 extended |
| After the large preview had changed the selection, the arrow keys went on from the old row of the file list | The keyboard focus follows the selection when the large preview closes; TC-U-109 extended |
| Every step in the large preview read the shot data twice | Read once; TC-U-109 extended |
| TC-U-107 and TC-U-109 did not check all that the test concept demands | Tests added: shown windows, all rotations in both colour spaces, an existing target file |
| Files with the same target file in separate runs: with "overwrite" the later run replaces the DNG file, and the other file still shows "converted" | As specified; described in the help |
| 16 further findings on documents and help pages that were out of date or not exact | Corrected |

The new tests of TC-U-86 and TC-U-109 fail with the program before the correction.

Tried out and in order: paths with 342 characters and the root of a drive in
Explorer.

Not corrected: "Show DNG file" and "Open" access the directory in the thread of the
window. When a network drive does not answer, the window can stand still until
Windows gives up.

## 5. Inspections

Executed on the commit of the first package, TC-I-11 with the corrections of section 4.
The corrections change two source files of the application and add no reference, no file access and no call of Windows.

| ID | Result | Remark |
|----|--------|--------|
| TC-I-01, TC-I-02 | Passed | |
| TC-I-03 | Passed | The package contains the same 419 file names as that of version 0.2.0; the only third-party components are the .NET runtime packs |
| TC-I-04 | Passed | |
| TC-I-05 | Passed | 4.0 % of the substantial lines of the product also stand in the prototype; the longest common run has 8 lines |
| TC-I-06 to TC-I-08 | Passed | |
| TC-I-09 | Passed | 6 pages in each language; the links were checked again after the corrections |
| TC-I-10 | Passed | |
| TC-I-11 | Passed | Measured again: 505 to 545 MiB |
| TC-I-12 | Passed | Judged for 0.1.0; the images are unchanged |
| TC-I-13 | Passed | The derived images, generated again, are identical to those of the repository |

## 6. Installer tests

| Test | Result | Remark |
|------|--------|--------|
| Checks of the package without installation | Passed | 14 of 14 checks of `tools/Test-Installer.ps1`; the package contains the published files and the licence files. The unpacked program starts, shows its window and ends with exit code 0 |
| Update from 0.2.0 to 0.3.0 | Passed | 163 of 163 checks of `tools/Test-Installer.ps1`, silent, for the current user, with the released package of 0.2.0 and the package for the tests. The project owner had also carried out this update with the first package. The update of an installation for all users was not tested |
| Replacing the first package by the package for the tests | Passed | Silent, for the current user: the first package was uninstalled without leftovers, the second installed; the 419 installed files are those of the package, the settings file is unchanged |
| `tools/Test-Installer.ps1`, complete | Passed | 163 of 163 checks, silent, for the current user, with the packages 0.3.0 and 0.4.0 of section 1 |
| TC-S-01 to TC-S-09 | Omitted | Order of the project owner of 2026-12-30 (OP-176). Not tested therefore: installation and update for all users, the dialogs, the operation without a network |

## 7. Manual tests of the main window

| ID | Result | Remark |
|----|--------|--------|
| TC-M-16 | Passed | Judged by the project owner on 2026-12-30 with the first package (A-39). The parts on the large preview that the review changed were repeated by the project owner on 2026-12-30 with the package for the tests: in order |
| The other manual tests | Omitted | Order of the project owner of 2026-12-30 (OP-176). They were passed with version 0.2.0 or 0.1.0; the main window has changed since |

In addition, before the commit, the window was rendered with real files in the
sizes 1040 x 680 and 760 x 620, in German and English, light and dark, and looked
at by the developer.

## 8. Acceptance checks

| ID | Result | Remark |
|----|--------|--------|
| TC-A-01 | Passed | `dng_validate` reports no error and no warning for the 14 DNG files, written by the measuring program with the corrections of section 4 |
| TC-A-02 | Passed | Exit code 0 of the Adobe DNG Converter for the same files. All 14 rendered images are complete and upright; they were looked at by the developer in reduced size |
| TC-A-03 | Passed | Judged by the project owner on 2026-12-30 (A-37). Images in `Output/Standard-0.3.0` on the development computer, made before the commit; the conversion has not changed since |
| TC-A-04 | Recorded | Section 8.1 |
| TC-A-05 | Passed | Section 8.1 |
| TC-A-06 | Passed in part | The 7 files on the development computer have the recorded SHA-256 checksums; the repository contains no X3F file and no DNG file. The download into an empty folder is open |
| TC-A-07 to TC-A-09 | Passed | Kept from version 0.2.0, judged by the project owner on 2026-12-30: the image processing is unchanged. The DNG files of the acceptance test set, written with the same options, differ from those of version 0.2.0 in one byte, the version number. `dng_validate` as in TC-A-01 |

### 8.1 Times

Options of a fresh installation, each file in a process of its own, one conversion
at a time; mean of two measurements. The times of the prototype are those of
2026-12-29.

| File | Conversion | Colour noise reduction, product | Colour noise reduction, prototype | Ratio |
|------|-----------|--------|-----------|-------|
| `SDIM0555.X3F` (DP1 Merrill) | 4.70 s | 2.99 s | 7.80 s | 0.38 |
| `DP2M1726.X3F` (DP2 Merrill) | 4.53 s | 2.77 s | 7.69 s | 0.36 |
| `DP2M5265.X3F` (DP2 Merrill) | 4.62 s | 2.91 s | 7.59 s | 0.38 |
| `SDIM0076.X3F` (DP2 Merrill) | 4.63 s | 2.84 s | 7.59 s | 0.37 |
| `SDIM1223.X3F` (DP2 Merrill) | 4.73 s | 3.00 s | 7.32 s | 0.41 |
| `_P3M9383.X3F` (DP3 Merrill) | 4.66 s | 3.03 s | 6.99 s | 0.43 |
| `SDIM0042.X3F` (SD1 Merrill) | 4.63 s | 2.93 s | 7.25 s | 0.40 |

A run with all 7 files, 4 at the same time, takes 19.7 s. Its DNG files are
identical to those converted one at a time.

## 9. Open points and acceptance

* The download of the test files into an empty folder (part of TC-A-06). It does not
  concern the program.
* The behaviour with a network drive that does not answer (section 4).

The project owner has **accepted version 0.3.0 on 2026-12-30** (OP-177), with the
commit and the package of section 1. The release has the tag `v0.3.0` on commit
`b4d4923`, which differs from the commit of the product only in documents and in one
test: the test of the parallel conversions no longer depends on the time, because it
had failed on the build server with two processors.
