# Merrill Converter - Test Concept

| | |
|---|---|
| Status | Released (OP-119); the changes for version 0.2.0 (OP-156 to OP-163, OP-165, OP-166) are released with the order of the project owner of 2026-12-30 to implement them (OP-168); the changes for version 0.3.0 (OP-171, OP-173, OP-174) and for version 0.4.0 (OP-164, OP-167, OP-175, OP-178, OP-179) are released with the orders of the project owner of 2026-12-30 to implement them; OP-183 is released with the order of 2026-12-31 to implement it |
| Date | 2026-12-21 |
| Basis | `Documentation/URS.md`, `Documentation/SRS.md`, `Documentation/Architecture.md` and `Planning/Concept.md`, as of 2027-01-01 (decisions up to OP-200) |

## 1. Introduction

### 1.1 Purpose of this document

This document defines how the Merrill Converter is tested: the kinds of test,
the test environment, the test data, the test cases and the acceptance. It
fulfils URS-ACC-007: every requirement of the URS is verified by a test, and
this document defines the tests.

The test cases are defined by their content and their expected result. The
individual test methods of the automated tests are written during the
implementation and carry the identifier of their test case.

### 1.2 Terms

The terms of the URS (section 1.3) and of the SRS (section 1.2) apply. In
addition:

| Term | Meaning |
|------|---------|
| Test case | A test defined in section 6, with a unique identifier `TC-<kind>-<number>` |
| Synthetic data | Small image data, camera data and property lists that a test builds in memory, with values chosen so that the expected result can be calculated by hand |
| Reference DNG | A DNG that the feasibility prototype has written for a test file with a defined set of options (section 5.4) |
| Option set | A defined combination of the conversion options (section 5.4) |
| Development computer | The computer of the project owner on which the software is built: Windows 11 Pro, x64, with the .NET SDK |
| Sandbox | The Windows Sandbox of Windows 11 Pro: a fresh Windows without .NET at every start |
| Test report | The record of one execution of the tests for one version (section 7.3) |

### 1.3 Decisions behind this document

| Decision | Content |
|----------|---------|
| OP-29, OP-42 | Acceptance of the DNG with `dng_validate`, the Adobe DNG Converter and a visual comparison with the camera image |
| OP-59 | The acceptance test set is 7 public-domain files; the 20 private shots are additional local test files |
| OP-60 | The conversion time is documented and is no acceptance criterion |
| OP-71 | Every requirement of the URS is verified by a test |
| OP-89 | The project owner judges the visual comparison by eye |
| OP-105 | The automated tests compare the output of the product with reference DNGs of the prototype |
| OP-106 | The logic behind the main window is tested automatically, the window itself by hand; no tool for the automation of the user interface |
| OP-107 | The installer is tested in the Windows Sandbox; the installation for the current user is tested in addition on the development computer |
| OP-108 | No target value for the code coverage; the measure is that every requirement of the SRS has a test |
| OP-125 | The limit for the JPEG preview image decoded by Windows (TC-U-54) |
| OP-134 | The layer values with the colour noise reduction are identical to those of the reference DNGs (TC-F-03); TC-OPEN-01 is closed |
| OP-148 | For version 0.1.0 the test of the MSI package by the project owner is sufficient; the remaining installer tests are omitted (section 6.6) |
| OP-150 | Files of the .NET runtime under the .NET Library License or the Windows SDK License are an accepted exception in TC-I-03 |
| OP-151 | The installer has a licence page with the terms of these files; TC-S-01 checks it (section 6.6) |
| OP-153 | The result of a skipped file names the directory of the existing target file; TC-U-76, TC-U-85 and TC-M-05 check it |
| OP-154 | The main window opens completely inside the work area of the monitor and becomes smaller if necessary; TC-U-96 and TC-M-11 check it |
| OP-155 | For version 0.1.0 the download of the test files into an empty folder (part of TC-A-06) is omitted; from version 0.4.0 on it no longer exists (OP-180) |
| OP-156 | The luminance noise reduction is an option of its own, on in a fresh installation. Switched off, the layer values are those of version 0.1.0: TC-F-03 stays valid with the option switched off |
| OP-157 | The shares of the three layers are fixed; TC-U-97 and TC-F-17 check them |
| OP-159 | The main window shows the camera image as a preview, beside shot data and histogram below the file list; TC-U-99, TC-U-101, TC-F-18 and TC-M-15 check it |
| OP-160 | The histogram is computed from the raw data, with the share of the saturated pixels; TC-U-100, TC-U-101, TC-F-19 and TC-M-15 check it |
| OP-161 | A row of the file list is 24 device-independent pixels high; TC-U-102 checks it |
| OP-163 | The colour matrix of a shot in Adobe RGB leads to Adobe RGB; TC-U-103, TC-F-20 and TC-A-08 check it. The comparison with the reference DNGs leaves the colour space out (section 5.4) |
| OP-165 | The blue tone adjustment is an option of its own, off in a fresh installation (on from version 0.3.0, OP-171); TC-U-104, TC-U-105, TC-F-21 and TC-A-09 check it. The comparison with the reference DNGs is made with the option switched off |
| OP-167 | From version 0.4.0 on the tone curve of the preview images keeps the hue; TC-U-52, TC-U-105 and TC-U-115 check it. The small preview image is compared with the reference DNGs by way of a calculation of the test project (section 5.4) |
| OP-169 | For version 0.2.0 the installer tests TC-S-01 to TC-S-09 are omitted (section 6.6) |
| OP-171 | From version 0.3.0 on the blue tone adjustment is on in a fresh installation; TC-U-80 and TC-U-98 check it, and TC-A-03 is judged again with the new default options |
| OP-174 | Selected files, repetition, opening of the directory and large preview; TC-U-106 to TC-U-110, TC-F-22 and TC-M-16 check them |
| OP-176 | For version 0.3.0 the manual tests apart from TC-M-16 and the installer tests TC-S-01 to TC-S-09 are omitted (sections 6.6 and 7.2) |
| OP-164 | From version 0.4.0 on the colour mode is the one that the shot data name; TC-U-113 checks it. The comparison with the reference DNGs leaves this entry out (section 5.4) |
| OP-175 | From version 0.4.0 on the DNG contains four colour profiles; TC-U-114, TC-F-23 and TC-A-10 check them |
| OP-178 | Access to files and directories does not block the main window; TC-U-111 and TC-U-112 check it |
| OP-179 | The headings of the licence page of the installer are numbered from 1 on; TC-S-01 checks it, also as part of `tools/Test-Installer.ps1` |
| OP-180 | The acceptance test set is part of the repository; the download and its check in TC-A-06 are removed. TC-F-24 checks the files |
| OP-181 | Corrections after the review of version 0.4.0; TC-U-93, TC-U-101, TC-U-112, TC-U-114, TC-U-116, TC-F-24 and TC-F-25 check them |
| OP-182 | The build server runs the file tests in a job of their own, by itself only on the main branch and for a tag (section 3) |
| OP-183 | From version 0.4.0 on the blue tone adjustment acts only on shots in the colour mode Neutral; TC-U-117, TC-U-104, TC-U-114, TC-F-21, TC-F-23 and TC-A-09 check it |
| OP-184 | For version 0.4.0 only the manual tests that its changes affect are carried out: TC-M-02, TC-M-05, TC-M-06, TC-M-08, TC-M-12, TC-M-15 and TC-M-16; the others and the rest of the installer tests TC-S-01 to TC-S-09 are omitted (sections 6.6 and 7.2) |
| OP-185 | The help describes the Foveon sensor; TC-I-09 checks it. The project owner reads README and help; no other test of version 0.4.0 is repeated for it |
| OP-186 | Version 0.4.0 is accepted and released (section 7.2) |
| OP-187 | The welcome and the closing dialogs of the installer show an image of a packaging; TC-S-08 and TC-I-13 check it |
| OP-188 | Version 0.4.1, which changes only images of the installer and the licence of the images, is released without tests |
| OP-189 | The licence files contain a notice on warranty and liability; TC-S-01 and TC-I-08 check it, `tools/Test-Installer.ps1` as well |
| OP-190 | The points of the review of 2026-12-31 concerning the library and the settings, the adding of files and the run (OP-191 to OP-196); TC-U-16, TC-U-60, TC-U-70, TC-U-81, TC-U-82, TC-U-93, TC-U-118 to TC-U-121 check them |
| OP-197 | The user interface is made after the released draft; TC-U-122 to TC-U-133 check it, further the changed cases TC-U-76, TC-U-85, TC-U-86, TC-U-102, TC-M-01, TC-M-02, TC-M-05, TC-M-07, TC-M-14 and TC-M-16 |
| OP-198 | Version 0.5.0 contains OP-189 to OP-197; its tests are recorded in `Documentation/TestReport.md` |
| OP-199 | Corrections after the review of version 0.5.0; TC-U-76, TC-U-121, TC-U-125, TC-U-126 and TC-U-132 check them |
| OP-200 | For version 0.5.0 the manual tests and the installer tests TC-S-01 to TC-S-09 are omitted; the version is accepted and released (section 7.2) |

## 2. Test objects

| Test object | Tested by |
|-------------|-----------|
| Conversion library (`MerrillConverter.Core`) | Automated tests with synthetic data and with test files; acceptance checks of its DNG files |
| Desktop application (`MerrillConverter.App`) | Automated tests of the logic behind the main window and of the settings; manual tests of the window |
| Installer (MSI package) | Manual tests in the Sandbox and on the development computer; an automated check for the current user on the development computer (section 9) |
| Help pages, README, licence files, project files | Inspection |
| Logo, icon and splash screen | Manual tests of their display; inspection of the images and of the record of their generation |

Not tested, in accordance with the URS:

| Not tested | Source |
|------------|--------|
| Windows 10 and Windows 11 for Arm | URS-PLT-002, URS-PLT-003 |
| Files of the Sigma SD1 (without "Merrill"), files in the raw resolutions Medium and Low, shots with ISO above 400, shots in artificial light | URS-INP-002, URS-INP-003, URS-LIM-005, URS-LIM-007 |
| The DNG in Lightroom, in Photoshop and in raw converters of other makers | URS-LIM-010 |
| The conversion time against a target value | URS-ACC-008 |

Further limits of the tests are listed in section 9.

## 3. Kinds of test

| Kind | Identifier | Description | Executed |
|------|------------|-------------|----------|
| Unit test | `TC-U` | Automated test with xUnit and synthetic data. Needs no test file | By `dotnet test` |
| File test | `TC-F` | Automated test with xUnit that converts test files with the conversion library. It is reported as skipped when the test files or the reference DNGs are not present | By `dotnet test` |
| Manual test | `TC-M` | Test of the main window by hand, following the steps of the test case | By the project owner on the development computer |
| Installer test | `TC-S` | Test of the MSI package by hand | By the project owner in the Sandbox or on the development computer |
| Inspection | `TC-I` | Reading of source code, project files, documents or installed files against a stated criterion | By the developer; TC-I-12 by the project owner |
| Acceptance check | `TC-A` | Check of the DNG files of the acceptance test set with external tools, visual comparison, measurement of times | By the developer, with the DNG files that the project owner converted with the main window; the visual comparison by the project owner |

When the automated tests are run:

* during the implementation, the unit tests at every change,
* before every commit to the main branch, all unit tests and file tests,
* before acceptance, all tests of all kinds.

The build server runs the automated tests except the file tests at every push, and
the file tests on the main branch, for a tag and when they are started by hand
(section 16 of the SDD). The comparisons with the reference DNGs are skipped there;
they run on the development computer only.

The manual tests, the installer tests and the inspections are executed a
first time during the implementation, when their object is built; the manual
tests then with the application started from the build output
(`Planning/ImplementationPlan.md`). The execution that counts is that at
acceptance (section 7.1).

## 4. Test environment

| Environment | Used for | Remarks |
|-------------|----------|---------|
| Development computer | Automated tests, manual tests of the window, the installer test for the current user, acceptance checks | Windows 11 Pro, x64. A .NET SDK is installed; therefore this computer cannot show that the application runs without a .NET installation |
| Sandbox | Installer tests, start of the application without a .NET installation, operation without a network | The Windows feature "Windows Sandbox" has to be switched on once by the project owner. The MSI package and the test files are passed in through a mapped folder. For the test without a network, the networking of the Sandbox is switched off in its configuration file |

External tools. They are test tools only and are not part of the product:

| Tool | Used for | State |
|------|----------|-------|
| Adobe DNG Converter | Reads each DNG and renders it (TC-A-02, TC-A-03) | Installed on the development computer (version 19.1) |
| `dng_validate` from the Adobe DNG SDK | Checks each DNG (TC-A-01) | Built on the development computer on 2026-12-29 (WP-9.1) from the DNG SDK 1.7.1, build 2835 (`dng_sdk_1_7_1_2835_20261208.zip`, SHA-256 `4bd01a0346ab1cd41f971e644b94a94e4119311a7a7dea5568e3a258526294f3`), with the Visual Studio 2022 Build Tools 17.14, configuration "Validate Release", x64. It lies outside the repository in `C:\Prj\DngSdk`. Only project files of the SDK were adapted, no source file: the references to the missing `webp.vcxproj` and `disabled_targets.h` are removed, and the toolset v143 is entered in the two XMP projects |
| Feasibility prototype (`Prototype/MerrillProto`) | Writes the reference DNGs (section 5.4) and gives the time of its colour noise reduction (TC-A-05) | In the repository |
| Preview extractor (`tools/MerrillConverter.PreviewExtractor`) | Takes the image that the Adobe DNG Converter rendered out of its DNG and the camera image out of the X3F file, for the visual comparison | Exists (WP-2.12). It writes `<name>.adobe.jpg` from a DNG and `<name>.camera.jpg` from an X3F file; its DNG part is taken over from `Prototype/Tools/DngPreview.cs` |
| Measuring program (`tools/MerrillConverter.CommandLineConverter`) | Converts a file or executes a run with the conversion library and records the time of every step and the largest memory demand of the process (TC-A-04, TC-A-05, memory demand of SRS-JOB-014) | Exists: the converter for the command line (WP-2.12, WP-4.3, WP-5.6). One conversion at a time by default; `--run <n>` converts all files in one run of the library with `n` conversions at the same time; `--csv <file>` writes the table of the measurements also as CSV. The memory values are the peak working set and the peak private bytes of the process |
| Installer check (`tools/Test-Installer.ps1`) | Installs, updates and uninstalls the MSI package silently for the current user on the development computer and checks the result (section 9) | Exists (WP-8.1, WP-8.2); 150 checks passed on the development computer before the licence page (OP-151) was added; since then the script also checks the licence page in the package |

## 5. Test data

### 5.1 Synthetic data

* Image data of a few pixels up to a few hundred pixels per side, with values
  chosen for the case under test, among them sizes that cannot be divided by 4.
* Camera data and property lists built in memory by the test.
* Byte sequences for files that are not X3F files, and file headers with a
  chosen format version.

Unit tests never read a test file.

### 5.2 Acceptance test set

