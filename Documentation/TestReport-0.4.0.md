# Merrill Converter - Test Report for Version 0.4.0

| | |
|---|---|
| Status | Version 0.4.0 is accepted by the project owner on 2026-12-31 and released on the same day (OP-186) |
| Date | 2026-12-31 |
| Basis | `Documentation/TestConcept.md`, section 7 |

A result is "passed" only when the test was executed on the commit named in
section 1 as the tested one; where a result comes from another build, the remark says so. "Open" means
not yet executed for this version. The reports of the earlier versions are
[TestReport-0.3.0.md](TestReport-0.3.0.md),
[TestReport-0.2.0.md](TestReport-0.2.0.md) and
[TestReport-0.1.0.md](TestReport-0.1.0.md).

## 1. Object of the test

| Item | Value |
|------|-------|
| Version | 0.4.0 |
| Released commit | `9d955d504ae7cb32edebaad2979aafa23b0b2b93` |
| Released package | `MerrillConverter-0.4.0-x64.msi`, 60,363,228 bytes, SHA-256 `bd52ef8ecf9f6c08f449edabc004b032f99ee6973d6e0cbdfd00d8ee02c128b9` |
| Tested commit | `f7414b1354b144299dc3ebe6afd033d28cff403b` |
| Tested package | `MerrillConverter-0.4.0-x64.msi`, 60,146,012 bytes, SHA-256 `e5cd0173dcac3ce13ff62a571c6399150f554b8a932c3ccfae62cff7841fb216` |
| Earlier test packages, replaced | Commit `4d72daa` (SHA-256 `2c3e2f0b6dd973525d70d25259573335bfaa0284292d28ac57c780ecde5364b7`) and commit `a29cece` (SHA-256 `ea906080e2efbd40e502936265b31e51b7579248afffbe20b0d0e377e987090d`) |
| Package for the test of the update | `MerrillConverter-0.5.0-x64.msi`, built from the tested commit, SHA-256 `3f979a3ac46acb81be9bc17fd8485e1387df13e8c3510a4327777f5dab523b05`; deleted after the test |
| Commit of the prototype that wrote the reference DNGs | `02b9f784ca1942d6204b7363befdba58fe5c9091` (reference DNGs of 2026-12-21, those of `ColorTable.X3F` of 2026-12-31) |

The program files of a package carry the commit in their product version. From the
tested commit to the released one only documents and help pages have changed (OP-185): the
released package has 10 files more, all of them pages and images of the help on the
Foveon sensor. By order of the project owner the tests were not repeated with it; only
the checks of the package without installation were (section 6).

## 2. Test environment

As for version 0.2.0 ([TestReport-0.2.0.md](TestReport-0.2.0.md), section 2).

## 3. Automated tests

Release version, with all 28 X3F files and the reference DNGs. Executed shortly before
the tested commit, with the same source code:

| Tests | Passed | Failed | Skipped |
|-------|--------|--------|---------|
| 1320, of them application 270, library 1050 | 1320 | 0 | 0 |

The pipeline of the commit on the build server passed as well: 974 tests without files,
the MSI package, and the file tests with the 7 files of the repository (60 passed, 54
skipped, because the reference DNGs are not in the repository and the computer has two
processors only).

In an earlier run on the build server TC-F-13 had failed: a run ended 6.5 s after the
cancel instead of within 2 s, because the whole DNG file was brought to the disk at
once. Corrected with the tested commit; there the run ended after 0.7 s.

## 4. Review of the changes

The changes since version 0.3.0 were reviewed on 2026-12-31, before the commit
`4d72daa`. All findings are corrected (OP-181 of the concept, WP-17.8 of the
implementation plan).

Not reviewed separately are the changes made afterwards: the blue tone adjustment only
in the colour mode Neutral (commit `a29cece`) and the writing of the DNG file in parts
(commit `f7414b1`). Both are covered by automated tests, among them TC-U-117 and
TC-U-118.

