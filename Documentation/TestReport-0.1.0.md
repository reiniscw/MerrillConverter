# Merrill Converter - Test Report for Version 0.1.0

| | |
|---|---|
| Status | Complete. Version 0.1.0 is accepted (section 9) |
| Date | 2026-12-30 |
| Basis | `Documentation/TestConcept.md`, section 7 |

A result is "passed" only when the test was executed on the commit named in
section 1; the manual tests are an exception, explained in section 6. "Open"
means not yet executed. Two exceptions are decided for 0.1.0: the installer tests
of section 5 (OP-148) and the download of TC-A-06 (OP-155).

## 1. Object of the test

| Item | Value |
|------|-------|
| Version | 0.1.0 |
| Commit of the product | `be8a977b19302b3131102f7df306569097c376b7` |
| Package for the acceptance | `MerrillConverter-0.1.0-x64.msi`, 60,146,012 bytes, SHA-256 `53381760f09f977ddab864a16d86fb281ebd6864388cadf541e035cd085410c5` |
| Package for the test of the update | `MerrillConverter-0.2.0-x64.msi`, built from the same commit, SHA-256 `39ee12c13344540b2a702894746ec0fb85bc9f88678e283edf4a138141f0f274` |
| Commit of the prototype that wrote the reference DNGs | `02b9f784ca1942d6204b7363befdba58fe5c9091` (reference DNGs of 2026-12-21) |

The program files of the package carry the commit in their product version. The
conversion library of the measuring program is identical, byte for byte, to the
one that was packed for the acceptance.

This package replaces two earlier ones of 2026-12-29:

| Commit | SHA-256 begins with | Replaced because of |
|--------|---------------------|---------------------|
| `e6751a2` | `f0f57f3a` | OP-153, section 6.1 |
| `7d601a9` | `56f98c31` | OP-154, section 6.2 |

The checks of sections 3 to 5 and 7 were repeated with the new commit.

## 2. Test environment

| Item | Value |
|------|-------|
| Processor | Intel Core i5-7500T, 2.70 GHz, 4 logical processors |
| Memory | 31.8 GiB |
| Windows | Windows 11 Pro 26H2, build 26300.10251, 64 bit |
| .NET | SDK 10.0.404, runtime 10.0.15 |
| `dng_validate` | 1.7.1 (build 2835), 64 bit |
| Adobe DNG Converter | 19.1 |

## 3. Automated tests

Release version, with the real X3F files and the reference DNGs, executed in three
parts at the same time:

| Tests | Passed | Failed | Skipped |
|-------|--------|--------|---------|
| 928 | 928 | 0 | 0 |

143 of them belong to the application, 785 to the library.

## 4. Inspections

| ID | Result | Remark |
|----|--------|--------|
| TC-I-01 | Passed | |
| TC-I-02 | Passed | |
| TC-I-03 | Passed | Judged with the content of the MSI package, not with an installation directory. The Microsoft files under other licences than MIT are an accepted exception (OP-150) |
| TC-I-04 | Passed | |
| TC-I-05 | Passed | 4.6 % of the substantial lines of the product also stand in the prototype; the longest common run has 7 lines. The product names the prototype in comments only |
| TC-I-06 | Passed | |
| TC-I-07 | Passed | |
| TC-I-08 | Passed | The licence text is identical to that of apache.org |
| TC-I-09 | Passed | 6 pages in each language |
| TC-I-10 | Passed | |
| TC-I-11 | Passed | 546 MiB recorded; measured again: 513 to 545 MiB |
| TC-I-12 | Passed | Judged by the project owner on 2026-12-30 |
| TC-I-13 | Passed | The derived images, generated again, are identical to those of the repository |

## 5. Installer tests

TC-S-01 to TC-S-09 are omitted for 0.1.0 (OP-148), except the part of TC-S-01
that concerns the licence page (OP-151).

| Test | Result | Remark |
|------|--------|--------|
| TC-S-01, licence page | Passed | Executed by a script in the dialogs of the package: the page is the second dialog, the check box is not selected at first, and "Next" is available only while it is selected. The installation was then cancelled |
| `tools/Test-Installer.ps1` | Passed | 163 of 163 checks, silent, for the current user |