The 7 public-domain files (CC0) from raw.pixls.us of URS-ACC-004: 1 of the DP1
Merrill, 4 of the DP2 Merrill, 1 of the DP3 Merrill and 1 of the SD1 Merrill.
They are part of the repository, in the folder `TestData/` (URS-ACC-005, OP-180);
until 2026-12-31 a script downloaded them. The list
`tools/acceptance-test-set.json` holds name, camera, folder, address,
SHA-256 checksum, licence and format version of each file; this list defines
the acceptance test set for the tests, and TC-F-24 checks the checksums.

Layout in the test data folder: five files lie in
`TestData/Acceptance/<camera>/` (`Acceptance/DP1Merrill/`,
`Acceptance/DP2Merrill/`). The files of the DP3 Merrill and of the SD1
Merrill lie in `TestData/DP3Merrill/` and `TestData/SD1Merrill/`.

State on 2026-12-21: all 7 files are present. Two of them have the format
version 2.3 (`SDIM0555.X3F` of the DP1 Merrill and `SDIM0076.X3F` of the DP2
Merrill), the other five 3.0. The camera data of the file of the SD1 Merrill
(`SDIM0042.X3F`) contain no `WhiteBalanceColorShadingFactor`; its result
carries the note of SRS-PRC-018 (the prototype leaves the correction out
without a note).

### 5.3 Private shots

The 20 private shots of the DP1 Merrill and the DP2 Merrill (URS-ACC-006) lie
in `TestData/DP1Merrill/` and `TestData/DP2Merrill/` on the development
computer. The file tests use them in
addition when they are present. They are not part of the acceptance.

Since 2026-12-31 `TestData/DP2Merrill/ColorTable.X3F` is there as well, a shot of
an X-Rite ColorChecker Passport with the DP2 Merrill in the colour mode Standard
(section 20 of the concept). TC-A-09 uses it. The file tests take it like the
other private shots; its reference DNGs were written on the same day (section 5.4).

### 5.4 Reference DNGs

The product code is written anew, but all measurements of section 11 of the
concept were made with the prototype. The file tests therefore compare the
output of the product with DNG files that the prototype has written for the
same file and the same options (OP-105).

* The script `tools/New-ReferenceDngs.ps1` runs the prototype for every test
  file that is present and for every option set of the table below, and
  stores the reference DNGs uncompressed under
  `TestData/Reference/<option set>/<folder of the X3F file>/`, where the
  folder is the one of the X3F file relative to `TestData/`, for example
  `Acceptance/DP2Merrill`. They are not stored in the repository.
* The state of the prototype that wrote the reference DNGs is the one recorded
  in the repository at the time of the first run; its commit is noted in the
  test report. The prototype is not changed afterwards. The script records
  the commit, the date and the option sets in `TestData/Reference/README.txt`.
* State on 2026-12-21: 81 reference DNGs for the 27 test files (the 7 files of
  the acceptance test set and the 20 private shots). Since 2026-12-31 there are
  84 for 28 test files, with the shot of the colour chart `ColorTable.X3F`; its
  layer values are identical to those of the product as well.
* Result of the first implementation: the layer values of the product are
  identical to those of the reference DNGs for all 27 test files in all three
  option sets (TC-F-02, TC-F-03).
* Known error of the reference DNGs: the prototype marks both preview images
  as Gray Gamma 2.2 (`PreviewColorSpace` 1) instead of sRGB (2,
  SRS-PRV-010). The error was found in WP-9.1 and corrected in the product
  only. The file tests do not compare this one field with the reference DNG;
  they require the value 2 in both preview images of the product.
* Second known error of the reference DNGs: the prototype treats the colour
  matrix of every shot as a matrix to sRGB, also for the 18 test files that were
  taken in Adobe RGB (OP-163, section 14 of the concept). It is corrected in the
  product only. For the comparison with the reference DNGs the file tests take
  the entry `COLORSPACE` out of the property list; the product then computes as
  the prototype does, and the required agreement of the table below stays the
  same for all files. The conversion with the entry is checked by TC-U-103 and
  TC-F-20.
* From version 0.4.0 on the product takes the colour mode from the shot data
  (OP-164), the prototype from the file header. For the comparison the file tests take
  the entry `CM_DESC` out of the property list as well. The reference DNGs contain one
  colour profile; its values are compared with those of the main profile.
* From version 0.4.0 on the tone curve of the preview images keeps the hue (OP-167);
  the prototype applies it to each colour channel. The small preview images can
  therefore no longer be compared directly. The test project computes the image itself
  from the layer values, in both ways: the one of the prototype has to give the image of
  the reference DNG, the other one the image of the product, each to within 1 of 255.
* Since WP-19.1 the product transfers the metering mode `A` (OP-196), which the prototype
  left out. For shots with this value the reference DNG has no field `MeteringMode`; the
  file tests require the value 2 in the DNG of the product.

| Option set | Colour noise reduction | Desaturation of dark tones | Highlight desaturation | Additional border correction | Colour matrix of the colour mode | Required agreement of the layer values |
|------------|------------------------|----------------------------|------------------------|------------------------------|----------------------------------|----------------------------------------|
| R1 | off | on | off | on | off | identical |
| R2 | off | off | on | off | on | identical |
| R3 | on | on | off | on | off | identical (OP-134) |

R3 is the set of the default options of version 0.1.0. R1 and R2 together
contain every switch of that version except the colour noise reduction in both
positions; R3 has the colour noise reduction switched on. The prototype has no
luminance noise reduction and no blue tone adjustment: the product is compared
with all three option sets with these two options switched off. Their effect is
checked without reference DNGs (TC-F-17, TC-F-21, TC-F-23).

### 5.5 Defective files

Derived by the file tests from a test file at run time, in a temporary folder:
a file cut off in the middle, a file with a changed format version, a file
with a changed identifier of the camera data or of the raw image format, a
file with a damaged raw image.

## 6. Test cases

The last column names the requirements of the SRS that the test case verifies
and, for the acceptance checks, the acceptance criteria of the URS.

### 6.1 Unit tests of the conversion library

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-U-01 | Read byte sequences without the identifier `FOVb`, among them an empty file | Result "failed", cause "not an X3F file" | SRS-X3F-001 |
| TC-U-02 | Read file headers with the format versions 4.0 and 4.1 | Result "failed", cause "camera not supported" | SRS-X3F-003 |
| TC-U-03 | Convert synthetic data in which, one at a time, each kind of basic data is missing: all three black level areas (missing or outside the stored image), white level, active area, `KeepImageArea`, white balance gains of the shot, gains for "Overcast", colour matrix | Result "failed"; the cause names what is missing | SRS-X3F-009 |
| TC-U-04 | Convert synthetic data in which, one at a time, the data of a single step are missing: border correction tables (missing, or a table with fewer than 2 points in one direction, with the additional border correction switched on), value of the additional border correction, colour matrix of the colour mode (switched on), ISO values | Result "converted" with the note of the omitted step and no other note; with complete data there is no note | SRS-X3F-010, SRS-PRC-014, SRS-PRC-018, SRS-COL-004, SRS-COL-005, SRS-JOB-019 |
| TC-U-05 | Convert synthetic data without lists of defective and saturated pixels; read property lists with missing and with empty entries | Converted without note; missing and empty entries count as not present | SRS-X3F-011 |
| TC-U-06 | Run every processing step on synthetic images of several sizes, among them sizes that cannot be divided by 4 and sizes other than the full resolution | Every step completes; the results meet the expectations of the test case of the step | SRS-X3F-008 |
| TC-U-10 | Measure the black level of an image whose dark areas hold known values and whose right column range holds other values; areas given in sensor coordinates with a `KeepImageArea` that is not at the origin; one and two of the three areas missing or outside the stored image | The unrounded mean of the top, bottom and left area per layer; the right range has no influence; with areas missing, the mean of the areas present | SRS-PRC-001, SRS-PRC-002 |
| TC-U-11 | Determine the white level with `ImageDepth` present and with only `RawSaturationLevel` present | `2^ImageDepth - 1` for all layers; otherwise the three values of `RawSaturationLevel` | SRS-PRC-003 |
| TC-U-12 | Replace defective pixels in constructed arrangements: single pixel; pixel with a defective neighbour to the left; with defective neighbours left and above; a cluster that needs several passes; a cluster whose centre can only be reached with two neighbours; a pixel that stays without usable neighbours; each of the five lists with its coordinates | The values calculated by hand according to SRS-PRC-004 and SRS-PRC-005; unreachable pixels keep their values | SRS-PRC-004, SRS-PRC-005 |
| TC-U-13 | Colour noise reduction on: an image of one colour; an image of one colour with added noise that differs per layer; an image with a sharp edge between two colours; an image whose size cannot be divided by 4 | One colour stays unchanged apart from rounding; the scatter of the colour differences `U` and `V` of appendix B becomes smaller; the mean of the three white-balanced layer values of each pixel stays the same apart from rounding; the edge stays in place; without the second pass the step completes | SRS-PRC-006 |
| TC-U-14 | Colour noise reduction with different ISO values in the camera data; with the reduction switched off | The result does not depend on the ISO value. Switched on: all layer values of the stored image, black level and white level are 4 times as large, limited to 65535, also outside the active area. Switched off: all values as read | SRS-PRC-007, SRS-PRC-008 |
| TC-U-15 | Mark saturated pixels with lists that skip pixels, run across the end of a row and differ per layer; listed pixels just below and just above 90 % of the range | Exactly the listed pixels at or above the limit are at the white level of their layer; all others are unchanged | SRS-PRC-009, SRS-PRC-010 |
| TC-U-16 | Compute the border correction tables from constructed calibration sets: the shot lies exactly on one set; halfway between two apertures; halfway between two focus distances; outside the range of the sets; without `FLENGTH`; with `LensInformation` 1003, 1004, 1005 and another value; with sets missing around the shot, so that a corner or two opposite corners of the grid are empty | Table values `MinGains + Delta * stored value`; exactly the one set, or the blend calculated by hand; focal length 30 mm when missing; shortest focus distances 200, 280, 226 and 280 mm; with the incomplete grid no tables and the note "border correction not available" | SRS-PRC-011, SRS-PRC-012, SRS-PRC-014 |
| TC-U-17 | Look up the correction between the points of a table and at the corners of the stored image | The values of linear interpolation in both directions | SRS-PRC-013 |
| TC-U-18 | Convert the same synthetic data with and without border correction tables, both desaturations switched off | The layer values written to the DNG are the same in both cases | SRS-PRC-015 |
| TC-U-19 | Additional border correction with a constructed value: table points at the centre, at the middle of an edge and at a corner; switched off | First layer multiplied by `1 + f1*r^2 + f0*r^4`, third layer by `1 + g1*r^2 + g0*r^4` with `r^2` of SRS-PRC-017; second layer unchanged; switched off: tables unchanged and no note | SRS-PRC-016, SRS-PRC-017 |
| TC-U-20 | Desaturation of dark tones on: a bright coloured image; dark coloured images at several levels, among them one at or below the black level; an image that is dark on the left and bright on the right | Bright: unchanged. Dark: every pixel keeps the share `1 + 0.16 * log2(L / 0.115)`, at least 0.35, of its distance to its brightness; 0.35 at or below black. Transition: the share changes steadily from block centre to block centre; pixels with a share of 0.999 or more are unchanged | SRS-PRC-019, SRS-PRC-020, SRS-PRC-021 |
| TC-U-21 | Highlight desaturation on coloured images with a brightness below 0.56, between 0.56 and 0.96 and above 0.96 of the camera white, with ISO scaling 1 and 2; a pixel whose result would exceed the white level | Below: unchanged. Between: moved by the share of SRS-PRC-022 towards the target of SRS-PRC-023. Above: at the target. No value above the white level | SRS-PRC-022, SRS-PRC-023 |
| TC-U-22 | Both desaturations with white balance gains and border correction that differ strongly per layer | The stored layer values, multiplied by gain and border correction again, give the values calculated by hand; they are whole numbers | SRS-PRC-024 |
| TC-U-97 | Colour noise reduction with the luminance noise reduction: an image of one grey and one of one colour; an image of one dark colour with added noise as measured in section 12.2 of the concept; an image with a sharp edge between two colours; two ISO values and two sets of white balance gains; an image whose size cannot be divided by 4; the luminance noise reduction switched on while the colour noise reduction is off | One colour stays unchanged apart from rounding; the weighted mean `0.15*b + 0.30*m + 0.55*t` of the white-balanced layer values of each pixel of the active area stays the same apart from rounding; `U` and `V` of the result are those without the luminance noise reduction, apart from rounding; the scatter of the brightness L* in the dark image is at least 10 % smaller than without; the edge stays in place; values outside the active area and the levels are those without; the ISO value has no influence; with the colour noise reduction off the option changes nothing | SRS-PRC-025, SRS-PRC-026, SRS-PRC-027 |
| TC-U-99 | Read the camera image of constructed files: with a small and a large JPEG image in both orders; with a preview image in another format only; without a preview image; of the format version 4.0; with an image section that is cut off; with the colour spaces sRGB and AdobeRGB and without this entry | The JPEG data of the large image byte for byte, with rotation and colour space; for the other files the report that there is no camera image; no other exception leaves the library | SRS-X3F-015 |
| TC-U-100 | Compute the histogram of synthetic images: greys whose value lies in the middle of a class: just below and just above the camera white and near both ends of the range; one colour; a colour matrix whose rows add up to 1, once with ISO scaling 1 and once with 4; values below and above the range and negative values; other values outside the active area; pixels at the white level, pixels only in the list of saturated pixels and listed pixels below the limit of SRS-PRC-010; no ISO value; no white balance gains; a cancel | Each value lies in the class calculated by hand; a grey gives the same class in all four curves; values outside the range are not counted; the share of the saturated pixels is the one calculated by hand; without ISO value the ISO scaling is 1; without white balance gains there is no histogram, with the cause; the cancel ends the computation | SRS-HIS-001, SRS-HIS-002, SRS-HIS-003, SRS-HIS-004, SRS-HIS-005 |
| TC-U-30 | Look up values per white balance setting for a shot with the setting "Daylight", with and without an entry "Daylight" in the camera data | Without the entry, the entry "Sunlight" is used | SRS-COL-001 |
| TC-U-31 | White balance gains with all three gain factors, with one and with none | Product of gains and factors per layer; a missing factor counts as 1 | SRS-COL-002 |
| TC-U-32 | Colour matrix with the colour matrix of the colour mode switched off and on | Off: the matrix of the white balance setting. On: the matrix of the colour mode multiplied from the left | SRS-COL-003, SRS-COL-004 |
| TC-U-103 | `M` for shots with `COLORSPACE` `AdobeRGB`, `sRGB`, another value, an empty value and without the entry, with the colour matrix of the colour mode off and on; `M` from the colour matrices that a DP1 Merrill stores for the setting "Sunlight" in sRGB and in Adobe RGB; conversion of synthetic data with and without the value `AdobeRGB` | Only with `AdobeRGB` the matrix from Adobe RGB to XYZ, multiplied by the unchanged colour matrix, with that of the colour mode in between; a grey stays grey; the two matrices of the DP1 Merrill give the same `M` within the rounding of the stored values; the DNG has the `ColorMatrix1` of this `M` | SRS-COL-014 |
| TC-U-33 | ISO scaling with `CaptureISO` 400 and `SensorISO` 100 | 4 | SRS-COL-005 |
| TC-U-34 | Colour profile for constructed gains and matrices | `AsShotNeutral` = reciprocals of the gains; `ColorMatrix1` multiplied by `M` gives the unit matrix; `ForwardMatrix1` = Bradford matrix from D65 to D50 multiplied by `M`; `CalibrationIlluminant1` = D65 and no second colour matrix; `CameraCalibration1` = diagonal of the reciprocals of the gains for "Overcast" including the gain factors; `BaselineExposure` = `log2(S * g / 0.6)`; `DefaultBlackRender` = none | SRS-COL-006, SRS-COL-007, SRS-COL-008, SRS-COL-009, SRS-COL-011, SRS-COL-012 |
| TC-U-35 | Compare the tone curve of the library with the 50 points of appendix A of the SRS | Identical; `ProfileToneCurve` holds them as pairs in this order | SRS-COL-010 |
| TC-U-104 | Convert synthetic data in the colour mode Neutral with the blue tone adjustment switched on and off, for two cameras, two white balance settings, two ISO values, both colour spaces and with the colour matrix of the colour mode off and on | Switched on, in the main profile: `ProfileHueSatMapDims` = 36, 2, 1; `ProfileHueSatMapData1` holds for each hue and both saturations the shift of appendix C of the SRS and twice the factor 1, in the order of the DNG specification, and is the same in every case. Switched off: the main profile has neither field. All other fields and the raw image are the same with the option on and off, apart from the names and the order of the colour profiles and the preview images | SRS-COL-015, SRS-COL-016, SRS-COL-017 |
| TC-U-40 | Write a DNG from a small synthetic image and read its structure with a TIFF reader of the test project | Little-endian; `DNGVersion` 1.4.0.0, `DNGBackwardVersion` 1.3.0.0; first image directory = small preview image (`NewSubFileType` 1, uncompressed, RGB, 8 bits); `SubIFDs` with the raw image first (`NewSubFileType` 0, LinearRaw, 3 samples, 16 bits, `PlanarConfiguration` 1, size of the stored image) and the JPEG preview image second (`NewSubFileType` 1); no further image; `ActiveArea`; `BlackLevel` unrounded and `WhiteLevel` per layer; `ChromaBlurRadius` 0; `Make`, `Model`, `UniqueCameraModel`; `Software` with name and version separated by a space ("Merrill Converter" and the version); both previews marked as sRGB | SRS-DNG-001, SRS-DNG-002, SRS-DNG-003, SRS-DNG-004, SRS-DNG-008, SRS-DNG-009, SRS-DNG-011, SRS-PRV-001, SRS-PRV-002, SRS-PRV-006, SRS-PRV-010 |
| TC-U-41 | Write DNGs for the rotations 0, 90, 180, 270 and 45 | `Orientation` 1, 6, 3, 8 and 1; image data and previews in the same pixel order in all five | SRS-DNG-010, SRS-PRV-010 |
| TC-U-42 | Compress and decode again, with a lossless JPEG decoder of the test project: images of the values 0 and 65535, random values, a gradient; heights of 1, 64, 65 and 200 rows | Decoded values identical to the input; strips of 64 rows, the last one shorter; each strip a lossless JPEG stream with 3 components, precision 16, predictor 1; `Compression` 7 | SRS-DNG-005, SRS-DNG-006 |
| TC-U-43 | Read `OpcodeList2` of a written DNG and evaluate the gain maps at pixels of the active area according to the DNG specification | One `GainMap` per layer; the values equal the correction of SRS-PRC-013 at these pixels, including the additional border correction | SRS-DNG-007 |
| TC-U-50 | Compute the sizes of the preview images for active areas of 4704 x 3136, 3136 x 4704, 2352 x 1568, 1024 x 683 and 800 x 600 pixels | Small preview: smallest whole factor with a longer side of at most 256 (247 x 165 for the first). JPEG preview: largest whole factor with a longer side of at least 1024 (1176 x 784 for the first); factor 1 for the last | SRS-PRV-003, SRS-PRV-004 |
| TC-U-51 | Reduce an image whose size is no multiple of the factor and whose blocks hold known values | Each pixel is the mean of its block; the remaining pixels at the right and bottom edge have no influence | SRS-PRV-005 |
| TC-U-52 | Render preview pixels from constructed layer values: black, mid grey, camera white, twice the camera white, one layer saturated; with a border correction of 2 | The 8-bit values calculated by hand through the steps of SRS-PRV-007; at and above the limit of SRS-PRV-008 the pixel is white without colour; the border correction is applied | SRS-PRV-007, SRS-PRV-008, SRS-PRV-016 |
| TC-U-105 | Render preview pixels with the blue tone adjustment from constructed layer values: black, grey, white; colours whose hue lies on a division, between two divisions, at both ends of the table and on both sides of 0 degrees; a colour with a negative value in linear ProPhoto RGB; one layer saturated | The 8-bit values calculated by hand according to appendix C of the SRS; black, grey, white and all colours whose hue has no shift are the same as without the option | SRS-PRV-015 |
| TC-U-53 | Evaluate the tone curve at its points, halfway between two points, below 0 and above 1 | The point values; the mean of the neighbouring points; 0; 1 | SRS-PRV-009 |
| TC-U-54 | Encode a JPEG preview image and read its structure; decode it with the JPEG decoder of Windows (in the test project of the application) | JFIF header; baseline; 8 bits; three components without subsampling; quantisation tables = annex K values multiplied by 0.2 and rounded; per pixel the decoded image differs from the input by no more than the quantisation error calculated for these tables plus 4 levels (of 255) for the rounding of the decoder of Windows (OP-125); the image directory holds the values of SRS-PRV-012 | SRS-PRV-011, SRS-PRV-012 |
| TC-U-60 | Write shot data from constructed property lists: every entry of table 1 of the SRS with every value named there; values the table does not name; missing and empty entries; `SHUTTER` and `APERTURE` without `SH_DESC` and `AP_DESC`; `TIME` 0; a fixed focal length and a zoom lens; entries that are not to be transferred; X3F file names with ASCII characters only and with umlauts; values that are not valid numbers or do not fit the number format of their field | Every field as in table 1; fields without a usable entry are absent; `ExifVersion` 2.3 in an EXIF directory; capture time without conversion of the time zone; for the zoom lens the aperture at the long end is written as unknown; no lens name; no field for the entries of SRS-MET-006; `OriginalRawFileName` as ASCII for a name of ASCII characters only and in UTF-8 with the type BYTE for a name with umlauts; a value that is not a valid number or does not fit leaves out only its field, and the DNG is written | SRS-MET-001, SRS-MET-002, SRS-MET-003, SRS-MET-004, SRS-MET-005, SRS-MET-006 |

