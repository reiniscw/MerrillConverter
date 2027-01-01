# Merrill Converter - Test Report for Version 0.5.0

| | |
|---|---|
| Status | Version 0.5.0 is accepted by the project owner on 2027-01-01 and released on the same day (OP-200) |
| Date | 2027-01-01 |
| Basis | `Documentation/TestConcept.md`, section 7 |

"Omitted" means not executed for this version by decision of the project owner. Where a result comes from another
build or is kept from an earlier version, the remark says so. The reports of the
earlier versions are [TestReport-0.4.1.md](TestReport-0.4.1.md),
[TestReport-0.4.0.md](TestReport-0.4.0.md), [TestReport-0.3.0.md](TestReport-0.3.0.md),
[TestReport-0.2.0.md](TestReport-0.2.0.md) and [TestReport-0.1.0.md](TestReport-0.1.0.md).

## 1. Object of the test

| Item | Value |
|------|-------|
| Version | 0.5.0 |
| Commit of the product | `8e008df4e2a1257461040eb1fd4764d10a2641e0` |
| Package | `MerrillConverter-0.5.0-x64.msi`, 60,404,200 bytes, SHA-256 `7c1bf46bf5c55b9b6fe06fabe48caf69457c586ff03247f20e449628fa6c9437` |
| Test package tried by the project owner | `MerrillConverter-0.4.2-x64.msi`, built from the commit `b4cb4b50682de13ac6cedeb8d2e8dab9f7937eae`, 60,387,816 bytes, SHA-256 `a5498f42a076fe7a7315ff8eaac2d9c7c200a5ce1785a4f2f35a08f9307843dd`. The number 0.4.2 was used for this test only |
| Commit of the prototype that wrote the reference DNGs | `02b9f784ca1942d6204b7363befdba58fe5c9091` |

The two packages contain the same 430 file names. The five files that the build of the
application makes and ten help pages differ: version 0.5.0 contains the corrections of
section 4 in addition.

## 2. Test environment

As for version 0.2.0 ([TestReport-0.2.0.md](TestReport-0.2.0.md), section 2).

## 3. Automated tests

Release version, with all 28 X3F files and the reference DNGs. Executed on 2027-01-01
with the source code of the commit of section 1:

| Tests | Passed | Failed | Skipped |
|-------|--------|--------|---------|
| 1419, of them application 348, library 1071 | 1419 | 0 | 0 |

The pipeline on the build server runs the same tests, without the comparisons with the
reference DNGs, for the commit that gets the tag; the release is made after it has passed.
Its first run on 2027-01-01 failed in one case of TC-U-126: the test opened a window wider
than the small screen of the server, and the application made it smaller, as SRS-UI-024
demands. The test, not the product, was corrected; the failure and the correction were
reproduced on the development computer with a window limited to 1024.

## 4. Review of the changes

The version corrects the findings of the review of software and user interface of
2026-12-31 (OP-190 to OP-197). On 2027-01-01 two review agents that had not written them
read all changes since version 0.4.1. They found no crash, no loss of data and no error in
the installer. The findings were corrected before the package of section 1 was built
(OP-199):

| Finding | Test |
|---------|------|
| A letter without Alt called a command when the focus was on an option: "l" emptied the list, "a" started a run | TC-U-126 |
| In a narrow window the letters for Alt of four commands had no effect | TC-U-126 |
| Esc, still held after it had closed the large preview or a question, cancelled the run | TC-U-126 |
| The result column did not fill the list after the user had changed another column | TC-U-125 |
| The taskbar flashed although another window of the application was active | No automated test |
| The large preview did not show the middle of an image that was read after the choice of the actual size; long explanations were not wrapped there | TC-U-132 |
| Entries of damaged camera data that share one long list could use much memory | TC-U-121 |
| An exception of a handler at the start of a file could keep the run from ending | TC-U-76 |
| The help did not describe skipped files, a missing border correction, the collective message and the licence page as they are | Inspection |

The corrections themselves were not reviewed again. Three suspicions were not proven and
are left: a directory on which a drive is mounted may be treated like a link, signing out
of Windows while the question about closing is open may end with an exception, and
irregular grids of calibration sets, of which no real file is known, may not be handled.

## 5. Inspections

Executed on 2027-01-01: TC-I-03, TC-I-05, TC-I-07 to TC-I-09 and TC-I-13 on the commit and on
the content of the package of section 1, the others on the commit `ac3f818`. The corrections
after it added no component and no access to files or to the network.

| ID | Result | Remark |
|----|--------|--------|
| TC-I-01, TC-I-02 | Passed | |
| TC-I-03 | Passed | 430 files, one more than in version 0.4.0: `DISCLAIMER.txt`; the only third-party components are the .NET runtime packs 10.0.15 |
| TC-I-04 | Passed | The encoders are unchanged since version 0.4.0 |
| TC-I-05 | Passed | 3.5 % of the substantial lines of the product also stand in the prototype; the longest common run has 8 lines |
| TC-I-06 to TC-I-08 | Passed | |
| TC-I-09 | Passed | 7 pages in each language with the same structure; no link leads nowhere |
| TC-I-10 | Passed | |
| TC-I-11 | Passed | 511 to 545 MiB, measured with the commit `ac3f818`; the steps of the conversion have not changed since |
| TC-I-12 | Passed | Judged for 0.1.0, the image of the packaging chosen on 2026-12-31 (OP-187); the images are unchanged |
| TC-I-13 | Passed | The derived images, generated again, are identical to those of the repository |

## 6. Installer tests