The first run of the script, with the packages of `e6751a2`, had 6 of 163 checks
not passed. All concerned the test package 0.2.0: `LICENSE` and
`LICENSE-IMAGES.txt` had other line endings than the files of the working
folder, with the same text. That package had been built in
a fresh clone, in which Git had converted the line endings. It was built again
in the working folder from the same commit, and the complete check was repeated.
With the packages of `7d601a9` and with those of section 1 all checks passed in
the first run.

## 6. Manual tests of the main window

Executed by the project owner with the installed application. TC-M-01 to TC-M-07
were executed with the package of commit `e6751a2`, TC-M-08 to TC-M-14 with that
of `7d601a9`. The two changes made since then concern only the display of skipped
files, which TC-M-05 checks, and the place and size of the window, which TC-M-11
checks. TC-M-05 was repeated with the package of `7d601a9`, TC-M-11 with the
package of section 1. The other results are kept.

| ID | Result | Remark |
|----|--------|--------|
| TC-M-01 | Passed | |
| TC-M-02 | Passed | |
| TC-M-03 | Passed | |
| TC-M-04 | Passed | |
| TC-M-05 | Passed | Repeated with the package of `7d601a9` because of OP-153 |
| TC-M-06 | Passed | With an observation, section 6.1 |
| TC-M-07 | Passed | |
| TC-M-08 | Passed | |
| TC-M-09 | Passed | |
| TC-M-10 | Passed | |
| TC-M-11 | Passed | Repeated with the package of section 1 because of OP-154, section 6.2. One monitor only; moving between monitors was not tested |
| TC-M-12 | Passed | |
| TC-M-13 | Passed | |
| TC-M-14 | Passed | |

TC-M-01 to TC-M-07 were executed on 2026-12-29, the results of the others were
reported on 2026-12-30.

### 6.1 Observation at TC-M-06

The project owner reports that the files could not be converted again after the
test: the application seemed to have kept the state of the conversion, also
after a restart and after the target files had been deleted.

* The application keeps no state of a conversion. It stores the settings only,
  among them the target directory and the rule for an existing target file.
  Whether a file is skipped is decided at the start of each run, from the files
  in the target directory (SRS-JOB-010).
* The sequence was repeated with the installed program files, without the
  window: after a cancel, after deleting the DNG files and after a restart the
  files are converted again. They are skipped only while the DNG files are in
  the target directory and the rule is "skip".
* The project owner repeated the test, again with the result "skipped". The
  window, still open, showed `DNG-Umgekehrt` as target directory, the one of
  TC-M-07. It contained the DNG files of all listed files; the DNG files had
  been deleted in the directory `Abbruch`. The result "skipped" was therefore
  correct. With the same state in a scratch directory the files are skipped, and
  converted as soon as `Abbruch` is the target directory.
* After the first test the state was similar: the target directory of TC-M-06
  still contained all 7 DNG files, the one of TC-M-05 was empty.
* With `Abbruch` chosen as target directory the installed application then
  converted the files. The 3 DNG files are identical, byte for byte, to those
  checked for TC-A-01.

There was no error in the conversion. The result "Skipped (target file exists)"
did not say, however, in which directory the existing file is. By decision of
the project owner (OP-153) the result now names this directory, still in 0.1.0:
in the file list with its last two names, in the tooltip completely.

### 6.2 Observation at TC-M-11

The project owner reports that the upper left corner of the window was outside
the screen, with negative coordinates.

* The window always opened with 1040 x 680 device-independent pixels in the
  centre of the work area, also when the work area was smaller. At 200 % the
  screen of the development computer (1920 x 1200) has a work area of about
  960 x 552. By calculation the window then begins at about -40, -64: the title
  bar is not visible, and the lower edge lies behind the taskbar.
* The same calculation gives a negative upper edge for a screen of 1920 x 1080
  at 150 % (about -4) and at 175 % (about -55).

The requirements did not demand that the window fits into the work area. By
decision of the project owner (OP-154, SRS-UI-024) it now does, still in 0.1.0:
the window becomes smaller where necessary. TC-U-96 checks this automatically.
The scaling of 200 % was only simulated by the developer, with the message that
Windows sends to the window; the project owner repeated TC-M-11 with the real
scaling and the package of section 1, and it passed.

## 7. Acceptance checks