### 6.2 Unit tests of the run

These tests work in temporary folders with small files; the conversion itself
is replaced by a stand-in where the test case does not need it. The part of
TC-U-70 with a subdirectory without the right of access sets access rights; it
lies in the test project of the application.

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-U-70 | Add to the file list: single files; a directory with subdirectories, once with and once without the option; then change the option; files named `.x3f`, `.X3F`, `.X3f`, `.jpg`, `.x3f.bak`; with the option, a directory that holds a hidden X3F file, an X3F file of the system, a hidden subdirectory, a subdirectory of the system and a subdirectory without the right of access, each with X3F files; a directory with a junction that leads back to it | Only X3F files are listed; subdirectories only when the option was set at the moment of adding; changing the option afterwards changes nothing; the hidden and the system files and the files of the hidden, the system and the inaccessible subdirectory are not listed, without a message, and the other files of the directory are listed; the junction is not followed | SRS-JOB-001, SRS-JOB-002 |
| TC-U-71 | Add a file twice: individually and then with its directory, and the other way round; remove files; empty the list | The file is listed once; the way it was added first decides its target path; removed files are gone; the list is empty | SRS-JOB-003, SRS-UI-003 |
| TC-U-72 | Compute target paths: no target directory; individually added file; file of an added directory at its top level and three levels down; added directory is the root of a drive | Beside the X3F file; directly in the target directory; target directory + name of the added directory + relative path; for the drive root target directory + relative path; the name is that of the X3F file with the extension `.dng` | SRS-JOB-004, SRS-JOB-005, SRS-JOB-006, SRS-JOB-007, SRS-JOB-009 |
| TC-U-73 | Apply each rule for an existing target file with: no file present; the file present; the file and `(1)` present; the file, `(1)` and `(3)` present | Skip: result "skipped". Overwrite: the target path itself. Rename: `<name> (1).dng`, `<name> (2).dng`, `<name> (2).dng` | SRS-JOB-010 |
| TC-U-74 | Plan a run with three files that have the same target file, under each rule; execute it several times with stand-in conversions that finish in different orders | The first in the file list is written under the name; for the others the file counts as existing; the results are the same in every execution | SRS-JOB-011 |
| TC-U-75 | Compute the number of conversions at the same time for combinations of processors (1, 4, 16), free memory and memory demand, among them free memory below the demand of one conversion | The smaller of both limits, at least 1 | SRS-JOB-014 |
| TC-U-76 | Execute runs with stand-in conversions that succeed, fail, are skipped and are cancelled, with and without notes | Every file has exactly one result; a failure has a cause; a skipped file names the existing target file; the other files are not affected; notes are passed on; the start of each file is announced before its result, that of a skipped one not. An exception of a handler of the start ends the run, also when another file waits for that one | SRS-JOB-015, SRS-JOB-018, SRS-JOB-019, SRS-JOB-025 |
| TC-U-77 | Follow the progress of a run with stand-in conversions that report their steps | The progress is the mean of SRS-JOB-022; it never decreases and ends at 1 | SRS-JOB-022 |

### 6.3 Unit tests of the application