| Test | Result | Remark |
|------|--------|--------|
| Checks of the package without installation | Passed | 16 of 16 checks of `tools/Test-Installer.ps1` |
| Installation of the test package over version 0.4.1, for the current user | Passed | By the project owner on 2027-01-01 with the test package of section 1. Afterwards one product and one entry in the list of installed apps, all 430 files; version 0.4.1 is replaced |
| `tools/Test-Installer.ps1`, complete, 0.5.0 and an update to 0.6.0 | Passed | 172 of 172 checks on 2027-01-01. The package 0.6.0 was built from the same commit for this test only and has been deleted |
| `tools/Test-Installer.ps1`, complete, 0.4.1 and the update to 0.5.0 | Passed | 162 checks passed, 10 failed. All 10 concern the older package 0.4.1, which does not have the notice on warranty and liability and its licence files yet (OP-189); every check of 0.5.0 and of the update passed |
| Installation of 0.5.0 for the current user after the tests | Passed | 430 files, one product; the settings of the project owner are unchanged. It was a fresh installation, because the test package had been removed before |
| TC-S-01 to TC-S-09, the rest | Omitted | OP-200. Not tried with this version are therefore the dialogs of the installer and the installation for all users |

## 7. Manual tests of the main window

The project owner installed and used the test package of section 1 on 2027-01-01 and found
everything in order. Which test cases this covers is not recorded; no single test case
is therefore counted as passed. The corrections of section 4 were made after it.
By decision of the project owner the manual tests are omitted for this version (OP-200).

| ID | Result | Remark |
|----|--------|--------|
| TC-M-01, TC-M-02, TC-M-05, TC-M-06, TC-M-07, TC-M-08, TC-M-10, TC-M-11, TC-M-14, TC-M-16 | Omitted | Version 0.5.0 changes what they test: the whole main window, its messages, the run, the stored settings and the large preview |
| TC-M-03, TC-M-04, TC-M-09, TC-M-12, TC-M-13, TC-M-15 | Omitted | Passed with an earlier version; what they test is hardly changed, apart from its place in the window |

Not tried on a real computer as far as recorded: signing out of Windows during a run
(SRS-UI-044), the sleep mode during a long run (SRS-JOB-024) and a screen reader
(SRS-UI-055).

## 8. Acceptance checks

The DNG files were written by the measuring program with the source code of the commit
`ac3f818`: the 7 files of the acceptance test set, once with the options of a fresh
installation and once with every switch of the image processing reversed. The commit of
section 1 writes the same 14 files, byte for byte; the results below therefore hold for it.
The times of section 8.1 were not measured again.

They were compared with the DNG files of the acceptance of version 0.4.0. Of the 14 files
12 differ in one byte only, the version number of the software. The two of
`SDIM1223.X3F` contain the metering mode as well (OP-196). Adobe's rendering of all 14 is
identical to that of version 0.4.0, byte for byte. The judgements of the images made for the
earlier versions therefore hold for this one.

| ID | Result | Remark |
|----|--------|--------|
| TC-A-01 | Passed | `dng_validate` reports no error and no warning for the 14 DNG files |
| TC-A-02 | Passed | Exit code 0 of the Adobe DNG Converter for the 14 files; the rendered images are those looked at for version 0.4.0 |
| TC-A-03 | Passed | Kept from version 0.4.0, judged by the project owner on 2026-12-31; the images are identical |
| TC-A-04 | Recorded | Section 8.1 |
| TC-A-05 | Passed | Section 8.1 |
| TC-A-06 | Passed | The repository contains the 7 X3F files, no other X3F file and no DNG file; TC-F-24 checks their SHA-256 checksums |
| TC-A-07 to TC-A-10 | Passed | `dng_validate` as in TC-A-01; the rest kept from versions 0.2.0 and 0.4.0 |

### 8.1 Times

Options of a fresh installation, each file in a process of its own, one conversion
at a time; mean of two measurements. The times of the prototype are those of
2026-12-29.

| File | Conversion | Colour noise reduction, product | Colour noise reduction, prototype | Ratio |
|------|-----------|--------|-----------|-------|
| `SDIM0555.X3F` (DP1 Merrill) | 4.21 s | 2.80 s | 7.80 s | 0.36 |
| `DP2M1726.X3F` (DP2 Merrill) | 4.30 s | 2.73 s | 7.69 s | 0.36 |
| `DP2M5265.X3F` (DP2 Merrill) | 4.82 s | 3.09 s | 7.59 s | 0.41 |
| `SDIM0076.X3F` (DP2 Merrill) | 4.79 s | 3.02 s | 7.59 s | 0.40 |
| `SDIM1223.X3F` (DP2 Merrill) | 4.95 s | 3.25 s | 7.32 s | 0.44 |
| `_P3M9383.X3F` (DP3 Merrill) | 4.37 s | 2.89 s | 6.99 s | 0.41 |
| `SDIM0042.X3F` (SD1 Merrill) | 4.53 s | 3.06 s | 7.25 s | 0.42 |

A run with all 7 files, 4 at the same time, takes 20.5 s. Its DNG files are
identical to those converted one at a time.

## 9. Open points and acceptance

No test is open. The manual tests of section 7 and the installer tests TC-S-01 to TC-S-09
are omitted for 0.5.0 (OP-200).

The project owner has **accepted version 0.5.0 on 2027-01-01** (OP-200), with the commit
and the package of section 1. The release has the tag `v0.5.0`, on a commit that differs
from the commit of the product only in documents and in the test named in section 3.