## 5. Inspections

Executed on 2026-12-31 on the tested commit and on the installed package.

| ID | Result | Remark |
|----|--------|--------|
| TC-I-01, TC-I-02 | Passed | |
| TC-I-03 | Passed | The tested package contains the same 419 file names as that of version 0.3.0, the released one also the 10 new files of the help; the only third-party components are the .NET runtime packs 10.0.15 |
| TC-I-04 | Passed | |
| TC-I-05 | Passed | 3.9 % of the substantial lines of the product also stand in the prototype; the longest common run has 8 lines |
| TC-I-06 to TC-I-08 | Passed | |
| TC-I-09 | Passed | Tested commit: 6 pages in each language with the same structure; the new section on the choice of the colour profile is in both. Released commit: also the page on the Foveon sensor, in both languages, with images from the package only; read by the project owner on 2026-12-31 |
| TC-I-10 | Passed | |
| TC-I-11 | Passed | Measured again: 512 to 543 MiB |
| TC-I-12 | Passed | Judged for 0.1.0; the images are unchanged |
| TC-I-13 | Passed | The derived images, generated again, are identical to those of the repository |

## 6. Installer tests

| Test | Result | Remark |
|------|--------|--------|
| Checks of the package without installation | Passed | 15 of 15 checks of `tools/Test-Installer.ps1`, with the tested and with the released package |
| `tools/Test-Installer.ps1`, complete | Passed | 165 of 165 checks, silent, for the current user, with the packages 0.4.0 and 0.5.0 of section 1 |
| Update from 0.3.0 to 0.4.0 | Passed | 164 of 165 checks of `tools/Test-Installer.ps1`, silent, for the current user, with the released package of 0.3.0. The failed check concerns the numbers of the headings on the licence page of the old package, which exist only since 0.4.0 |
| Replacing the earlier test package | Passed | Silent, for the current user; the settings file is unchanged; the installed application starts, shows its window and ends with exit code 0 |
| Installation with the dialogs for the current user, licence page | Passed | By the project owner on 2026-12-31 with the package of commit `4d72daa`; the installer has not changed since. It covers a part of TC-S-01 and TC-S-03 |
| TC-S-01 to TC-S-09, the rest | Omitted | Order of the project owner of 2026-12-31 (OP-184). Not tested therefore: installation and update for all users, the dialogs apart from the installation named above, the operation without a network |

## 7. Manual tests of the main window

| ID | Result | Remark |
|----|--------|--------|
| TC-M-02, TC-M-05, TC-M-06, TC-M-08, TC-M-12, TC-M-15, TC-M-16 | Passed | By the project owner on 2026-12-31. Version 0.4.0 changes what they test: adding of files, cancel, the reading of the shot data, "Show DNG" and "Open", a new message, help pages |
| TC-M-01, TC-M-03, TC-M-04, TC-M-07, TC-M-09, TC-M-10, TC-M-11, TC-M-13, TC-M-14 | Omitted | Order of the project owner of 2026-12-31 (OP-184). They were passed with version 0.2.0 or 0.1.0; the main window has changed since |

## 8. Acceptance checks

The DNG files were written by the measuring program from the tested commit: the
7 files of the acceptance test set, once with the options of a fresh installation and
once with every switch of the image processing reversed.