The logic behind the main window is tested with stand-ins for the dialogs, the
settings folder, the help, the system information, the clock and the reading
of the shot data, the camera image and the histogram.

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-U-80 | Start with an empty settings folder | The options have the values of a fresh installation | SRS-UI-007, SRS-SET-005 |
| TC-U-81 | Change every option, the target directory and the language; start anew; add files before the restart; change settings alternately with two stores for the same folder; save while the file is missing, damaged or cannot be replaced | Every value is read back; the settings file lies in the folder `Merrill Converter` of the application data directory; the file list is empty after the restart; each store changes only its own setting; when the file is missing or damaged, the settings of the window are stored; when it cannot be replaced, it stays as it was, without a temporary file | SRS-SET-001, SRS-SET-002, SRS-SET-003, SRS-SET-004 |
| TC-U-82 | Start with a settings file that is empty, cut off, not JSON, or holds unknown and missing entries or text with half of a character that consists of two | The application starts; unreadable or missing values are those of a fresh installation | SRS-SET-005 |
| TC-U-83 | Choose a target directory and remove it again | The option is empty; the target paths lie beside the X3F files | SRS-UI-008 |
| TC-U-84 | Select files with constructed shot data: fixed focal length, zoom lens, without lens entries; a file whose shot data cannot be read; several files at once | Camera model, exposure time, aperture and ISO value; lens as "19 mm F2.8" and "17-50 mm F2.8"; a message in place of the shot data for the unreadable file; with several files selected, the shot data of the first selected file | SRS-UI-009, SRS-UI-010, SRS-UI-011 |
| TC-U-85 | Execute a run with stand-in conversions and observe the state of the window logic | During the run: adding, removing, emptying, the options and start are not available, cancel is, and the language can be changed; the progress is passed on. Afterwards: every file shows its result with cause and notes, the skipped one the directory of the existing target file; the four counts are correct; no log file is written | SRS-UI-004, SRS-UI-005, SRS-UI-012, SRS-UI-013 |
| TC-U-86 | Ask to close the window during a run, answering the confirmation once with no and once with yes; the same with the run ending while the question is open; ask to close without a run | The question names both answers. No: the run continues. Yes: the run is cancelled, then the window closes. Run ended meanwhile: yes closes the window at once, and no later run closes it. Without a run: no question | SRS-UI-014 |
| TC-U-87 | Start without a stored language with the Windows display language German, Austrian German, English and French; start with a stored language | German, German, English, English; the stored language wins | SRS-UI-016 |
| TC-U-88 | Change the language in the running application | The choice is stored; the texts stay in the old language until the next start; the application shows the hint that the change takes effect at the next start | SRS-UI-017 |
| TC-U-89 | Compare the German and the English text resources; request the text of every cause code and every note code of the library in both languages | Both languages hold the same keys and no empty text; every code has a text in both languages | SRS-UI-015, SRS-JOB-020 |
| TC-U-90 | Trigger the help with the language German and English | The help service is asked to open the start page of that language | SRS-UI-021, SRS-HLP-002 |
| TC-U-91 | Start the application logic with a stand-in clock: the main window is ready after 0.5 seconds; after 3 seconds | The splash screen closes after 2 seconds; after 3 seconds. The main window is shown only when the splash screen closes | SRS-ART-005 |
| TC-U-92 | Change settings while the stand-in of the settings folder fails to store them: several changes with the same cause, then with another cause, then the same cause again after a successful change; in German and in English | Every changed setting stays in effect; a message that the settings cannot be stored, with the message of Windows, appears once for each new cause and again after the success; the message is in the language of the user interface | SRS-SET-007 |
| TC-U-93 | Add a directory that does not exist with the directory dialog; drag a directory without the right to read it together with a file and a readable directory; drag a path that does not exist together with a file; drag 2, 5, 6 and 8 paths that do not exist together with a file; in German and in English | Nothing is added from the unreadable directory; the dragged file and the files of the readable directory are added; one message names the directory, with the message of Windows, in the language of the user interface; another names the path that was not found; for several paths there is one message with the number of the paths, the first five with their reasons and the number of the others | SRS-UI-023, SRS-UI-043 |
| TC-U-94 | Trigger the help while the stand-in of the help service cannot open the page, in German and in English; ask the help service to open a page that does not exist | A message names the help page of the language of the user interface; the help service reports the failure | SRS-HLP-008 |
| TC-U-95 | Read the splash image out of the built application; create the splash window | The image is byte for byte the file that Higgsfield delivered (SHA-256) and contains the C2PA data with the mark of Higgsfield; the window scales it to 1280 x 720 pixels for a display of 640 x 360 device-independent pixels | SRS-ART-017 |
| TC-U-96 | Compute the place of a window for work areas that are large enough, too low and too small, for a window that is partly outside, for a taskbar at the left and at the top and for a second monitor; create a window that is larger than the screen, also in its smallest size, and one that fits | The window lies inside the work area, is not larger than it and is moved only as far as necessary; the window that is too large lies inside before it is shown; the window that fits keeps its size, its place and its smallest size | SRS-UI-024 |
| TC-U-98 | Switch the colour noise reduction off and on again, once with the luminance noise reduction on and once with it off; start anew while the colour noise reduction is off; read a settings file of version 0.1.0, which has no entries for the luminance noise reduction and the blue tone adjustment; from version 0.3.0 on also a settings file of version 0.2.0 in which the blue tone adjustment is off | While the colour noise reduction is off, the option for the luminance noise reduction is not available; it keeps its value, also over the restart. With the settings file of version 0.1.0 it is on, the blue tone adjustment is on (off in version 0.2.0), and all other options have their stored values. With the settings file of version 0.2.0 the blue tone adjustment stays off (OP-173) | SRS-UI-025, SRS-UI-007, SRS-SET-001 |
| TC-U-101 | With stand-ins for the reading of the camera image and for the histogram that end only when the test lets them: select a file, then another one before the first is ready; select several files; remove the selection; select a file during a run; let either of the two fail; go through 20 files quickly; remove several selected files while the list reports a new selection after each one; images with each rotation and in both colour spaces; shares of 0, 0.00001, 0.0032 and 1; in German and in English | The shot data appear at once; the late results of the first file are never shown, and its work is cancelled; the first of several files counts; without a selection there is neither preview nor histogram; of the 20 files only the last one is read, also for the shot data, of the removed ones none; a failure gives a message in the place of the one that failed, the other is shown; the image is upright, a colour in Adobe RGB has the sRGB value calculated by hand (tolerance 2 of 255); the shares appear as 0.00 %, less than 0.01 %, 0.32 % and 100.00 % in the notation of the language | SRS-UI-026, SRS-UI-028, SRS-UI-030, SRS-UI-031 |
| TC-U-102 | Create the main window in the sizes 1040 x 680 and 760 x 620 with a list of files without a result, converted, failed and skipped, and with a selected file | Every row is 24 device-independent pixels high; there is no gap between the rows; preview, all shot data, the histogram with its line below and at least three rows without a result lie completely in the visible area in both sizes | SRS-UI-029, SRS-UI-032 |
| TC-U-106 | With stand-in conversions: select files in another order than that of the file list, among them files with and without a result of an earlier run, and start a run with the selection; look at the control without a selection and during a run | Only the selected files are converted, in the order of the file list; the others keep their results; the counts are those of this run; the control is not available without a selection and during a run | SRS-JOB-013, SRS-UI-005, SRS-UI-033 |
| TC-U-107 | After a run with files of all four results repeat the failed and cancelled ones, with each of the three rules for an existing target file; change an option before; look at the control when no file has such a result | Only the failed and cancelled files are converted, with the changed option; the converted ones are neither written again nor a second time under another name; without such a file the control is not available | SRS-JOB-013, SRS-UI-034 |
| TC-U-108 | With a stand-in for the Explorer: open the DNG file of a converted, a renamed, a skipped and a failed file, of a file without a result and with several files selected; after the DNG file and after its directory have been deleted; during a run. Open the target directory when it is set, not set and missing; paths with blanks, commas and umlauts; messages in German and in English | The stand-in gets the right file, after its deletion the directory; for the missing directory a message names it and nothing is created; for the failed file, the file without a result and without a target directory the control is not available | SRS-UI-035, SRS-UI-036, SRS-UI-040 |
| TC-U-109 | Open the large preview with images of each rotation, in sRGB and Adobe RGB, larger and smaller than the window, in windows of different sizes; go to the previous and the next file, also at both ends of the list; an image that cannot be read; open it twice and while it is minimised; close it with Esc and with the main window; during a run | The whole image is upright, undistorted, in the right colours and not larger than its own pixels; the selection and the keyboard focus of the file list follow; at the ends nothing happens; a message in place of the unreadable image; there is one window only | SRS-UI-037, SRS-UI-038, SRS-UI-040 |
| TC-U-110 | Create the main window in the sizes 1040 x 680 and 760 x 620 with failed files and a selection; open the context menu of the file list without a selection, with one and with several selected files, and during a run | All controls lie completely in the window and do not overlap; at least three rows of the file list are visible; the options fit without scrolling when the path of the target directory needs one line; the entries of the menu are available under the same conditions as the controls | SRS-UI-029, SRS-UI-039 |
| TC-U-111 | With a stand-in for the Explorer that does not return until the test lets it: open the target directory twice and the DNG file, convert files meanwhile, then let it return with a failure and open the target directory again; let it throw an unexpected exception; look at the mouse pointer of the main window | The commands return at once; the target directory is asked for only once, the DNG file all the same; the run ends; the state "is being opened" lasts until the last call has returned, and the mouse pointer shows it; then the messages appear; the calls run on a thread with a single-threaded apartment; the exception gives the message | SRS-UI-041 |
| TC-U-112 | With a stand-in for a drive that does not answer until the test lets it: add a directory and meanwhile a second one, and try to start a run; empty the list while files are being added and add another file; end the adding with "Cancel"; select two files one after the other; start a run and cancel it, or close the window, before the target files are determined; start a run and create a target file before the drive answers; let the search for target files fail with an unexpected exception | All commands return at once; no run starts before the adding has ended; the second directory appears before the first; after the list has been emptied, nothing of the adding before arrives; after "Cancel" neither, but the files in the list stay and a run can start; only the shot data of the second file are shown; the cancelled run ends with "cancelled" for every file and the window closes, both without an answer of the drive; the target file is found; the exception gives every file the result "failed" | SRS-UI-041, SRS-UI-042 |
| TC-U-113 | Colour mode for synthetic data whose property list names the colour mode of the file header, another one that the camera data know, one that they do not know, and none, with the colour matrix of the colour mode switched on | The matrix of the mode that the property list names; for the unknown and the missing one that of the file header. When the camera data know neither: matrix unchanged, with the note | SRS-COL-004, SRS-COL-018 |
| TC-U-114 | Convert synthetic data in the colour mode Neutral with the four combinations of the switches for the blue tone adjustment and the colour matrix of the colour mode, in German and in English; read all colour profiles of the DNG with a reader of the test project that is written after the DNG specification; repeat with the colour mode Standard, whose matrix is the unit matrix, without a matrix of the colour mode with one that cannot be inverted and with one whose inverse does not fit the number format, each with the switch on and off | Four profiles with the names of SRS-COL-020 in the required order; the main profile is the one of the switches; each name stands for the same matrices and the same hue table in all four DNGs; all other fields of the profiles are equal. Standard: four profiles, equal in pairs apart from the name; the main profile is one without the blue tone adjustment, whatever its switch says (SRS-COL-022). Without a usable matrix: two profiles, and the note only with the switch on | SRS-COL-013, SRS-COL-015, SRS-COL-017, SRS-COL-019, SRS-COL-020, SRS-COL-021, SRS-COL-022 |
| TC-U-115 | Apply the tone curve of the preview images to 20,000 random colours, to greys, to colours with two equal values and to values below 0 and above 1 | The largest and the smallest value are those of the curve; the hue of the HSV model is the same as before; equal values stay equal, grey stays grey | SRS-PRV-007, SRS-PRV-016 |
| TC-U-116 | Write a file without the right to replace an existing one: a file with its name appears during the writing, without other paths and with 1 and 3 other paths of which only the last is free; no file appears; a directory has the name | The existing files stay unchanged; without other paths nothing is written, otherwise the file gets the free path; without an obstacle it gets its name; the directory gives the cause "write failed"; no temporary file is left | SRS-JOB-010, SRS-JOB-012 |
| TC-U-117 | Convert synthetic data with cyan and blue areas in each of the colour modes Standard, Vivid, Neutral, Portrait, Landscape and FCBlue, with both switches in both positions; the property list names the mode of the file header, none, or one that the camera data do not know; repeat with Neutral in the property list and Standard in the file header, and the other way round | With the switch of the blue tone adjustment on, the main profile has the hue table and the preview images the shifted hues only when the colour mode according to SRS-COL-018 is Neutral. For every other mode the DNG is the same, byte by byte, as with the switch off. All DNGs contain the four profiles in the order of SRS-COL-020, and each name stands for the same hue table. No note is given | SRS-COL-017, SRS-COL-019, SRS-COL-022, SRS-PRV-015 |
| TC-U-118 | Write content through the stream that brings it to the disk in parts, in single writes of 1 byte up to the whole content; cancel during a flush in the middle of one long write; write a file of more than two parts of 8 MB; cancel between two writes of a writer that does not check the signal itself; write files whose names have 218, 219 and 255 characters | The content arrives unchanged and is flushed after every full part. After the cancel no further part is written, and no file remains. The files with the long names are written | SRS-JOB-012, SRS-JOB-017 |
| TC-U-119 | End the Windows session during a run, with conversions that react to the cancellation and with one that does not; end it without a run | The run is cancelled without a question; the wait ends with the conversions, or after the given time; the window may close; without a run there is no wait | SRS-UI-044 |
| TC-U-120 | Execute a run and record when Windows is kept from going to sleep | From the start of the run to its end, not before and not afterwards | SRS-JOB-024 |
| TC-U-121 | Read camera data whose chain of entries is broken: wrong identifier, length 0, too small and too large, bytes behind the last entry, last entry cut off; files with a decoded length, a row width, a number of matrix dimensions that the data cannot hold; camera data and a property list with 5,000 entries that all name the same long text; 2,000 entries that all name the same long list of texts or of dimensions | Result "failed" with the cause "camera data missing"; the damaged property list counts as empty; the memory used stays far below what the damaged values demand | SRS-X3F-011, SRS-X3F-016, SRS-X3F-017 |
| TC-U-122 | Execute runs with stand-in conversions that wait, succeed, fail and are skipped, cancel a run; look at the symbols of the file list in the real window | Each file goes from waiting through converting to its result; after a cancel no file waits; a file outside the run keeps its result; each state has a symbol of its own | SRS-UI-045 |
| TC-U-123 | Create the main window with a selected file, without a selection and with an empty list | The hints appear only in place of what is missing and lie completely in their areas | SRS-UI-046 |
| TC-U-124 | Look at the options in German and in English; change all options, the target directory and the language and reset the options; the same without a changed option and during a run | Every option has an explanation of its own as tooltip, also when it is locked; the four groups have their names; after the reset the options have the values of a fresh installation, target directory and language are unchanged, and this is stored; otherwise the command is not available | SRS-UI-047, SRS-UI-053 |
| TC-U-125 | Change the width of the main window; give a column a width of its own and change the width of the window again; fit a column to its content | The columns fill the list each time; directory and result share the change; the chosen width stays, and the result takes the rest at once | SRS-UI-048 |
| TC-U-126 | Create the main window in the sizes 1040 x 680 and 760 x 620 in German and in English and collect the letters for Alt; call a letter of an option, of the choice of the rule and of a button in both sizes; type the letters without Alt with the focus on an option; hold Esc down; compare the keys with their commands and the tooltips | No letter occurs twice, and each occurs in its text; the option changes, the choice gets the focus, the button acts; without Alt nothing changes; the repetitions of Esc do not reach the command; every key has its command, and the tooltips name the keys | SRS-UI-049 |
| TC-U-127 | Look at the state of the button in the taskbar before, during and after a run; end a run normally and by closing the window | The progress is shown during the run only; the end of the run is announced, except when the window closes | SRS-UI-050 |
| TC-U-128 | With a clock of the test: runs with progress at different speeds, with skipped files and without a finished file; texts from seconds to hours in both languages | No estimate before the first file has ended; the estimate is the time since the start extended to the rest, without the skipped files; it changes at most once per second and is rounded | SRS-UI-051 |
| TC-U-129 | Open a question and a message of the application; answer with each button and by closing the window | The question has both answers, the one that changes nothing has the focus and counts for Enter and Esc, and closing means the same; the message has one button | SRS-UI-052 |
| TC-U-130 | Compare the places of all parts of the main window before, during and after a run in the sizes 1040 x 680 and 760 x 620; measure the longest texts of the progress in both languages | Nothing moves and nothing changes its size; the texts have room in the smallest window | SRS-UI-054 |
| TC-U-131 | Ask the automation interface of Windows for the names of all controls and rows in both sizes; calculate the contrast of the secondary text in both modes; look at the commands for the list before and during a run | Every name is a text, neither a symbol nor the name of a class; a row has the name of its file and its result; the contrast is at least 4.5 : 1; the locked commands are grey | SRS-UI-055 |
| TC-U-132 | Open the large preview in the middle and at both ends of the list; switch between the whole image and the actual size, also before the image has been read | Place in the list and title are right; at the ends the arrow that leads out of the list is not available; in the actual size one pixel of the image is one pixel of the screen, and the middle is visible | SRS-UI-056 |
| TC-U-133 | Close the main window with a changed size and place and open it again; the same with a place outside all monitors; store and read the entry, also incomplete, with impossible values and when it cannot be stored | Size and place are those of the last time; the window always appears on a monitor; an unusable entry is ignored as a whole; no message | SRS-SET-008 |

### 6.4 File tests