| ID | Result | Remark |
|----|--------|--------|
| TC-A-01 | Passed | `dng_validate` reports no error and no warning for the 14 DNG files |
| TC-A-02 | Passed | Exit code 0 for the 14 DNG files. All 14 rendered images are complete and upright; they were looked at in reduced size only |
| TC-A-03 | Passed | Judged by the project owner on 2026-12-30, section 7.2 |
| TC-A-04 | Recorded | Section 7.1 |
| TC-A-05 | Passed | Section 7.1: the product is faster for every file |
| TC-A-06 | Passed in part | The set has the 7 files of URS-ACC-004; the repository contains no X3F file and no DNG file, neither now nor in its history. The download into an empty folder failed on 2026-12-29 and again on 2026-12-30, because the server raw.pixls.us did not answer; it is omitted for 0.1.0 (OP-155). The 7 files on the development computer have the recorded SHA-256 checksums |

The tools were applied to 14 DNG files written with the measuring program. The
14 DNG files that the project owner wrote with the main window, with the package
of `e6751a2`, are identical to them, byte for byte. Those with the options of a
fresh installation are the files of TC-M-06, because the files of TC-M-05 had
been deleted before the comparison. The rendered images were looked at with
`e6751a2`; the DNG files of the present commit are identical to those from which
they were rendered.

### 7.1 Times

Measured on the computer of section 2, options of a fresh installation, each
file in a process of its own, one conversion at a time.

| File | Conversion | Colour noise reduction, product | Colour noise reduction, prototype | Ratio |
|------|-----------|--------|-----------|-------|
| `SDIM0555.X3F` (DP1 Merrill) | 4.55 s | 2.85 s | 7.80 s | 0.37 |
| `DP2M1726.X3F` (DP2 Merrill) | 4.51 s | 2.80 s | 7.69 s | 0.36 |
| `DP2M5265.X3F` (DP2 Merrill) | 4.72 s | 2.98 s | 7.59 s | 0.39 |
| `SDIM0076.X3F` (DP2 Merrill) | 4.48 s | 2.83 s | 7.59 s | 0.37 |
| `SDIM1223.X3F` (DP2 Merrill) | 4.57 s | 2.84 s | 7.32 s | 0.39 |
| `_P3M9383.X3F` (DP3 Merrill) | 4.53 s | 2.79 s | 6.99 s | 0.40 |
| `SDIM0042.X3F` (SD1 Merrill) | 4.64 s | 2.85 s | 7.25 s | 0.39 |

A run with all 7 files, 4 at the same time, takes 25.2 s. Its DNG files are
identical to those converted one at a time.

During these measurements a web browser used about 10 % of the processor, and the
processor load before them was 12 to 31 %. On 2026-12-29 it was 7 to 10 %, and
the prototype and the run were faster. The table therefore compares with the
times of the prototype of 2026-12-29, which are less favourable for the product;
measured again, they were 7.87 to 9.64 s. The run took 20.1 s with `7d601a9`; the
source code of the library is the same.

### 7.2 Visual comparison (TC-A-03)

Judgement of the project owner for each file, options of a fresh installation:

| File | Judgement |
|------|-----------|
| `SDIM0555.X3F` | Passed |
| `DP2M1726.X3F` | Passed |
| `DP2M5265.X3F` | Passed |
| `SDIM0076.X3F` | Passed |
| `SDIM1223.X3F` | Passed |
| `_P3M9383.X3F` | Passed |
| `SDIM0042.X3F` | Passed |

## 8. Defects

No defect of the product is open. Found and settled on 2026-12-29 and 2026-12-30,
before the commit of section 1:

| Defect | Settled |
|--------|---------|
| The preview images of the DNG were marked as grey with gamma 2.2 instead of sRGB (found with `dng_validate`) | Corrected; tests extended |
| The third-party notices did not name the Microsoft files of the .NET runtime that are not under the MIT licence (found with TC-I-03) | Notices completed; exception OP-150, licence page OP-151 |
| At a high display scaling the title bar of the main window lay outside the screen (found with TC-M-11) | Window fitted into the work area (OP-154); TC-U-96 added |

## 9. Open points and acceptance

No point is open for 0.1.0. The download of TC-A-06 is to be repeated for a later
version (OP-155).

The project owner has **accepted version 0.1.0 on 2026-12-30**, with the commit and
the package of section 1.
