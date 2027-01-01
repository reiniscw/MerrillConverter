# Merrill Converter - Test Report for Version 0.2.0

| | |
|---|---|
| Status | Complete. Version 0.2.0 is released (OP-168) and accepted (OP-170, section 9) |
| Date | 2026-12-30 |
| Basis | `Documentation/TestConcept.md`, section 7 |

A result is "passed" only when the test was executed on the commit named in
section 1; where a result comes from an earlier build, the remark says so. "Open"
means not yet executed. The results of the project owner were given after the
release, on 2026-12-30, as one statement for all of them ("everything is in
order"), without remarks on single tests. The report of version 0.1.0 is
[TestReport-0.1.0.md](TestReport-0.1.0.md).

## 1. Object of the test

| Item | Value |
|------|-------|
| Version | 0.2.0 |
| Commit of the product | `ca64feb87f4b5f13f6401466e33c2546d4afff71` |
| Package of the release | `MerrillConverter-0.2.0-x64.msi`, 60,129,628 bytes, SHA-256 `2778a15572d62ba7cca97c239ef0d904701460208a69fadd82a585de92f913ff` |
| Package for the test of the update | `MerrillConverter-0.3.0-x64.msi`, built from the same commit, SHA-256 `4e0d2b9efb38d0e24dc8664c65bb53ac1691ed9709d0c349bbf7a4a0024a2e84` |
| Commit of the prototype that wrote the reference DNGs | `02b9f784ca1942d6204b7363befdba58fe5c9091` (reference DNGs of 2026-12-21) |

The program files of the package carry the commit in their product version. The
conversion library of the package is identical, byte for byte, to the tested one.

## 2. Test environment

| Item | Value |
|------|-------|
| Processor | Intel Core i5-7500T, 2.70 GHz, 4 logical processors |
| Memory | 31.8 GiB |
| Windows | Windows 11 Pro 26H2, build 26300, 64 bit |
| .NET | runtime 10.0.15 |
| `dng_validate` | 1.7.1 (build 2835), 64 bit |
| Adobe DNG Converter | 19.1 |

## 3. Automated tests

Release version, with the real X3F files and the reference DNGs:

| Tests | Passed | Failed | Skipped |
|-------|--------|--------|---------|
| 1182, of them application 212, library 970 | 1182 | 0 | 0 |

## 4. Review of the changes

Before the release, code, tests and documents were reviewed by two reviewers that
had not written them (Claude, as agents of their own). No finding blocked the
release. Corrected before the commit of section 1:

| Finding | Correction |
|---------|------------|
| Going quickly through the file list started to read every file on the way, up to 11 at the same time, with up to 1.1 GB of memory | Preview and histogram wait 150 ms; reading the raw image ends within 1 MB after a new selection; TC-U-101 extended |
| Removing several selected files read files that were about to go | Selections during the removal are ignored; TC-U-101 extended |
| A damaged image size could demand 4 GB of memory on a mere click | The size is checked against the length of the compressed data; test added |
| Screen readers did not find the histogram | Name and description added; test added |
| The help said that the camera image does not show the colour mode, which section 14.4 of the concept refutes | Help and concept corrected |
| SRS appendix C did not state that colours without a shift stay unchanged | Stated |
| Several places of the documents were out of date | Corrected |

## 5. Inspections

| ID | Result | Remark |
|----|--------|--------|
| TC-I-01, TC-I-02 | Passed | |
| TC-I-03 | Passed | Judged with the content of the MSI package; the only third-party components are the .NET runtime packs |
| TC-I-04 | Passed | |
| TC-I-05 | Passed | 4.7 % of the substantial lines of the product also stand in the prototype; the longest common run has 7 lines, in the files new or changed since 0.1.0 2 lines. Compared after the release |
| TC-I-06 to TC-I-08 | Passed | |
| TC-I-09 | Passed | 6 pages in each language; ten options, preview and histogram |
| TC-I-10 | Passed | |
| TC-I-11 | Passed | Measured again: 511 to 544 MiB |
| TC-I-12 | Passed | Judged for 0.1.0; the images are unchanged |
| TC-I-13 | Passed | The derived images, generated again, are identical to those of the repository |

## 6. Installer tests

| Test | Result | Remark |
|------|--------|--------|
| Content of the package | Passed | Unpacked with `msiexec /a`: program, .NET runtime, help pages, licence files; the unpacked program starts, shows its window and ends with exit code 0 |
| `tools/Test-Installer.ps1` | Passed | 163 of 163 checks, silent, for the current user, with the packages 0.2.0 and 0.3.0 of section 1. Executed after the release |
| Update from 0.1.0 to 0.2.0 | Passed | With the accepted package of 0.1.0, silent, for the current user, executed after the release: one entry is left, the settings file is unchanged; the program shows the settings of 0.1.0, the luminance noise reduction on and the blue tone adjustment off. The update of an installation for all users was not tested |
| TC-S-01 to TC-S-09 | Omitted | Decision of the project owner of 2026-12-30 (OP-169). Not tested therefore: installation and update for all users, the dialogs, the operation without a network |

## 7. Manual tests of the main window

Judged by the project owner on 2026-12-30 (A-31):

| ID | Result | Remark |
|----|--------|--------|
| TC-M-15 | Passed | Preview, histogram and file list |
| TC-M-01, TC-M-03, TC-M-05, TC-M-10, TC-M-11 | Passed | Repeated because of the changes of the main window |
| The other manual tests | Passed | Kept from version 0.1.0 |

In addition, before the release, the window was rendered with the real files in the sizes 1040 x
680 and 760 x 620, in German and English, light and dark, and looked at by the
developer: all parts are visible, nothing is cut off.

## 8. Acceptance checks

| ID | Result | Remark |
|----|--------|--------|
| TC-A-01 | Passed | `dng_validate` reports no error and no warning for 54 DNG files: all 27 test files with the default options and with the blue tone adjustment. They were written shortly before the commit; those of the 7 files of the acceptance test set, written again with the commit, are identical, byte for byte |
| TC-A-02 | Passed | Exit code 0 of the Adobe DNG Converter for the same files. All 54 rendered images are complete and upright; they were looked at after the release, in reduced size |
| TC-A-03 | Passed | Judged by the project owner on 2026-12-30 |
| TC-A-04 | Recorded | Section 8.1 |
| TC-A-05 | Passed | Section 8.1 |
| TC-A-06 | Passed in part | The 7 files on the development computer have the recorded SHA-256 checksums; the repository contains no X3F file and no DNG file. The download into an empty folder is not executed: the server raw.pixls.us did not answer on 2026-12-30, last tried after the release |
| TC-A-07 | Passed | Judged by the project owner on 2026-12-30. Images of all 27 files in `Output/Helligkeitsrauschen` on the development computer |
| TC-A-08 | Passed | Judged by the project owner on 2026-12-30. Images of 5 files in `Output/AdobeRgb` |
| TC-A-09 | Passed | `dng_validate` as in TC-A-01. Judged by the project owner on 2026-12-30; images of all 27 files in `Output/Blautoene`. The rendering of 4 files by Adobe is identical, pixel for pixel, to that of the trial with which the values were chosen |

### 8.1 Times

Options of a fresh installation, each file in a process of its own, one conversion
at a time; mean of two measurements, made shortly before the commit with the same image
processing. The times of the prototype are those of 2026-12-29.

| File | Conversion | Colour noise reduction, product | Colour noise reduction, prototype | Ratio |
|------|-----------|--------|-----------|-------|
| `SDIM0555.X3F` (DP1 Merrill) | 5.09 s | 3.24 s | 7.80 s | 0.41 |
| `DP2M1726.X3F` (DP2 Merrill) | 4.74 s | 2.90 s | 7.69 s | 0.38 |
| `DP2M5265.X3F` (DP2 Merrill) | 4.94 s | 3.09 s | 7.59 s | 0.41 |
| `SDIM0076.X3F` (DP2 Merrill) | 5.01 s | 3.08 s | 7.59 s | 0.41 |
| `SDIM1223.X3F` (DP2 Merrill) | 4.87 s | 3.01 s | 7.32 s | 0.41 |
| `_P3M9383.X3F` (DP3 Merrill) | 5.01 s | 3.27 s | 6.99 s | 0.47 |
| `SDIM0042.X3F` (SD1 Merrill) | 5.14 s | 3.27 s | 7.25 s | 0.45 |

A run with all 7 files, 4 at the same time, takes 21.4 s. Its DNG files are
identical to those converted one at a time.

## 9. Open points and acceptance

One point is open: the download of the test files into an empty folder (part of
TC-A-06), as soon as the server answers. It does not concern the program.

No defect of the product is known. A defect found later leads to a version 0.2.1.

The project owner has **accepted version 0.2.0 on 2026-12-30** (OP-170), with the
commit and the package of section 1.