They run for every test file that is present: the acceptance test set and, in
addition, the private shots. TC-F-08, TC-F-12, TC-F-15 and TC-F-16 use file locks,
access rights and the system information of Windows; they lie in the test
project of the application, like the decoding in TC-U-54.

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-F-01 | Read every test file | Files of the format versions 2.3 and 3.0 are read; rotation, white balance setting and colour mode from the file header, the property list, the camera data and a raw image in the size of the stored image are present | SRS-X3F-002, SRS-X3F-006 |
| TC-F-02 | Convert every test file with the option sets R1 and R2 and compare with the reference DNG | Identical: the layer values of the whole stored image, `BlackLevel`, `WhiteLevel`, `ActiveArea`, `Orientation`, all shot data fields. Equal within the accuracy of the number format: the values of the gain maps, `AsShotNeutral`, `ColorMatrix1`, `ForwardMatrix1`, `CameraCalibration1`, `BaselineExposure`, `ProfileToneCurve`. Small preview image, by way of the calculation of the test project (section 5.4): no pixel differs by more than 1 of 255. JPEG preview image: the same size; its content is verified with synthetic data (TC-U-52, TC-U-54). `PreviewColorSpace` of both preview images: 2 (sRGB), not compared with the reference DNG (section 5.4) | SRS-X3F-007, SRS-PRC-001, SRS-PRC-003, SRS-PRC-004, SRS-PRC-009, SRS-PRC-011, SRS-PRC-012, SRS-PRC-016, SRS-PRC-019, SRS-PRC-022, SRS-COL-002, SRS-COL-003, SRS-COL-004, SRS-COL-007, SRS-MET-001, SRS-PRV-007, SRS-PRV-016 |
| TC-F-03 | Convert every test file with the option set R3, the luminance noise reduction switched off, and compare with the reference DNG | Layer values identical (tolerance 0, OP-134); everything else as in TC-F-02 | SRS-PRC-006, SRS-PRC-008, SRS-PRC-027 |
| TC-F-04 | Decode the raw image of every DNG written in TC-F-02 with the lossless JPEG decoder of the test project. TC-F-02 and TC-F-04 are executed by one test method per file, so that each file is converted once | Identical to the layer values that the processing produced | SRS-DNG-006 |
| TC-F-05 | Convert a test file whose format version in the file header is changed to 2.2 | The DNG is identical to that of the unchanged file | SRS-X3F-004 |
| TC-F-06 | Convert a test file in which, one at a time, the type of the camera data and the format of the raw image are changed to another value | Result "failed", cause "camera not supported" | SRS-X3F-005 |
| TC-F-07 | Convert a test file cut off at a quarter, at half and 100 bytes before its end; a file of 3 bytes; a file with a damaged raw image | Result "failed" with a cause that names what is missing or cannot be read; no exception leaves the library; no file remains in the target folder | SRS-X3F-009, SRS-JOB-015, SRS-JOB-016 |
| TC-F-08 | Convert a test file that is marked read-only, and one that another program holds open for reading; compare content, size and time of last change of the source before and after | Converted; the source file is unchanged | SRS-X3F-012 |
| TC-F-09 | Read the shot data for display from every test file and from a test file with a damaged raw image | Camera model, lens, exposure time, aperture and ISO value equal the values of the reference DNG; the file with the damaged raw image gives the same values as the undamaged one | SRS-X3F-013 |
| TC-F-10 | Execute a run with all test files, a file that is not an X3F file under the name `.x3f` and a cut-off file, into a target directory that does not exist, with files from a directory with subdirectories | The target directory and the subdirectories are created; every test file is "converted" at its target path; the two defective files are "failed" with their cause; the run completes | SRS-JOB-008, SRS-JOB-013, SRS-JOB-015 |
| TC-F-11 | Execute a run and observe the target folder until it ends; repeat it with the rule "overwrite" over existing DNG files, observing them | At no time does a file under a final name exist that is not a complete DNG; with "overwrite" the old file stays readable and complete until the new one replaces it; no temporary file is left | SRS-JOB-012 |
| TC-F-12 | Execute a run whose target file is held open by another program without sharing (rule "overwrite"), and one into a target directory without the right to write | Result "failed" with the cause code of the failure to write, which may carry the message of Windows; no partly written file remains; the other files of the run are converted | SRS-JOB-016 |
| TC-F-13 | Start a run with 12 files (test files, copied under other names where fewer are present) and cancel it while conversions are in progress; measure the time until the run has ended | The run ends within 2 seconds; files that were complete stay and are valid DNGs; no temporary and no partly written file remains; stopped and not started files have the result "cancelled"; every file has exactly one result | SRS-JOB-017, SRS-JOB-018 |
| TC-F-14 | Convert a test file and record the progress reports of the library | At least one report after each step of section 2 of the SRS; the values rise and end at 1 | SRS-JOB-021 |
| TC-F-15 | Execute a run with 8 files (test files, copied under other names where fewer are present) on a computer with at least 4 processors and record how many conversions are in progress at the same time | More than one at the same time; never more than the limit of SRS-JOB-014 for this computer | SRS-JOB-014 |
| TC-F-16 | Convert a source file that does not exist, and a copy of a test file that another program holds open without sharing | Result "failed" with the cause "source file not readable", which may carry the message of Windows; no exception leaves the library; no file remains in the target folder | SRS-X3F-014 |
| TC-F-17 | Convert every test file with the option set R3 and the luminance noise reduction switched on, once with and once without the desaturation of dark tones; compare with the values after the replacement of the defective pixels and with the conversion without the luminance noise reduction | Without the desaturation of dark tones, for every pixel of the active area that is not marked as saturated and reaches no limit of the number format: the weighted mean of SRS-PRC-025 equals that of the values after the replacement of the defective pixels, apart from rounding. In both conversions the levels, the values outside the active area, the size and all fields apart from the preview images are the same as without the luminance noise reduction | SRS-PRC-025 |
| TC-F-18 | Read the camera image of every test file and decode it with the JPEG decoder of Windows | An image of 4704 x 3136 pixels for every file; the rotation agrees with `Orientation` of the reference DNG; the colour space is the one of the property list | SRS-X3F-015 |
| TC-F-19 | Compute the histogram of every test file and compare it with a simple computation in the test project that follows section 3.14 of the SRS pixel by pixel in double precision | For each of the four curves the classes differ in total by at most 0.01 % of the pixels (values on the border of two classes); the shares of the saturated pixels are equal | SRS-HIS-001, SRS-HIS-002, SRS-HIS-003, SRS-HIS-005 |
| TC-F-20 | Convert every test file that was taken in Adobe RGB with the default options but without the desaturation of dark tones, which computes the brightness with the colour matrix; with and without its entry `COLORSPACE` | `ColorMatrix1` is that of the reference DNG converted from sRGB to Adobe RGB; `ForwardMatrix1` keeps the white point of the reference DNG (equal row sums) and differs from it otherwise; layer values, white balance, levels, gain maps, orientation and shot data are the same in both DNGs; in the small preview image, greys stay the same within 2 of 255 and the colours are stronger over the whole image | SRS-COL-014 |
| TC-F-21 | Convert every test file with the default options, with and without the blue tone adjustment | Layer values, levels, gain maps, matrices, tone curve, orientation and shot data are the same in both DNGs; for files in the colour mode Neutral only the main profile of the DNG with the option has the two fields of the hue table, with the same values for every file; for all other files both DNGs are the same; in the small preview image no pixel in which red is the largest value differs by more than 1 of 255, and the images of shots with sky in the colour mode Neutral differ | SRS-COL-015, SRS-COL-016, SRS-COL-017, SRS-COL-022, SRS-PRV-015 |
| TC-F-22 | Convert a file of the acceptance test set with each of the three rules while its target file exists, and once while it does not | The result "converted" names the DNG file that was written, for "rename" the one with the number; the file exists there. With "skip" the result names the existing file and nothing is written | SRS-JOB-023 |
| TC-F-23 | Convert a file of each camera and each colour mode, among them one whose header and shot data name different modes, with the four combinations of the two switches, with the default options and without the desaturation of dark tones | Four profiles in every DNG; a profile has the same values in all DNGs of a file, whether it is the main profile or not; the main profile is the one of SRS-COL-019. With the default options the layer values depend only on the switch of the colour matrix, without the desaturation of dark tones on neither of the two | SRS-COL-018, SRS-COL-019, SRS-COL-021, SRS-COL-022 |
| TC-F-24 | Compute the SHA-256 checksums of the files of the acceptance test set | There are 7 files, each with the checksum of the list `tools/acceptance-test-set.json`. A missing file fails the test, unless `MERRILLCONVERTER_TESTDATA` names another folder | URS-ACC-004, URS-ACC-005 |
| TC-F-25 | Convert a file of the acceptance test set with each of the three rules while the target file and the one with `(1)` exist, but the check at the start of the run does not report them | Skip: result "skipped" with the existing file. Overwrite: the target file is replaced. Rename: `<name> (2).dng`. All other existing files stay unchanged | SRS-JOB-010 |

### 6.5 Manual tests of the main window

Executed on the development computer with the application installed from the
MSI package.

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-M-01 | Start the application and look at the main window | One window with file list, conversion options, shot data, places for preview and histogram, controls to start and cancel, progress display. All ten options of SRS-UI-006 are visible together without opening another window. They stand in the groups target, noise, colour and border. The title bar shows the name of the application, the window its version | SRS-UI-001, SRS-UI-006, SRS-UI-022, SRS-UI-053 |
| TC-M-02 | Add files with the file dialog; add a directory with the directory dialog; drag files and a directory from the Explorer into the window; remove selected files; empty the list and look at it | Each way adds the X3F files to the file list; other files are ignored without a message; a frame around the list shows that the files can be dropped; removing and emptying work; the empty list says how files are added | SRS-UI-002, SRS-UI-003, SRS-UI-046, SRS-JOB-002 |
| TC-M-03 | Select files of each camera in the file list; select a file that is not an X3F file but is named `.x3f` | Camera model, lens (for example "19 mm F2.8"), exposure time, aperture and ISO value of the selected file; for the unreadable file a message in their place | SRS-UI-009, SRS-UI-010, SRS-UI-011 |
| TC-M-04 | Choose a target directory with the directory dialog; remove it again | The directory is shown; after removing, the option is empty | SRS-UI-008 |
| TC-M-05 | Execute a run with the acceptance test set, a defective file and a file whose DNG exists (rule "skip"); before its end go to another application | Progress as the number of finished files and as a bar that moves evenly and also while a single file is converted, with a plausible remaining time; the files wait, are converted and get their result, each with its symbol; the button in the taskbar shows the progress and flashes at the end; each file shows its result, the defective one its cause, the skipped one the directory of the existing DNG (complete in the tooltip); at the end the counts of the four results; no log window and no log file | SRS-UI-004, SRS-UI-005, SRS-UI-012, SRS-UI-045, SRS-UI-050, SRS-UI-051, SRS-JOB-021, SRS-JOB-022 |
| TC-M-06 | During a run: try to change the file list and the options; cancel. Start again and close the window, answering no, then yes | List and options cannot be changed; cancel ends the run at once; closing asks; "no" continues; "yes" cancels and closes; no unfinished file remains | SRS-UI-013, SRS-UI-014, SRS-JOB-017 |
| TC-M-07 | Change all options, the target directory and the language; move the window and change its size; close and start the application | The options, the target directory and the language are as set; the window has its size and its place; the file list is empty | SRS-SET-001, SRS-SET-002, SRS-SET-004, SRS-SET-008 |
| TC-M-08 | Go through the whole window, all dialogs, causes and notes in German and in English; change the language | Every text is in the chosen language; no text is cut off; after the change the application says that it takes effect at the next start, and after the restart the language has changed | SRS-UI-015, SRS-UI-017 |
| TC-M-09 | Delete the settings file; start the application on a Windows with German display language | The window is in German | SRS-UI-016 |
| TC-M-10 | Look at window and controls; switch the app mode of Windows between light and dark | Fluent design with the standard controls; the window follows the mode, at the latest after a restart of the application; all texts and symbols stay readable in both modes | SRS-UI-018, SRS-UI-019 |
| TC-M-11 | Set the display scaling to 100 %, 150 % and 200 %, each time with the application running and with a new start; if a second monitor with another scaling is available, move the window between the monitors | Texts and symbols are sharp at every scaling; nothing is cut off or overlaps; the window with its title bar lies completely on the screen, and all controls can be reached, the options if necessary by scrolling | SRS-UI-020, SRS-UI-024 |
| TC-M-12 | Open the help from the main window in German and in English | The default browser shows the help page in the language of the user interface, from the installation directory | SRS-UI-021, SRS-HLP-002 |
| TC-M-13 | Start the application several times and measure with a stopwatch how long the splash screen is visible | A window without title bar and frame in the centre of the primary monitor shows the splash image, the name "Merrill Converter" and the version that the main window shows; it offers no control, stays for at least 2 seconds, closes by itself, and the main window appears | SRS-ART-003, SRS-ART-004, SRS-ART-005, SRS-ART-006 |
| TC-M-14 | Look at the icon at the program file in the Explorer in the views from small to extra large, in the title bar and in the taskbar; repeat in the light and in the dark mode of Windows | The same icon everywhere, the motif on a light tile with rounded corners; it is recognisable in every size and in both modes; in the title bar it stands beside the name of the application | SRS-ART-007, SRS-ART-008, SRS-ART-009, SRS-ART-012 |
| TC-M-15 | Select files of each camera, among them one in portrait format, one with the colour space Adobe RGB and one with overexposed areas; go through the list quickly with the arrow keys; select files during a run; select a file that is not an X3F file but is named `.x3f`; repeat in the smallest window size, in the light and in the dark mode | The preview shows the whole image upright and in the colours in which a program with colour management shows the camera image; the histogram fits the image, its curves can be told apart in both modes; the window stays responsive, and preview, histogram and shot data always belong to the selected file; for the unreadable file messages in their places; nothing is cut off | SRS-UI-001, SRS-UI-026, SRS-UI-027, SRS-UI-028, SRS-UI-029, SRS-UI-030, SRS-UI-031 |
| TC-M-16 | Convert only some files of a list; repeat failed files after their cause has been removed; open the DNG file and the target directory in the Explorer; open the large preview with the mouse and with the keyboard and go through the list, look at an image in its actual size and move it; use the context menu; use the keys of SRS-UI-049; do all of this also during a run where it is available; in the light and in the dark mode and in the smallest window size | Everything acts on the expected files; the Explorer opens in front with the DNG file marked; the large preview is sharp and quick; all controls are readable and understandable without the help | SRS-UI-033, SRS-UI-034, SRS-UI-035, SRS-UI-036, SRS-UI-037, SRS-UI-038, SRS-UI-039, SRS-UI-040, SRS-UI-049, SRS-UI-056 |

### 6.6 Installer tests

In the Sandbox, unless stated otherwise. For TC-S-04 and TC-S-05 a second MSI
package with a higher version number is built.

For version 0.1.0 the project owner has tested the MSI package (state of
2026-12-22) and found no fault; which of the test cases this covers is not
recorded one by one. The remaining test cases are omitted for this version
(OP-148). They apply again to later versions. The licence page of the installer
(OP-151) was added after that test. The part of TC-S-01 that concerns it is
therefore carried out for 0.1.0 as well.

For version 0.2.0 all of these test cases are omitted (OP-169). The automated
installer check and the update from 0.1.0 for the current user take their place.
For version 0.3.0 they are omitted as well (OP-176); the automated installer check,
also with the update from 0.2.0, takes their place. For version 0.4.0 the rest of them
is omitted (OP-184), after the project owner has installed a test package with the
dialogs; the automated installer check, also with the update from 0.3.0, takes its
place. They apply again to later versions.

| ID | Test | Expected result | Verifies |
|----|------|-----------------|----------|
| TC-S-01 | Look at the MSI package: number of files to deliver, platform, signature; go through the dialogs of the installer | One MSI package for x64; no digital signature; all dialogs in English; a choice between current user and all users, with the current user preselected; the installation directory can be chosen; the option for a desktop icon is offered and not selected. The second dialog shows the notice on warranty and liability and the licence terms of the Microsoft files with their names; the check box is not selected, and "Next" is available only while it is selected. The headings of the page are numbered from part 1 to part 5 | SRS-INS-001, SRS-INS-002, SRS-INS-003, SRS-INS-004, SRS-INS-007, SRS-INS-013, SRS-INS-015, SRS-GEN-020 |
| TC-S-02 | Install for all users with the proposed values; start the application from the start menu; convert a test file | Proposed directory `%ProgramFiles%\Merrill Converter`; start menu entry present; no desktop icon; help pages in both languages and licence files are installed; the application starts and converts on a Windows without .NET | SRS-INS-003, SRS-INS-004, SRS-INS-005, SRS-INS-006, SRS-INS-011, SRS-GEN-001 |
| TC-S-03 | On the development computer: install for the current user with the option for a desktop icon selected; start; uninstall | No request for administrator rights appears; proposed directory `%LocalAppData%\Programs\Merrill Converter`; start menu entry and desktop icon are created; the application starts | SRS-INS-002, SRS-INS-003, SRS-INS-004, SRS-INS-005 |
| TC-S-04 | Install version A for all users, change settings, install the newer version B for all users. Then install version A again | B replaces A: one entry in the list of installed apps, the files of B in the directory; the settings are unchanged. The installation of A over B is refused | SRS-INS-008, SRS-INS-009, SRS-SET-006 |
| TC-S-05 | Install version A for the current user and the newer version B for all users | A is not replaced: both are installed, as SRS-INS-008 states | SRS-INS-008 |
| TC-S-06 | With a desktop icon and changed settings: uninstall with the uninstall function of Windows | Installation directory, start menu entry and desktop icon are removed; the settings file is still present and unchanged | SRS-INS-012, SRS-SET-006 |
| TC-S-07 | With the networking of the Sandbox switched off: install, start, convert a test file, open the help in both languages | Everything works without a network; the help pages are shown from the installation directory | SRS-GEN-002, SRS-HLP-001 |
| TC-S-08 | Install with the option for a desktop icon; look at the dialogs of the installer, the start menu entry, the desktop icon and the entry in the list of installed apps | The dialogs show the logo, the welcome and the closing dialogs the image of the packaging with it; start menu entry, desktop icon and the entry in the list of installed apps show the icon of the application | SRS-ART-008, SRS-ART-011 |
| TC-S-09 | For all users in the Sandbox and for the current user on the development computer: install version A into a directory other than the proposed one; start the installation of the newer version B with the dialogs and look at the proposed directory; complete it; uninstall. Install A into a chosen directory again and install B silently with another directory given on the command line; uninstall | The dialog of B proposes the directory of A; B is installed there and replaces A; uninstalling removes the directory. With the directory given on the command line, B is installed in that directory | SRS-INS-014 |