| ID | Result | Remark |
|----|--------|--------|
| TC-A-01 | Passed | `dng_validate` reports no error and no warning for the 14 DNG files |
| TC-A-02 | Passed | Exit code 0 of the Adobe DNG Converter for the same files. All 14 rendered images are complete and upright; they were looked at by the developer in reduced size |
| TC-A-03 | Passed | By the project owner on 2026-12-31, with the images in `Output/Standard-0.4.0` on the development computer; section 8.2 |
| TC-A-04 | Recorded | Section 8.1 |
| TC-A-05 | Passed | Section 8.1 |
| TC-A-06 | Passed | The repository contains the 7 X3F files with the recorded SHA-256 checksums, no other X3F file and no DNG file |
| TC-A-07, TC-A-08 | Passed | Kept from version 0.2.0, judged by the project owner on 2026-12-30. The layer values are those of the reference DNGs as before (TC-F-02, TC-F-03, TC-F-17) |
| TC-A-09 | Passed | `dng_validate` as in TC-A-01. The judgement of the shots in the colour mode Neutral is kept from version 0.2.0. Colour chart, measured with the build of commit `a29cece`: mean of the 24 patches 2.5, cyan 2.4, second cyan 2.1 (CIEDE2000) |
| TC-A-10 | Passed | `dng_validate` as in TC-A-01. The rendering of the four profiles and the check in Lightroom by the project owner on 2026-12-31 were carried out with a build before commit `4d72daa`. Since then another profile applies to shots that are not in the colour mode Neutral; the project owner checked such a file (`SDIM0555.X3F`) of the tested commit in Lightroom on the same day |

### 8.1 Times

Options of a fresh installation, each file in a process of its own, one conversion
at a time; mean of two measurements. The times of the prototype are those of
2026-12-29.

| File | Conversion | Colour noise reduction, product | Colour noise reduction, prototype | Ratio |
|------|-----------|--------|-----------|-------|
| `SDIM0555.X3F` (DP1 Merrill) | 4.70 s | 2.96 s | 7.80 s | 0.38 |
| `DP2M1726.X3F` (DP2 Merrill) | 4.58 s | 2.86 s | 7.69 s | 0.37 |
| `DP2M5265.X3F` (DP2 Merrill) | 4.77 s | 2.99 s | 7.59 s | 0.39 |
| `SDIM0076.X3F` (DP2 Merrill) | 4.84 s | 2.99 s | 7.59 s | 0.39 |
| `SDIM1223.X3F` (DP2 Merrill) | 5.03 s | 3.22 s | 7.32 s | 0.44 |
| `_P3M9383.X3F` (DP3 Merrill) | 4.60 s | 2.92 s | 6.99 s | 0.42 |
| `SDIM0042.X3F` (SD1 Merrill) | 4.87 s | 3.09 s | 7.25 s | 0.43 |

A run with all 7 files, 4 at the same time, takes 20.6 s. Its DNG files are
identical to those converted one at a time.

### 8.2 Change of the images against version 0.3.0

Adobe's rendering with the options of a fresh installation, mean difference in steps of
255 at a size of 600 x 400 pixels:

| File | Colour mode | 0.4.0 to 0.3.0 | 0.4.0 to the camera image | 0.3.0 to the camera image |
|------|-------------|------|------|------|
| `DP2M1726.X3F`, `DP2M5265.X3F`, `SDIM1223.X3F` | Neutral | 0.00 | 2.01, 3.06, 1.55 | 2.01, 3.06, 1.55 |
| `SDIM0076.X3F` | Standard | 0.03 | 2.86 | 2.86 |
| `_P3M9383.X3F` | Standard | 0.30 | 3.35 | 3.25 |
| `SDIM0042.X3F` | Standard | 0.13 | 6.96 | 6.97 |
| `SDIM0555.X3F` | Vivid | 0.95 | 10.95 | 10.93 |

The three files in Neutral are rendered as before. In the others the blue tone
adjustment no longer acts (OP-183). The sky of `SDIM0555.X3F` changes visibly, that of
`_P3M9383.X3F` slightly.

## 9. Open points and acceptance

No test is open. The project owner carried out the visual comparison, the check in
Lightroom and the manual tests of section 7 on 2026-12-31. The other manual tests and the
rest of the installer tests are omitted for 0.4.0 (OP-184).

The project owner has **accepted version 0.4.0 on 2026-12-31** (OP-186), with the
released commit and package of section 1. The release has the tag `v0.4.0`, on a commit
that differs from the released commit of the product only in documents.