### 6.7 Inspections

| ID | Inspection | Criterion | Verifies |
|----|------------|-----------|----------|
| TC-I-01 | Project files of the product | C#; target `net10.0` for the library and `net10.0-windows` for the application; WPF with the Fluent theme; the installer is a WiX project; the test projects use xUnit | SRS-GEN-003, SRS-GEN-004, SRS-GEN-005, SRS-UI-018 |
| TC-I-02 | Structure and references of the library | The library is an assembly of its own with X3F decoder, image processing, colour profile and DNG writer; it has no reference to the application or to WPF; the build treats the use of a Windows-only programming interface as an error and passes | SRS-GEN-006, SRS-GEN-007 |
| TC-I-03 | Package references of library and application, content of the MSI package and of the installation directory | No Adobe DNG SDK, no OpenCV, no library or program of the Kalpanika X3F Tools; every third-party component that is delivered has a licence compatible with Apache-2.0, except the files of the .NET runtime that the licence information of Microsoft for .NET on Windows names under the .NET Library License or the Windows SDK License (OP-150), and is listed in the licence files with copyright notice and licence text. Tools of the build that are not delivered (xUnit, WiX Toolset) are not third-party components in this sense | SRS-GEN-008, SRS-GEN-012, SRS-GEN-013 |
| TC-I-04 | Source code of the encoders and of the colour noise reduction | Lossless JPEG encoder, JPEG encoder and colour noise reduction are C# code of the library; the JPEG encoder uses neither the imaging component of Windows nor a package | SRS-GEN-009, SRS-PRV-013, SRS-DNG-005 |
| TC-I-05 | Product projects and their history | No product project references or includes files of `Prototype/`; the product code is not a copy of the prototype code | SRS-GEN-010 |
| TC-I-06 | Source code of library and application, searched for the use of network interfaces | None; the application opens no connection | SRS-GEN-002 |
| TC-I-07 | Source code that opens source files and that writes the camera image | Source files are opened for reading only; the camera image of the X3F file is nowhere written into the DNG | SRS-X3F-012, SRS-PRV-014 |
| TC-I-08 | Repository: licence file, third-party notices, notice on warranty and liability, README, help, architecture documentation | Licence text of Apache-2.0 (for the images see TC-I-13); copyright notice and licence text of the Kalpanika X3F Tools; README and architecture documentation state that their source code served as a template; README explains the SmartScreen warning, how to install nevertheless, and the uninstalling before a change of the scope; `DISCLAIMER.txt` contains the notice of SRS-GEN-020, the help contains it in both languages with the same content, the README summarises it | SRS-GEN-011, SRS-GEN-014, SRS-GEN-015, SRS-GEN-016, SRS-GEN-017, SRS-GEN-020 |
| TC-I-09 | Help pages in German and in English | Both languages have the same pages; they describe the operation and the effect of each of the ten options; they explain preview and histogram; they explain the SmartScreen warning; they name the place of the settings; they name the Kalpanika X3F Tools as template; they state the uninstalling before a change of the scope; no page loads anything from the internet; every page shows the logo in its head; from version 0.4.0 on they describe the Foveon sensor with illustrations and the use of the DNG files in Lightroom and Photoshop | SRS-HLP-001, SRS-HLP-003, SRS-HLP-004, SRS-HLP-005, SRS-HLP-006, SRS-HLP-007, SRS-HLP-009, SRS-ART-010 |
| TC-I-10 | Source of the installer | No condition on the version or the edition of Windows | SRS-INS-010 |
| TC-I-11 | Design documentation | It records the measured memory demand of one conversion | SRS-JOB-014 |
| TC-I-12 | The images for logo, icon and splash screen, judged by the project owner | Logo and icon show the same motif; the motif stands for the conversion of raw files and contains an element of photography; the splash image symbolises the purpose of the application and contains an element of photography; no image contains a name, a logo or a trademark of a third party or depicts a recognisable product | SRS-ART-001, SRS-ART-002, SRS-ART-015 |
| TC-I-13 | The folder `assets/` of the repository, the icon file, the licence files, README and help | For every image the file as Higgsfield delivered it and a record of model, prompt and date; the files used by the product differ from them only by scaling, cropping, removal of the background, a plain single-coloured area in the dialog images of the installer and file format; the icon file contains the sizes 16, 24, 32, 48 and 256 pixels; `LICENSE-IMAGES.txt` contains the licence terms of the images with the permissions and the exclusion of SRS-ART-016; README, third-party notices and help state that Apache-2.0 does not apply to the images; the result of the check of the terms of use of Higgsfield is recorded | SRS-ART-007, SRS-ART-013, SRS-ART-014, SRS-ART-016 |

### 6.8 Acceptance checks

Executed with the application installed from the MSI package. The 7 files of
the acceptance test set are converted with the main window, once with the
options of a fresh installation and once with every switch of the image
processing reversed. The times of TC-A-04 and TC-A-05 are taken with the
measuring program of section 4, built as a release version from the same
commit, because the application shows no times.

| ID | Check | Expected result | Verifies |
|----|-------|-----------------|----------|
| TC-A-01 | Check each of the 14 DNG files with `dng_validate` | No error | URS-ACC-001 |
| TC-A-02 | Convert each of the 14 DNG files with the Adobe DNG Converter into a DNG with a full-size preview | Exit code 0 for every file; every rendered image shows the picture completely, upright and without disturbances | URS-ACC-002, SRS-DNG-010 |
| TC-A-03 | Visual comparison by the project owner: for each of the 7 files with the options of a fresh installation, the image rendered by the Adobe DNG Converter beside the camera image | No disturbing difference apart from the accepted deviations of section 4 of the URS (URS-ACC-009) | URS-ACC-003, URS-ACC-009 |
| TC-A-04 | Measure the time of the conversion of each file of the acceptance test set, one conversion at a time, and of a run with all 7 files | The times and the computer are recorded in the test report. There is no limit | SRS-GEN-018, URS-ACC-008 |
| TC-A-05 | Measure the time of the colour noise reduction for each file of the acceptance test set in the product and in the prototype, on the same computer, one conversion at a time | The product needs less time than the prototype for every file | SRS-GEN-019 |
| TC-A-06 | Check the test data: the repository contains the 7 X3F files of URS-ACC-004, no other X3F file, in particular none of the private shots, and no DNG file | As stated | URS-ACC-004, URS-ACC-005, URS-ACC-006 |
| TC-A-07 | From version 0.2.0 on. Visual comparison by the project owner: dark areas of at least 3 files, among them one with ISO 200 or 400, rendered by the Adobe DNG Converter from the DNGs with and without the luminance noise reduction, side by side in full size | Less noise in the dark areas with the option; no loss of detail, no colour fringes and no disturbing change of brightness | URS-IMG-015 |
| TC-A-08 | From version 0.2.0 on. Visual comparison by the project owner: at least 3 shots taken in Adobe RGB; camera image, Adobe's rendering of the DNG of version 0.1.0 and of the DNG of this version side by side | The colours come closer to the camera image or are at least not worse | URS-IMG-016 |
| TC-A-09 | From version 0.2.0 on. Check the DNG files of the acceptance test set, converted with the blue tone adjustment, with `dng_validate`. Visual comparison by the project owner: at least 4 shots with sky or water, among them one with light blue sky and one with ISO 200 or 400; camera image and Adobe's rendering of the DNG without and with the option side by side; the shots are in the colour mode Neutral. From version 0.4.0 on also `ColorTable.X3F` (colour mode Standard, section 5.3), converted with the default options: distance of Adobe's rendering to the camera image in the 24 patches and in the cyan patch of the left page | No error. Cyan and blue tones come closer to the camera image in most of the shots, apart from URS-LIM-013; the other colours are unchanged; no steps or edges in even areas of sky. Colour chart: no patch is farther from the camera image than with the option switched off (measured on 2026-12-31: cyan 2.4, second cyan 2.1, mean of the 24 patches 2.5, CIEDE2000) | URS-IMG-017, URS-ACC-001 |
| TC-A-10 | From version 0.4.0 on. Check the DNG files of the acceptance test set with `dng_validate`. Let the Adobe DNG Converter render a DNG of 2 files with each of its four profiles chosen, and the DNGs converted with the corresponding switches. The project owner opens a DNG in Lightroom | No error and no warning. The rendering of a chosen profile is the same as that of the DNG in which it is the main profile when both have the same colour matrix switch, otherwise it differs by at most 1 of 255 on average. Lightroom offers the four profiles under their names and opens the DNG with the one of the switches | URS-IMG-018 |

## 7. Acceptance

### 7.1 Procedure

1. Build the release version and the MSI package from a recorded commit.
2. Run all unit tests and file tests on the development computer. The
   acceptance test set and its reference DNGs are present; no file test is
   skipped for them.
3. Carry out the inspections.
4. Carry out the installer tests (omitted for 0.1.0, OP-148, for
   0.2.0, OP-169, for 0.3.0, OP-176, and for 0.4.0, OP-184) and the automated
   installer check `tools/Test-Installer.ps1`.
5. Carry out the manual tests of the main window (for 0.3.0 only TC-M-16, OP-176;
   for 0.4.0 only those named in OP-184).
6. Carry out the acceptance checks; the project owner makes the visual
   comparison.
7. Write the test report.

### 7.2 Criteria

The version is accepted when

* all automated tests pass and none is skipped for the acceptance test set,
* all manual tests, installer tests and inspections have their expected
  result; for 0.1.0 the test of the project owner according to OP-148 takes the
  place of the installer tests, for 0.2.0 the automated installer check and the
  update from 0.1.0 (OP-169); for 0.3.0 the manual tests apart from TC-M-16 and
  the installer tests are omitted (OP-176); for 0.4.0 the manual tests that OP-184
  does not name and the rest of the installer tests are omitted,
* the automated installer check passes,
* the acceptance checks TC-A-01 to TC-A-03, TC-A-05, TC-A-06 and, from version
  0.2.0 on, TC-A-07 to TC-A-09, from version 0.4.0 on also TC-A-10, have their
  expected result, and the times of TC-A-04 are recorded; for 0.1.0 the download
  that was part of TC-A-06 until version 0.3.0 is omitted (OP-155).

The accepted deviations and limits of section 4 of the URS are not defects.

Version 0.2.0 is released by order of the project owner of 2026-12-30 (OP-168)
after the automated tests, the inspections and the checks that need no person.
The manual tests and visual comparisons of the project owner followed after the
release; the version was accepted on the same day (OP-170). The download that
was part of TC-A-06 was not carried out, because the server did not answer; OP-180 has
removed it.

Version 0.3.0 is released by order of the project owner of 2026-12-30 (OP-176)
after the automated tests, the inspections, the automated installer check, TC-M-16
and the comparison TC-A-03. It was accepted on the same day (OP-177); the download
that was part of TC-A-06 was not carried out and is removed with OP-180.

Version 0.4.0 is accepted and released on 2026-12-31 (OP-186) after the automated tests,
the inspections, the automated installer check, the manual tests that OP-184 names and the
acceptance checks. The description of the Foveon sensor in README and help was added
afterwards; the project owner has read it, and the tests were not repeated (OP-185).

Version 0.5.0 is accepted and released on 2027-01-01 (OP-200) after the automated tests, the
review of the changes, the inspections, the automated installer check and the acceptance
checks. The project owner has used a test package of it; the single manual tests and the
installer tests TC-S-01 to TC-S-09 are omitted.

### 7.3 Test report

One test report is written per released version, as
`Documentation/TestReport.md`; the reports of earlier versions are kept as
`Documentation/TestReport-<version>.md`. It contains:

* the version and the commit of the product, and the commit of the prototype
  that wrote the reference DNGs,
* the date, the computer (processor, memory, version of Windows) and the
  versions of the external tools,
* the output of `dotnet test` in summary: number of tests passed, failed and
  skipped,
* for every manual test, installer test, inspection and acceptance check its
  result and, if it failed, what was observed,
* the measured times of TC-A-04 and TC-A-05,
* the judgement of the project owner for each file of TC-A-03,
* the open defects and what was decided about them.

### 7.4 Defects

* A test that does not have its expected result is a defect. It is corrected,
  and the test is repeated together with all automated tests.
* After a change to the product, the manual tests, installer tests and
  inspections that the change can affect are repeated.
* The project owner may accept a defect as a deviation. It is then recorded
  in section 4 of the URS and in the test report.

## 8. Requirements on the design

The tests need the following from the design; the architecture provides for
it (sections 5.2, 5.3 and 8.9 of the architecture documentation):

* The steps of the image processing, the colour profile and the DNG writer
  work on data in memory, so that a test can pass in synthetic data without
  an X3F file.
* Camera data and property list can be built by a test.
* The run can be executed with a stand-in for the conversion.
* The logic behind the main window uses dialogs, settings folder, help,
  system information, the clock and the reading of shot data, camera image and
  histogram through interfaces that a test can replace.
* The language can be set by a test.

The test projects contain helpers of their own that are not part of the
product: a reader for the structure of TIFF files, a lossless JPEG decoder,
an evaluation of gain maps, and a helper of the file tests that finds the
test files and the reference DNGs, reports a test as skipped when they are
missing and derives the defective files of section 5.5, a reader of the colour
profiles of a DNG, and a simple computation of a preview image that uses no code
of the product (section 5.4).

## 9. Limits of the tests

| Limit | Consequence |
|-------|-------------|
| The lossless JPEG decoder and the TIFF reader of the test projects are written for this project | An error that encoder and decoder share stays undetected by the automated tests. The independent checks are the Adobe DNG Converter and `dng_validate` (TC-A-01, TC-A-02) |
| `dng_validate` checks the structure of a DNG and whether it can be read, not whether the image data are right: it reported no error for a DNG whose raw data had been damaged on purpose. It also does not report an entry whose value is valid but wrong | The raw data decoded by `dng_validate` (`-1`) are compared with those of the uncompressed reference DNG (WP-9.1). The entries are checked by reading the detailed output (`-v`) |
| The reference DNGs come from the prototype | The file tests show that the product delivers what was measured, not that the prototype was right. The measure for the image quality is the visual comparison (TC-A-03) |
| The preview images are checked for their structure and decoded with the JPEG decoder of Windows | Whether other programs display them is not tested |
| The Sandbox has the display language of the development computer, and its user has administrator rights | The choice of English from the display language of Windows is tested automatically only (TC-U-87). The installation for the current user is shown by the absence of a request for administrator rights (TC-S-03), not with a user account without these rights |
| A full disk is not produced | The failure to write is tested with a locked target file and a target directory without the right to write (TC-F-12); a full disk takes the same path in the program |
| A read error of the data carrier is not produced | The failure to read the source file is tested with a file that does not exist and a file held open without sharing (TC-F-16); a read error takes the same path in the program |
| The automated installer check (`tools/Test-Installer.ps1`, section 4) installs silently, without the dialogs, for the current user on the development computer only. It checks the package, the installed files and shortcuts, the start of the application, the update, the refusal of an older version, the uninstalling, the directory kept by an update and the unchanged settings file | It does not replace the installer tests. The installation for all users, the behaviour across the scopes, the dialogs themselves, a standard user without administrator rights and the operation without a network are tested only by the project owner, in the Sandbox (TC-S-01 to TC-S-09). For 0.1.0 these tests are omitted as far as the project owner has not carried them out (OP-148); there is no record that these points were tested for this version |
| The SmartScreen warning appears only for a file that Windows knows as downloaded from the internet | Only its explanation in help and README is inspected (TC-I-08, TC-I-09) |
| A zoom lens, the exposure programs and metering modes that do not occur in the test files | Tested with synthetic data only (TC-U-60, TC-U-84) |
| The second monitor for TC-M-11 | Without one, the adaptation to different scalings per monitor is tested only by changing the scaling |
| Whether the images suit the application is a judgement, not a measurement | The project owner judges the motifs (TC-I-12); whether a generated image resembles an existing logo or product can only be checked as far as the project owner knows them |

## 10. Traceability

### 10.1 SRS to test cases

| SRS | Test cases |
|-----|------------|
| SRS-X3F-001 | TC-U-01 |
| SRS-X3F-002 | TC-F-01 |
| SRS-X3F-003 | TC-U-02 |
| SRS-X3F-004 | TC-F-05 |
| SRS-X3F-005 | TC-F-06 |
| SRS-X3F-006 | TC-F-01 |
| SRS-X3F-007 | TC-F-02 |
| SRS-X3F-008 | TC-U-06 |
| SRS-X3F-009 | TC-U-03, TC-F-07 |
| SRS-X3F-010 | TC-U-04 |
| SRS-X3F-011 | TC-U-05, TC-U-121 |
| SRS-X3F-012 | TC-F-08, TC-I-07 |
| SRS-X3F-013 | TC-F-09 |
| SRS-X3F-014 | TC-F-16 |
| SRS-X3F-015 | TC-U-99, TC-F-18 |
| SRS-X3F-016 | TC-U-121 |
| SRS-X3F-017 | TC-U-121 |
| SRS-PRC-001 | TC-U-10, TC-F-02 |
| SRS-PRC-002 | TC-U-10 |
| SRS-PRC-003 | TC-U-11, TC-F-02 |
| SRS-PRC-004 | TC-U-12, TC-F-02 |
| SRS-PRC-005 | TC-U-12 |
| SRS-PRC-006 | TC-U-13, TC-F-03 |
| SRS-PRC-007 | TC-U-14 |
| SRS-PRC-008 | TC-U-14, TC-F-03 |
| SRS-PRC-009 | TC-U-15, TC-F-02 |
| SRS-PRC-010 | TC-U-15 |
| SRS-PRC-011 | TC-U-16, TC-F-02 |
| SRS-PRC-012 | TC-U-16, TC-F-02 |
| SRS-PRC-013 | TC-U-17 |
| SRS-PRC-014 | TC-U-04, TC-U-16 |
| SRS-PRC-015 | TC-U-18 |
| SRS-PRC-016 | TC-U-19, TC-F-02 |
| SRS-PRC-017 | TC-U-19 |
| SRS-PRC-018 | TC-U-04 |
| SRS-PRC-019 | TC-U-20, TC-F-02 |
| SRS-PRC-020 | TC-U-20 |
| SRS-PRC-021 | TC-U-20 |
| SRS-PRC-022 | TC-U-21, TC-F-02 |
| SRS-PRC-023 | TC-U-21 |
| SRS-PRC-024 | TC-U-22 |
| SRS-PRC-025 | TC-U-97, TC-F-17 |
| SRS-PRC-026 | TC-U-97 |
| SRS-PRC-027 | TC-U-97, TC-F-03 |
| SRS-COL-001 | TC-U-30 |
| SRS-COL-002 | TC-U-31, TC-F-02 |
| SRS-COL-003 | TC-U-32, TC-F-02 |
| SRS-COL-004 | TC-U-04, TC-U-32, TC-U-113, TC-F-02 |
| SRS-COL-005 | TC-U-04, TC-U-33 |
| SRS-COL-006 | TC-U-34 |
| SRS-COL-007 | TC-U-34, TC-F-02 |
| SRS-COL-008 | TC-U-34 |
| SRS-COL-009 | TC-U-34 |
| SRS-COL-010 | TC-U-35 |
| SRS-COL-011 | TC-U-34 |
| SRS-COL-012 | TC-U-34 |
| SRS-COL-013 | TC-U-114 |
| SRS-COL-014 | TC-U-103, TC-F-20 |
| SRS-COL-015 | TC-U-104, TC-U-114, TC-F-21 |
| SRS-COL-016 | TC-U-104, TC-F-21 |
| SRS-COL-017 | TC-U-104, TC-U-114, TC-U-117, TC-F-21 |
| SRS-COL-018 | TC-U-113, TC-F-23 |
| SRS-COL-019 | TC-U-114, TC-U-117, TC-F-23 |
| SRS-COL-020 | TC-U-114 |
| SRS-COL-021 | TC-U-114, TC-F-23 |
| SRS-COL-022 | TC-U-114, TC-U-117, TC-F-21, TC-F-23 |
| SRS-DNG-001 | TC-U-40 |
| SRS-DNG-002 | TC-U-40 |
| SRS-DNG-003 | TC-U-40 |
| SRS-DNG-004 | TC-U-40 |
| SRS-DNG-005 | TC-U-42, TC-I-04 |
| SRS-DNG-006 | TC-U-42, TC-F-04 |
| SRS-DNG-007 | TC-U-43 |
| SRS-DNG-008 | TC-U-40 |
| SRS-DNG-009 | TC-U-40 |
| SRS-DNG-010 | TC-U-41, TC-A-02 |
| SRS-DNG-011 | TC-U-40 |
| SRS-PRV-001 | TC-U-40 |
| SRS-PRV-002 | TC-U-40 |
| SRS-PRV-003 | TC-U-50 |
| SRS-PRV-004 | TC-U-50 |
| SRS-PRV-005 | TC-U-51 |
| SRS-PRV-006 | TC-U-40 |
| SRS-PRV-007 | TC-U-52, TC-U-115, TC-F-02 |
| SRS-PRV-008 | TC-U-52 |
| SRS-PRV-009 | TC-U-53 |
| SRS-PRV-010 | TC-U-40, TC-U-41 |
| SRS-PRV-011 | TC-U-54 |
| SRS-PRV-012 | TC-U-54 |
| SRS-PRV-013 | TC-I-04 |
| SRS-PRV-014 | TC-I-07 |
| SRS-PRV-015 | TC-U-105, TC-U-117, TC-F-21 |
| SRS-PRV-016 | TC-U-52, TC-U-115, TC-F-02 |
| SRS-MET-001 | TC-U-60, TC-F-02 |
| SRS-MET-002 | TC-U-60 |
| SRS-MET-003 | TC-U-60 |
| SRS-MET-004 | TC-U-60 |
| SRS-MET-005 | TC-U-60 |
| SRS-MET-006 | TC-U-60 |
| SRS-JOB-001 | TC-U-70 |
| SRS-JOB-002 | TC-U-70, TC-M-02 |
| SRS-JOB-003 | TC-U-71 |
| SRS-JOB-004 | TC-U-72 |
| SRS-JOB-005 | TC-U-72 |
| SRS-JOB-006 | TC-U-72 |
| SRS-JOB-007 | TC-U-72 |
| SRS-JOB-008 | TC-F-10 |
| SRS-JOB-009 | TC-U-72 |
| SRS-JOB-010 | TC-U-73, TC-U-116, TC-F-25 |
| SRS-JOB-011 | TC-U-74 |
| SRS-JOB-012 | TC-U-116, TC-U-118, TC-F-11 |
| SRS-JOB-013 | TC-U-106, TC-U-107, TC-F-10 |
| SRS-JOB-014 | TC-U-75, TC-F-15, TC-I-11 |
| SRS-JOB-015 | TC-U-76, TC-F-07, TC-F-10 |
| SRS-JOB-016 | TC-F-07, TC-F-12 |
| SRS-JOB-017 | TC-U-118, TC-F-13, TC-M-06 |
| SRS-JOB-018 | TC-U-76, TC-F-13 |
| SRS-JOB-019 | TC-U-04, TC-U-76 |
| SRS-JOB-020 | TC-U-89 |
| SRS-JOB-021 | TC-F-14, TC-M-05 |
| SRS-JOB-022 | TC-U-77, TC-M-05 |
| SRS-JOB-023 | TC-F-22 |
| SRS-JOB-024 | TC-U-120 |
| SRS-JOB-025 | TC-U-76 |
| SRS-UI-001 | TC-M-01, TC-M-15 |
| SRS-UI-002 | TC-M-02 |
| SRS-UI-003 | TC-U-71, TC-M-02 |
| SRS-UI-004 | TC-U-85, TC-M-05 |
| SRS-UI-005 | TC-U-85, TC-U-106, TC-M-05 |
| SRS-UI-006 | TC-M-01 |
| SRS-UI-007 | TC-U-80, TC-U-98 |
| SRS-UI-008 | TC-U-83, TC-M-04 |
| SRS-UI-009 | TC-U-84, TC-M-03 |
| SRS-UI-010 | TC-U-84, TC-M-03 |
| SRS-UI-011 | TC-U-84, TC-M-03 |
| SRS-UI-012 | TC-U-85, TC-M-05 |
| SRS-UI-013 | TC-U-85, TC-M-06 |
| SRS-UI-014 | TC-U-86, TC-M-06 |
| SRS-UI-015 | TC-U-89, TC-M-08 |
| SRS-UI-016 | TC-U-87, TC-M-09 |
| SRS-UI-017 | TC-U-88, TC-M-08 |
| SRS-UI-018 | TC-M-10, TC-I-01 |
| SRS-UI-019 | TC-M-10 |
| SRS-UI-020 | TC-M-11 |
| SRS-UI-021 | TC-U-90, TC-M-12 |
| SRS-UI-022 | TC-M-01 |
| SRS-UI-023 | TC-U-93 |
| SRS-UI-024 | TC-U-96, TC-M-11 |
| SRS-UI-025 | TC-U-98 |
| SRS-UI-026 | TC-U-101, TC-M-15 |
| SRS-UI-027 | TC-M-15 |
| SRS-UI-028 | TC-U-101, TC-M-15 |
| SRS-UI-029 | TC-U-102, TC-U-110, TC-M-15 |
| SRS-UI-030 | TC-U-101, TC-M-15 |
| SRS-UI-031 | TC-U-101, TC-M-15 |
| SRS-UI-032 | TC-U-102 |
| SRS-UI-033 | TC-U-106, TC-M-16 |
| SRS-UI-034 | TC-U-107, TC-M-16 |
| SRS-UI-035 | TC-U-108, TC-M-16 |
| SRS-UI-036 | TC-U-108, TC-M-16 |
| SRS-UI-037 | TC-U-109, TC-M-16 |
| SRS-UI-038 | TC-U-109, TC-M-16 |
| SRS-UI-039 | TC-U-110, TC-M-16 |
| SRS-UI-040 | TC-U-108, TC-U-109, TC-M-16 |
| SRS-UI-041 | TC-U-111, TC-U-112 |
| SRS-UI-042 | TC-U-112 |
| SRS-UI-043 | TC-U-93 |
| SRS-UI-044 | TC-U-119 |
| SRS-UI-045 | TC-U-122, TC-M-05 |
| SRS-UI-046 | TC-U-123, TC-M-02 |
| SRS-UI-047 | TC-U-124 |
| SRS-UI-048 | TC-U-125 |
| SRS-UI-049 | TC-U-126, TC-M-16 |
| SRS-UI-050 | TC-U-127, TC-M-05 |
| SRS-UI-051 | TC-U-128, TC-M-05 |
| SRS-UI-052 | TC-U-129 |
| SRS-UI-053 | TC-U-124, TC-M-01 |
| SRS-UI-054 | TC-U-130 |
| SRS-UI-055 | TC-U-131 |
| SRS-UI-056 | TC-U-132, TC-M-16 |
| SRS-SET-001 | TC-U-81, TC-U-98, TC-M-07 |
| SRS-SET-002 | TC-U-81, TC-M-07 |
| SRS-SET-003 | TC-U-81 |
| SRS-SET-004 | TC-U-81, TC-M-07 |
| SRS-SET-005 | TC-U-80, TC-U-82 |
| SRS-SET-006 | TC-S-04, TC-S-06 |
| SRS-SET-007 | TC-U-92 |
| SRS-SET-008 | TC-U-133, TC-M-07 |
| SRS-HLP-001 | TC-S-07, TC-I-09 |
| SRS-HLP-002 | TC-U-90, TC-M-12 |
| SRS-HLP-003 | TC-I-09 |
| SRS-HLP-004 | TC-I-09 |
| SRS-HLP-005 | TC-I-09 |
| SRS-HLP-006 | TC-I-09 |
| SRS-HLP-007 | TC-I-09 |
| SRS-HLP-008 | TC-U-94 |
| SRS-HLP-009 | TC-I-09 |
| SRS-INS-001 | TC-S-01 |
| SRS-INS-002 | TC-S-01, TC-S-03 |
| SRS-INS-003 | TC-S-01, TC-S-02, TC-S-03 |
| SRS-INS-004 | TC-S-01, TC-S-02, TC-S-03 |
| SRS-INS-005 | TC-S-02, TC-S-03 |
| SRS-INS-006 | TC-S-02 |
| SRS-INS-007 | TC-S-01 |
| SRS-INS-008 | TC-S-04, TC-S-05 |
| SRS-INS-009 | TC-S-04 |
| SRS-INS-010 | TC-I-10 |
| SRS-INS-011 | TC-S-02 |
| SRS-INS-012 | TC-S-06 |
| SRS-INS-013 | TC-S-01 |
| SRS-INS-014 | TC-S-09 |
| SRS-INS-015 | TC-S-01 |
| SRS-GEN-001 | TC-S-02 |
| SRS-GEN-002 | TC-S-07, TC-I-06 |
| SRS-GEN-003 | TC-I-01 |
| SRS-GEN-004 | TC-I-01 |
| SRS-GEN-005 | TC-I-01 |
| SRS-GEN-006 | TC-I-02 |
| SRS-GEN-007 | TC-I-02 |
| SRS-GEN-008 | TC-I-03 |
| SRS-GEN-009 | TC-I-04 |
| SRS-GEN-010 | TC-I-05 |
| SRS-GEN-011 | TC-I-08 |
| SRS-GEN-012 | TC-I-03 |
| SRS-GEN-013 | TC-I-03 |
| SRS-GEN-014 | TC-I-08 |
| SRS-GEN-015 | TC-I-08 |
| SRS-GEN-016 | TC-I-08 |
| SRS-GEN-017 | TC-I-08 |
| SRS-GEN-018 | TC-A-04 |
| SRS-GEN-019 | TC-A-05 |
| SRS-GEN-020 | TC-S-01, TC-I-08 |
| SRS-ART-001 | TC-I-12 |
| SRS-ART-002 | TC-I-12 |
| SRS-ART-003 | TC-M-13 |
| SRS-ART-004 | TC-M-13 |
| SRS-ART-005 | TC-U-91, TC-M-13 |
| SRS-ART-006 | TC-M-13 |
| SRS-ART-007 | TC-M-14, TC-I-13 |
| SRS-ART-008 | TC-M-14, TC-S-08 |
| SRS-ART-009 | TC-M-14 |
| SRS-ART-010 | TC-I-09 |
| SRS-ART-011 | TC-S-08 |
| SRS-ART-012 | TC-M-14 |
| SRS-ART-013 | TC-I-13 |
| SRS-ART-014 | TC-I-13 |
| SRS-ART-015 | TC-I-12 |
| SRS-ART-016 | TC-I-13 |
| SRS-ART-017 | TC-U-95 |
| SRS-HIS-001 | TC-U-100, TC-F-19 |
| SRS-HIS-002 | TC-U-100, TC-F-19 |
| SRS-HIS-003 | TC-U-100, TC-F-19 |
| SRS-HIS-004 | TC-U-100 |
| SRS-HIS-005 | TC-U-100, TC-F-19 |

### 10.2 URS to test cases

For each requirement of URS sections 3.1 to 3.11 the test cases of the SRS
requirements that fulfil it (section 5 of the SRS), and for the acceptance
criteria of URS section 5 the test cases that name them.

| URS | Test cases |
|-----|------------|
| URS-INP-001 | TC-U-01, TC-U-05, TC-U-30, TC-U-121, TC-F-01, TC-F-02, TC-F-05, TC-F-06 |
| URS-INP-002 | TC-U-30, TC-F-05, TC-F-06 |
| URS-INP-003 | TC-U-06 |
| URS-INP-004 | TC-U-70, TC-U-71, TC-U-93, TC-U-112, TC-M-02 |
| URS-INP-005 | TC-U-70, TC-U-80, TC-U-98 |
| URS-INP-006 | TC-U-93, TC-U-112, TC-M-02 |
| URS-INP-007 | TC-F-08, TC-I-07 |
| URS-INP-008 | TC-U-70, TC-M-02 |
| URS-OUT-001 | TC-U-40 |
| URS-OUT-002 | TC-U-72, TC-U-83, TC-F-10, TC-M-04 |
| URS-OUT-003 | TC-U-72, TC-U-80, TC-U-83, TC-U-98, TC-M-04 |
| URS-OUT-004 | TC-U-72 |
| URS-OUT-005 | TC-U-72, TC-F-10 |
| URS-OUT-006 | TC-U-73, TC-U-80, TC-U-98, TC-U-116, TC-F-25 |
| URS-OUT-007 | TC-U-40, TC-F-02 |
| URS-OUT-008 | TC-U-42, TC-F-04, TC-I-04 |
| URS-OUT-009 | TC-U-72 |
| URS-OUT-010 | TC-U-72 |
| URS-OUT-011 | TC-U-74 |
| URS-OUT-012 | TC-U-73, TC-U-116, TC-F-25 |
| URS-IMG-001 | TC-U-10, TC-U-11, TC-U-34, TC-U-40, TC-F-02 |
| URS-IMG-002 | TC-U-31, TC-U-34, TC-F-02 |
| URS-IMG-003 | TC-U-32, TC-U-34, TC-U-103, TC-U-114, TC-F-02, TC-F-20 |
| URS-IMG-004 | TC-U-04, TC-U-33, TC-U-34, TC-U-35 |
| URS-IMG-005 | TC-U-12, TC-F-02 |
| URS-IMG-006 | TC-U-13, TC-U-14, TC-U-80, TC-U-98, TC-F-03 |
| URS-IMG-007 | TC-U-13, TC-U-97, TC-F-03 |
| URS-IMG-008 | TC-U-04, TC-U-16, TC-U-17, TC-U-18, TC-U-43, TC-F-02 |
| URS-IMG-009 | TC-U-19, TC-U-43, TC-U-80, TC-U-98, TC-F-02 |
| URS-IMG-010 | TC-U-20, TC-U-22, TC-U-80, TC-U-98, TC-F-02 |
| URS-IMG-011 | TC-U-15, TC-F-02 |
| URS-IMG-012 | TC-U-04, TC-U-32, TC-U-80, TC-U-98, TC-U-113, TC-F-02, TC-F-23 |
| URS-IMG-013 | TC-U-21, TC-U-22, TC-U-80, TC-U-98, TC-F-02 |
| URS-IMG-014 | TC-U-04, TC-U-76, TC-U-85, TC-M-05 |
| URS-IMG-015 | TC-U-80, TC-U-97, TC-U-98, TC-F-03, TC-F-17, TC-A-07 |
| URS-IMG-016 | TC-U-103, TC-F-20, TC-A-08 |
| URS-IMG-017 | TC-U-80, TC-U-98, TC-U-104, TC-U-105, TC-U-114, TC-U-117, TC-F-21, TC-F-23, TC-A-09 |
| URS-IMG-018 | TC-U-114, TC-U-117, TC-F-21, TC-F-23, TC-A-10 |
| URS-MET-001 | TC-U-40, TC-U-60, TC-F-02 |
| URS-MET-002 | TC-U-60 |
| URS-MET-003 | TC-U-40, TC-U-41, TC-A-02 |
| URS-MET-004 | TC-U-40, TC-U-41, TC-U-50, TC-U-51 |
| URS-MET-005 | TC-U-40, TC-U-41, TC-U-50, TC-U-51, TC-U-54 |
| URS-MET-006 | TC-U-40 |
| URS-MET-007 | TC-U-52, TC-U-53, TC-U-105, TC-U-115, TC-F-02, TC-F-21, TC-I-07 |
| URS-BAT-001 | TC-U-112, TC-F-10 |
| URS-BAT-002 | TC-U-75, TC-F-15, TC-I-11 |
| URS-BAT-003 | TC-U-01, TC-U-02, TC-U-03, TC-U-76, TC-F-06, TC-F-07, TC-F-10, TC-F-16 |
| URS-BAT-004 | TC-U-03, TC-U-04, TC-U-32, TC-U-33, TC-U-76, TC-U-85, TC-U-89, TC-U-122, TC-F-02, TC-F-07, TC-F-13, TC-F-16, TC-M-05 |
| URS-BAT-005 | TC-U-85, TC-U-86, TC-U-112, TC-U-118, TC-U-119, TC-F-11, TC-F-13, TC-M-06 |
| URS-BAT-006 | TC-U-86, TC-U-116, TC-U-118, TC-U-119, TC-F-11, TC-F-13, TC-M-06 |
| URS-BAT-007 | TC-A-04 |
| URS-BAT-008 | TC-A-05 |
| URS-BAT-009 | TC-U-76, TC-F-07, TC-F-10, TC-F-12 |
| URS-BAT-010 | TC-U-106, TC-U-110, TC-M-16 |
| URS-BAT-011 | TC-U-107, TC-M-16 |
| URS-BAT-012 | TC-U-120 |
| URS-BAT-013 | TC-U-76, TC-U-122, TC-U-127, TC-U-128, TC-M-05 |
| URS-UI-001 | TC-M-01, TC-M-15 |
| URS-UI-002 | TC-U-98, TC-U-124, TC-M-01, TC-M-15 |
| URS-UI-003 | TC-U-84, TC-U-112, TC-F-09, TC-M-01, TC-M-03, TC-M-15 |
| URS-UI-004 | TC-U-84, TC-M-03 |
| URS-UI-005 | TC-U-77, TC-U-85, TC-F-14, TC-M-05 |
| URS-UI-006 | TC-U-80, TC-U-81, TC-U-82, TC-U-92, TC-U-98, TC-U-133, TC-M-07 |
| URS-UI-007 | TC-U-90, TC-M-12, TC-S-07, TC-I-09 |
| URS-UI-008 | TC-U-89, TC-M-08, TC-S-07, TC-I-09 |
| URS-UI-009 | TC-U-87, TC-M-09 |
| URS-UI-010 | TC-U-81, TC-U-88, TC-U-98, TC-M-07, TC-M-08 |
| URS-UI-011 | TC-U-129, TC-U-130, TC-M-10, TC-I-01 |
| URS-UI-012 | TC-U-129, TC-M-10 |
| URS-UI-013 | TC-U-96, TC-M-11 |
| URS-UI-014 | TC-U-81, TC-U-98, TC-U-133, TC-M-07 |
| URS-UI-015 | TC-U-90, TC-U-94, TC-M-12, TC-S-02, TC-S-07, TC-I-09 |
| URS-UI-016 | TC-U-99, TC-U-101, TC-U-102, TC-F-18, TC-M-01, TC-M-15 |
| URS-UI-017 | TC-U-100, TC-U-101, TC-U-102, TC-F-19, TC-M-01, TC-M-15 |
| URS-UI-018 | TC-U-102, TC-U-125 |
| URS-UI-019 | TC-U-108, TC-U-110, TC-U-111, TC-U-112, TC-F-22, TC-M-16 |
| URS-UI-020 | TC-U-109, TC-U-110, TC-U-132, TC-M-16 |
| URS-UI-021 | TC-U-123, TC-U-124, TC-U-126, TC-U-131, TC-M-02, TC-M-16 |
| URS-INS-001 | TC-S-01, TC-S-06 |
| URS-INS-002 | TC-S-01, TC-S-03 |
| URS-INS-003 | TC-S-01, TC-S-02, TC-S-03, TC-S-09 |
| URS-INS-004 | TC-S-01, TC-S-02, TC-S-03 |
| URS-INS-005 | TC-S-02 |
| URS-INS-006 | TC-S-01 |
| URS-INS-007 | TC-I-09 |
| URS-INS-008 | TC-S-04, TC-S-05, TC-S-09, TC-I-08, TC-I-09 |
| URS-INS-009 | TC-I-08 |
| URS-INS-010 | TC-S-02, TC-S-03 |
| URS-INS-011 | TC-S-04, TC-S-06, TC-I-09 |
| URS-INS-012 | TC-S-01 |
| URS-PLT-001 | TC-S-02 |
| URS-PLT-002 | TC-I-10 |
| URS-PLT-003 | TC-S-01, TC-I-10 |
| URS-PLT-004 | TC-S-07, TC-I-06 |
| URS-LIC-001 | TC-I-08 |
| URS-LIC-002 | TC-I-03 |
| URS-LIC-003 | TC-S-02, TC-I-03 |
| URS-LIC-004 | TC-I-03 |
| URS-LIC-005 | TC-I-08, TC-I-09 |
| URS-LIC-006 | TC-S-02, TC-I-08 |
| URS-LIC-007 | TC-S-01, TC-I-08 |
| URS-CON-001 | TC-I-01 |
| URS-CON-002 | TC-M-10, TC-I-01 |
| URS-CON-003 | TC-I-01 |
| URS-CON-004 | TC-I-01 |
| URS-CON-005 | TC-I-02 |
| URS-CON-006 | TC-I-03 |
| URS-CON-007 | TC-I-03, TC-I-04 |
| URS-CON-008 | TC-U-42, TC-I-04 |
| URS-CON-009 | TC-I-02, TC-I-04 |
| URS-CON-010 | TC-I-05 |
| URS-ART-001 | TC-M-14, TC-I-12, TC-I-13 |
| URS-ART-002 | TC-M-13, TC-I-12 |
| URS-ART-003 | TC-I-12 |
| URS-ART-004 | TC-I-13 |
| URS-ART-005 | TC-M-13 |
| URS-ART-006 | TC-U-91, TC-M-13 |
| URS-ART-007 | TC-M-14, TC-S-08 |
| URS-ART-008 | TC-M-14, TC-S-08, TC-I-09 |
| URS-ART-009 | TC-U-95, TC-I-13 |
| URS-ART-010 | TC-I-12 |
| URS-ART-011 | TC-M-14, TC-I-13 |
| URS-ACC-001 | TC-A-01, TC-A-09 |
| URS-ACC-002 | TC-A-02 |
| URS-ACC-003 | TC-A-03 |
| URS-ACC-004 | TC-F-24, TC-A-06 |
| URS-ACC-005 | TC-F-24, TC-A-06 |
| URS-ACC-006 | TC-A-06 |
| URS-ACC-007 | This document as a whole |
| URS-ACC-008 | TC-A-04 |
| URS-ACC-009 | TC-A-03 |

## 11. Open points

| No. | Point | Proposal |
|-----|-------|----------|
| TC-OPEN-01 | Closed with OP-134. The tolerance for the layer values with the colour noise reduction (TC-F-03) could not be fixed before the faster implementation existed | Settled with WP-4.5 of the implementation plan: the layer values of all 27 test files are identical to those of the reference DNGs (largest difference 0); the project owner fixed the tolerance at 0 (OP-134; TC-F-03, section 5.4) |
| TC-OPEN-02 | Closed on 2026-12-21. Five files of the acceptance test set and the download script were missing | Settled with WP-0.7 of the implementation plan: the script `tools/Get-AcceptanceTestSet.ps1` and the list `tools/acceptance-test-set.json` exist, and all 7 files are present (section 5.2). Since 2026-12-31 the files are part of the repository, and the script is removed (OP-180) |
| TC-OPEN-03 | Closed on 2026-12-29. `dng_validate` was not available | Settled with WP-9.1 of the implementation plan: it is built from the Adobe DNG SDK (section 4) |
| TC-OPEN-04 | Not needed for 0.1.0 (OP-148, 2026-12-29) 0.2.0 (OP-169, 2026-12-30), 0.3.0 (OP-176, 2026-12-30) and 0.4.0 (OP-184, 2026-12-31), open for later versions. The Windows Sandbox is not yet switched on. The trial of the installer (WP-0.11) was carried out on the development computer for the current user; the installation for all users and the behaviour across the scopes are still to be tried in the Sandbox (section 11 of the architecture documentation, T-02) | The project owner switches the Windows feature on and carries out the trial in the Sandbox after the first implementation (OP-122) |
