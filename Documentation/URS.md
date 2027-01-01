# Merrill Converter - User Requirements Specification (URS)

| | |
|---|---|
| Status | Released (OP-119), reviewed against the concept; the changes for version 0.2.0 (OP-156 to OP-163, OP-165, OP-166) are released with the order of the project owner of 2026-12-30 to implement them (OP-168); the changes for version 0.3.0 (OP-171, OP-173, OP-174) and for version 0.4.0 (OP-164, OP-167, OP-175) are released with the orders of the project owner of 2026-12-30 to implement them; OP-183 is released with the order of 2026-12-31 to implement it |
| Date | 2026-12-21 |
| Basis | `Planning/Concept.md`, as of 2027-01-01 (decisions up to OP-197) |

## 1. Introduction

### 1.1 Purpose of this document

This document states what the Merrill Converter must do from the point of view
of its user. It is the basis for the Software Requirements Specification
(SRS), which refers back to the requirements listed here, and for acceptance.

It does not describe how the requirements are met. Technical findings of the
feasibility prototype are recorded in section 11 of the concept, the measurements for
version 0.2.0 in sections 12 to 15 and the check behind the change for version
0.3.0 in section 16.

### 1.2 Product overview

The Merrill Converter is a Windows desktop application that converts the raw
files (X3F) of Sigma cameras with the Merrill sensor into Adobe DNG files, so
that they can be edited in Adobe Lightroom or Photoshop (Camera Raw).

Compared with the existing tools (Kalpanika X3F Tools, Sigma Photo Pro) it is
meant to offer:

* a simple graphical user interface instead of a command line,
* image quality of the DNG on the level of the image the camera produces
  itself,
* convenient batch processing.

### 1.3 Terms

| Term | Meaning |
|------|---------|
| X3F | Raw file format of Sigma cameras with a Foveon sensor |
| DNG | Adobe Digital Negative, the raw file format that the application writes |
| Merrill cameras | Sigma DP1 Merrill, DP2 Merrill, DP3 Merrill and SD1 Merrill |
| Camera image | The image in full size that the camera embeds in the X3F file |
| Adobe's default rendering | The image that Adobe software shows for a DNG without any change of settings |
| Histogram | A diagram that shows how many pixels of a shot have which brightness and how much red, green and blue |
| Shot data | Data that describe a shot: capture time, exposure, ISO, focal length, lens, camera |
| Without warranty | The case is accepted and handled like a supported one, but it is not tested |
| Unsupported file | An X3F file that does not come from one of the cameras named in section 2.1 |
| Switchable | A processing step that the user can turn on and off in the user interface |
| Default | The state of a setting in a fresh installation |
| Acceptance test set | The 7 public-domain X3F files named in URS-ACC-004 |
| Project owner | The person who commissions the Merrill Converter and accepts it |
| Logo | The image that stands for the Merrill Converter in the main window, in the help and in the installer |
| Icon | The small image with which Windows shows the application: at the program file, in the title bar, in the taskbar and at shortcuts |
| Splash screen | The window that the application shows while it starts |
| Higgsfield | The service for generating images with which the images of the application are created |

### 1.4 Conventions

* Each requirement has a unique identifier `URS-<area>-<number>`. Identifiers
  are not reused.
* "Shall" marks a requirement. Text outside the requirement tables is
  explanation.
* The column "Source" names the place in the concept the statement comes
  from: a section number, a decision (`OP-nn`) or a risk (`R-nn`).

## 2. Scope

### 2.1 In scope

* X3F files of the Sigma DP1 Merrill, DP2 Merrill, DP3 Merrill and SD1 Merrill
* X3F files of the Sigma SD1 (without "Merrill"), without warranty
* The smaller raw resolutions of these cameras (Medium, Low), without warranty
* Output as DNG that Lightroom and Photoshop (Camera Raw) can open
* A Windows desktop application with a graphical user interface and an
  installer

### 2.2 Out of scope

* Sigma cameras with the Quattro sensor
* Older Foveon cameras (SD9, SD10, SD14, SD15, DP1 and DP2 without "Merrill")
* Image editing (exposure, colour, cropping); this is done in Lightroom or
  Photoshop
* Smoothing of the luminance, which costs fine detail; Lightroom has a control
  for it. The luminance noise reduction of URS-IMG-015 does not smooth
* Operating systems other than Windows
* Automatic updates
* A comparison of the image quality with other converters

## 3. Requirements

### 3.1 Input

| ID | Requirement | Source |
|----|-------------|--------|
| URS-INP-001 | The application shall read and interpret the X3F files of the Sigma DP1 Merrill, DP2 Merrill, DP3 Merrill and SD1 Merrill. | 6.1 |
| URS-INP-002 | The application shall accept X3F files of the Sigma SD1 (without "Merrill") and process them like those of the SD1 Merrill, without warranty. | 6.1, OP-53 |
| URS-INP-003 | The application shall accept X3F files in the raw resolutions Medium and Low, without warranty. | 2, OP-36 |
| URS-INP-004 | The user shall be able to select as the source a single X3F file, a list of X3F files or a directory with X3F files. | 6.1 |
| URS-INP-005 | When a directory is the source, the user shall be able to choose whether its subdirectories are included. Default: not included. | 6.1, OP-17 |
| URS-INP-006 | The user shall be able to add files and directories by dragging them into the application window. | 6.2, OP-21 |
| URS-INP-007 | The application shall never change, move or delete a source file. | 6.1, OP-69 |
| URS-INP-008 | Only files with the extension `.x3f`, in any capitalisation, shall be taken as source files. Other files that are selected, dragged in or found in a directory shall be ignored without notice; they shall appear neither in the file list nor in the result log. | 6.1, OP-82 |

### 3.2 Output files

| ID | Requirement | Source |
|----|-------------|--------|
| URS-OUT-001 | The application shall convert each X3F file into one DNG file that Adobe Lightroom and Adobe Photoshop (Camera Raw) can open. How this is verified is stated in URS-ACC-002; see also URS-LIM-010. | 1, 2, 6.1 |
| URS-OUT-002 | The user shall be able to specify a target directory. | 6.1 |
| URS-OUT-003 | When no target directory is specified, each DNG file shall be written into the directory of its own X3F file, also when the selected files come from several directories. | 6.1, OP-73 |
| URS-OUT-004 | The DNG file shall have the name of the X3F file with the extension `.dng`. | 6.1 |
| URS-OUT-005 | When subdirectories are included, the application shall reproduce the directory structure of the source in the target directory, below the directory created according to URS-OUT-009. | 6.1, OP-78 |
| URS-OUT-006 | The user shall be able to choose what happens when the target file already exists: skip the file, overwrite it, or write under a new name with a counter. Default: skip. | 6.1, OP-16 |
| URS-OUT-007 | The DNG shall store three values per pixel (DNG type LinearRaw). | 3 |
| URS-OUT-008 | The image data in the DNG shall be compressed without loss. | 6.1, OP-15 |
| URS-OUT-009 | When a target directory is specified, a directory selected as the source shall be created under its own name in the target directory, and its DNG files shall be written there (for example `Target\Holiday\...`). This shall apply with and without subdirectories. | 6.1, OP-78 |
| URS-OUT-010 | When a target directory is specified, the DNG files of individually selected files shall be written directly into the target directory. | 6.1, OP-78 |
| URS-OUT-011 | When two selected files result in the same target file, the rule chosen for existing target files (URS-OUT-006) shall apply to the second one. | 6.1, OP-77 |
| URS-OUT-012 | A file written under a new name shall get a counter in brackets after a space, for example `SDIM0128 (1).dng`. The smallest free counter from 1 upwards shall be used. | 6.1, OP-79 |

### 3.3 Image processing

| ID | Requirement | Source |
|----|-------------|--------|
| URS-IMG-001 | Adobe's default rendering of the DNG shall be comparable to the camera image of the same shot, apart from the accepted deviations in section 4. | 2, OP-51 |
| URS-IMG-002 | The DNG shall open with the white balance of the shot. | 6.1 |
| URS-IMG-003 | Each colour profile of the DNG (URS-IMG-018) shall contain a single colour matrix, the one that belongs to the white balance of the shot. | OP-56 |
| URS-IMG-004 | The colour profile of the DNG shall contain the tone curve of the camera image as its default curve, so that the DNG opens as bright as the camera image. | 6.1, OP-61 |
| URS-IMG-005 | Pixels that the camera lists as defective shall be replaced by values of their neighbours. | 6.1, OP-75 |
| URS-IMG-006 | The application shall reduce the colour noise. This step shall be switchable. Default: on. | 6.1, OP-46 |
| URS-IMG-007 | When the luminance noise reduction (URS-IMG-015) is switched off, the application shall leave the luminance noise unchanged. | 6.1, OP-43, OP-156 |
| URS-IMG-008 | The border correction of the camera (vignetting and colour cast) shall be stored in the DNG as a correction table. | 6.1, OP-37 |
| URS-IMG-009 | The application shall apply an additional correction of red and blue at the image border. This step shall be switchable. Default: on. | 6.1, OP-34, OP-54 |
| URS-IMG-010 | Dark tones shall be desaturated as the camera does in its own image. This step shall be switchable. Default: on. | 6.1, OP-38, OP-54 |
| URS-IMG-011 | Pixels that the camera marks as saturated shall be set to the white level in the DNG. | 6.1, OP-62 |
| URS-IMG-012 | The application shall be able to include in the DNG the colour matrix of the colour mode that was set on the camera for the shot. This step shall be switchable. Default: off. From version 0.4.0 on the colour mode shall be the one that the shot data name. | 6.1, OP-49, OP-54, OP-164 |
| URS-IMG-013 | The application shall be able to move very bright colours towards white, as the camera does in its own image (highlight desaturation). This step shall be switchable. Default: off. | 6.1, OP-50, OP-54 |
| URS-IMG-014 | When a file does not contain the camera value that the additional border correction (URS-IMG-009) needs, this step shall be omitted for the file. The file shall count as converted, and the result log shall note the omission. | 6.1, OP-88 |
| URS-IMG-015 | The application shall reduce the luminance noise in dark tones without smoothing the luminance: the sensor layers with less noise shall have a larger share in it. This step shall be switchable. Default: on. It acts only together with the colour noise reduction (URS-IMG-006). | 6.1, OP-156, OP-157 |
| URS-IMG-016 | The DNG shall show the colours of a shot correctly whether the camera was set to the colour space sRGB or Adobe RGB. | 14, OP-163 |
| URS-IMG-017 | The application shall be able to bring the cyan and blue tones of Adobe's default rendering closer to the camera image (blue tone adjustment). All other colours and the raw data shall stay as they are. This step shall be switchable. Default: on (from version 0.3.0; off in version 0.2.0). From version 0.4.0 on it shall act only on shots in the colour mode Neutral. | 6.1, 15, 16, 20, OP-165, OP-171, OP-183 |
| URS-IMG-018 | From version 0.4.0 on the DNG shall contain four colour profiles, with and without the blue tone adjustment (URS-IMG-017) and each of them with and without the colour matrix of the colour mode (URS-IMG-012), so that the user can change between them in the raw converter without converting the file again. The two switches, for the blue tones together with the colour mode of the shot (URS-IMG-017), shall determine which of the profiles applies when the DNG is opened. | 19, 20, OP-175, OP-183 |

### 3.4 Shot data and preview images

| ID | Requirement | Source |
|----|-------------|--------|
| URS-MET-001 | The application shall transfer the shot data of the X3F file into the DNG as far as an EXIF or DNG field exists for them: camera make and model, capture time, exposure, ISO, focal length, lens data, serial number and the white balance setting of the camera. | 6.1, 11.3, OP-13 |
| URS-MET-002 | Data of the camera for which no EXIF or DNG field exists (firmware version, autofocus and drive mode, colour mode, contrast, saturation and sharpness setting, sensor temperature) shall not be transferred. | 6.1, OP-66 |
| URS-MET-003 | The orientation of the shot shall be transferred, so that a shot taken in portrait orientation is displayed upright when the DNG is opened. | 6.1, OP-75 |
| URS-MET-004 | The DNG shall contain a small, uncompressed preview image of at most 256 pixels on its longer side. | 6.1, OP-14, OP-64 |
| URS-MET-005 | The DNG shall contain a preview image in JPEG format of at least 1024 pixels on its longer side. | 6.1, OP-14, OP-64 |
| URS-MET-006 | The DNG shall not contain a preview image in full size. | OP-64 |
| URS-MET-007 | The preview images shall be computed from the processed raw data. The camera image of the X3F file shall not be copied into the DNG. | 6.1, OP-55 |

### 3.5 Batch processing

| ID | Requirement | Source |
|----|-------------|--------|
| URS-BAT-001 | The application shall convert all files of the file list in one run. | 2, 6.1 |
| URS-BAT-002 | The application shall convert several files in parallel. It shall choose the number of parallel conversions itself from the number of processor cores and the available memory. | 6.1, OP-20 |
| URS-BAT-003 | A defective file and an unsupported file shall be reported as failed; the conversion of the remaining files shall continue. | 6.1, OP-19, OP-82 |
| URS-BAT-004 | At the end of a run the application shall show a result log that states for each file one of four results: converted, skipped (target file exists), cancelled, or failed with the cause of the failure. | 6.1, OP-19, OP-80 |
| URS-BAT-005 | The user shall be able to cancel a running conversion. DNG files that are already finished shall remain. | 6.1, OP-18 |
| URS-BAT-006 | On cancel, conversions in progress shall be stopped at once, and no unfinished DNG file shall remain in the target directory. | 6.1, OP-68 |
| URS-BAT-007 | The conversion time that is reached shall be documented. | OP-60 |
| URS-BAT-008 | The running time of the colour noise reduction shall be improved with reasonable effort compared with the prototype. No target value is set. | OP-45, R-08 |
| URS-BAT-009 | When a DNG file cannot be written for a reason that the source file does not cause (for example target directory not writable, disk full), the file shall be reported as failed with the cause; the conversion of the remaining files shall continue. | 6.1, OP-81 |
| URS-BAT-010 | The user shall be able to convert only the selected files of the file list. The other files and their results shall stay as they are. | 6.2, OP-174 |
| URS-BAT-011 | The user shall be able to convert again in one step all files that failed or were cancelled, without converting again the files that are already converted. | 6.2, OP-174 |
| URS-BAT-012 | A run shall not be interrupted because the computer goes to sleep on its own. | OP-193 |
| URS-BAT-013 | During a run the user shall see which files wait and which are being converted, and about how long the run will still take; this and the end of the run shall also be noticed when the user works in another application. | OP-197 |

### 3.6 User interface

| ID | Requirement | Source |
|----|-------------|--------|
| URS-UI-001 | The application shall have a graphical user interface. | 2, 6.2 |
| URS-UI-002 | The user interface shall show all conversion options clearly arranged: target directory, behaviour when the target file exists, inclusion of subdirectories, colour noise reduction, luminance noise reduction, desaturation of dark tones, highlight desaturation, additional border correction, colour matrix of the colour mode and blue tone adjustment. | 6.2, OP-12, OP-156, OP-165 |
| URS-UI-003 | The user interface shall show the shot data of the selected file: camera, lens, exposure and ISO. | 6.2, OP-12 |
| URS-UI-004 | The lens shall be shown with focal length and largest aperture as stored in the file, for example "19 mm F2.8". | 6.2, OP-74 |
| URS-UI-005 | The user interface shall show the progress of the whole conversion as the number of finished files and as a progress bar. | 6.2, OP-197 |
| URS-UI-006 | The application shall store the chosen settings for each Windows user and restore them at the next start. | 6.2, OP-57 |
| URS-UI-007 | The application shall offer a help in HTML format. | 6.2 |
| URS-UI-008 | User interface and help shall be available in German and in English. | 6.2, OP-22 |
| URS-UI-009 | As long as the user has not chosen a language, the language shall follow the language of Windows. When Windows is set neither to German nor to English, the language shall be English. | 6.2, OP-72 |
| URS-UI-010 | The user shall be able to switch the language. The chosen language shall be stored with the settings. | 6.2, OP-72 |
| URS-UI-011 | The user interface shall have an appealing, modern design according to the state of the art. | 6.2 |
| URS-UI-012 | The user interface shall offer a light and a dark mode and follow the setting of Windows. | 6.2, OP-23 |
| URS-UI-013 | The user interface shall be displayed sharply at every display scaling. | 6.2, OP-23 |
| URS-UI-014 | The stored settings shall comprise all conversion options including the target directory, the language, and the size and the place of the main window. The list of files shall not be stored. | 6.2, OP-83, OP-197 |
| URS-UI-015 | The help pages shall be installed with the application and shall open in the default browser of the user, without access to the internet. | 6.2, OP-84 |
| URS-UI-016 | The user interface shall show a preview of the selected file: the camera image, upright and in its right colours. | 6.2, OP-159 |
| URS-UI-017 | The user interface shall show a histogram of the selected file with brightness, red, green and blue. It shall be computed from the raw data. In addition the share of the pixels at which the sensor was saturated shall be shown. | 6.2, OP-160 |
| URS-UI-018 | The rows of the file list shall stand close together, so that many files are visible at once. | 6.2, OP-161 |
| URS-UI-019 | The user shall be able to open the directory of a finished DNG file and the target directory from the user interface. | 6.2, OP-174 |
| URS-UI-020 | The user shall be able to view the preview of the selected file in a large window of its own. | 6.2, OP-174 |
| URS-UI-021 | The user interface shall explain its functions where they are used, and it shall be usable with the keyboard and with a screen reader. | OP-197 |

### 3.7 Installation

| ID | Requirement | Source |
|----|-------------|--------|
| URS-INS-001 | The application shall be installed by an MSI package. | 6.3 |
| URS-INS-002 | The installer shall offer the choice between installing for the current user only, which needs no administrator rights, and installing for all users of the computer, which needs administrator rights. | 6.3 |
| URS-INS-003 | The installer shall let the user choose the installation directory. Default for all users: the standard Windows directory for 64-bit applications (`%ProgramFiles%`). Default for the current user: `%LocalAppData%\Programs`. | 6.3 |
| URS-INS-004 | The installer shall let the user choose whether a desktop icon is created. Default: not created. | 6.3, OP-86 |
| URS-INS-005 | The installation shall include the .NET runtime that the application needs; the user shall not have to install it beforehand. | 5, OP-24 |
| URS-INS-006 | The MSI package shall be delivered unsigned. | 6.3, OP-25 |
| URS-INS-007 | The help shall explain the SmartScreen warning that Windows shows for an unsigned package. | 6.3 |
| URS-INS-008 | Installing a newer MSI package shall replace the installed version. This is the only way of updating. | 6.3, OP-26 |
| URS-INS-009 | The README of the project shall explain the SmartScreen warning as well, including how to install nevertheless, because the help is available only after the installation. | 6.3, OP-85 |
| URS-INS-010 | The installer shall always create an entry in the start menu. | 6.3, OP-86 |
| URS-INS-011 | Installing a newer version and uninstalling shall leave the stored settings of the users in place. The help shall name the place where they are stored. | 6.2, OP-83 |
| URS-INS-012 | The dialogs of the installer shall show the licence terms of the Microsoft files that are excepted in URS-LIC-002 and shall install only after the user has agreed to them. | 6.3, OP-151 |

### 3.8 Platform

| ID | Requirement | Source |
|----|-------------|--------|
| URS-PLT-001 | The application shall run on Windows 11, x64. This is the supported platform and the one on which the application is tested. | 5, OP-10, OP-11 |
| URS-PLT-002 | The installer shall not block the installation on Windows 10. Windows 10 is without warranty. | 5, OP-10 |
| URS-PLT-003 | The application shall be built for x64 only. On Windows 11 for Arm this build runs in emulation; the installer shall not block the installation there. Windows 11 for Arm is without warranty. | 5, OP-11, OP-87 |
| URS-PLT-004 | The application shall not access the internet. | 2, OP-70 |

### 3.9 Licence and origin

| ID | Requirement | Source |
|----|-------------|--------|
| URS-LIC-001 | The Merrill Converter shall be published as open source under the Apache-2.0 licence. The images are excepted (URS-ART-009). | 2, OP-27, OP-146 |
| URS-LIC-002 | Third-party components, including .NET packages (NuGet), shall have a licence that is compatible with Apache-2.0. Excepted are the files of the .NET runtime that Microsoft provides under the .NET Library License or the Windows SDK License; they may be delivered with the application. | 2, 4, OP-32, OP-150 |
| URS-LIC-003 | Third-party components shall be listed in the licence files. | 4 |
| URS-LIC-004 | No libraries or programs of the Kalpanika X3F Tools shall be included or shipped. | 2, OP-05 |
| URS-LIC-005 | The use of the source code of the Kalpanika X3F Tools as a template shall be named in the documentation (README, help, architecture documentation). | 2, OP-05 |
| URS-LIC-006 | The copyright notice and the licence text of the Kalpanika X3F Tools shall be shipped in the licence files, as their BSD-style licence requires for derived code. | 2 |
| URS-LIC-007 | The licence texts shall contain a notice on warranty and liability: the application was developed and tested to the best of the author's knowledge and belief, but warranty and liability for damages are excluded as far as the law permits. | OP-189 |

The source code of the Kalpanika X3F Tools may serve as a template and
example (OP-05).

### 3.10 Constraints on the implementation

These are decisions of the user that bind the design.

| ID | Requirement | Source |
|----|-------------|--------|
| URS-CON-001 | The application shall be written in C# for .NET 10. | 4 |
| URS-CON-002 | The user interface shall be built with WPF in Fluent design. | 4, OP-07 |
| URS-CON-003 | The installer shall be built with the WiX Toolset. | 4, OP-08 |
| URS-CON-004 | Automated tests shall use xUnit. | 4, OP-09 |
| URS-CON-005 | The conversion shall be a C# library of its own, separate from the user interface. It shall contain the X3F decoder, the colour and noise processing and the DNG writer. | 4, OP-05, OP-06 |
| URS-CON-006 | The Adobe DNG SDK shall not be included. Its program `dng_validate` shall be used only as an external test tool at acceptance and shall not be shipped. | 4, OP-06 |
| URS-CON-007 | The colour noise reduction shall be an implementation of its own in C#; OpenCV shall not be used. | OP-45 |
| URS-CON-008 | The lossless compression shall be lossless JPEG, written by an encoder of its own in C#. | 6.1, OP-63 |
| URS-CON-009 | The JPEG preview image shall be written by an encoder of its own in C#; neither the imaging component of Windows nor a third-party package shall be used for it. The conversion library thereby stays independent of Windows. | OP-65 |
| URS-CON-010 | The feasibility prototype in the folder `Prototype/` shall not be the basis of the product code. | OP-33 |

### 3.11 Logo, icon and splash screen

| ID | Requirement | Source |
|----|-------------|--------|
| URS-ART-001 | The application shall have a logo and an icon. Both shall show the same motif. | 6.2, OP-109 |
| URS-ART-002 | The application shall show a splash screen when it starts. The splash screen shall contain an image that symbolises the purpose of the application. | 6.2, OP-109 |
| URS-ART-003 | The images for logo, icon and splash screen shall refer to the technical purpose of the application and to photography. | 6.2, OP-109 |
| URS-ART-004 | All images for logo, icon and splash screen shall be created with Higgsfield. | 4, OP-109 |
| URS-ART-005 | The splash screen shall show the name and the version of the application as text over the image. | 6.2, OP-110 |
| URS-ART-006 | The splash screen shall be visible for at least 2 seconds and until the main window is ready. | 6.2, OP-111 |
| URS-ART-007 | The icon shall be used for the program file, the main window, the taskbar, the shortcuts and the entry in the list of installed apps. | 6.2, 6.3, OP-112 |
| URS-ART-008 | The logo shall be shown in the title bar of the main window, on the help pages and in the dialogs of the installer. | 6.2, 6.3, OP-112, OP-197 |
| URS-ART-009 | The images shall be published under licence terms of their own, not under Apache-2.0. The terms shall permit the use and distribution of the images with the Merrill Converter and shall exclude their use for the training of models of artificial intelligence, as the terms of use of Higgsfield require. | 2, OP-146, R-15 |
| URS-ART-010 | The images shall not contain names, logos or trademarks of third parties and shall not depict a recognisable product. | 6.2, OP-116 |
| URS-ART-011 | The icon shall be recognisable in the small sizes in which Windows shows it. Logo and icon shall be recognisable in the light and in the dark mode. | 6.2, OP-115, OP-116 |

## 4. Accepted deviations and limits

The user has accepted the following by decision. They are not defects at
acceptance.

| ID | Deviation or limit | Source |
|----|--------------------|--------|
| URS-LIM-001 | Highlights: Adobe's default rendering stays 6 to 10 levels of 255 darker than the camera image in the brightest tones. | 11.1, OP-67 |
| URS-LIM-002 | Coloured overexposed areas, for example the sky around the sun, are white in the camera image and coloured in Adobe's default rendering. With highlight desaturation switched on (URS-IMG-013) the difference is largely removed; the colour is then removed from the raw data at these places. | 11.1, OP-50, R-11 |
| URS-LIM-003 | A strong orange appears redder in Adobe's rendering than in the camera image. | OP-47 |
| URS-LIM-004 | When the white balance is changed in Lightroom to artificial light, the colours differ visibly from what the camera would produce with its own setting for artificial light. With daylight settings the difference is hardly visible. | OP-56, R-12 |
| URS-LIM-005 | Shots taken in artificial light are not tested; all test files were taken in daylight. The values that Lightroom displays for colour temperature and tint are only calculated and not checked in Lightroom. | OP-56, R-12 |
| URS-LIM-006 | The camera image is the reference. An export from Sigma Photo Pro may look different; it is not compared. | OP-51, R-07 |
| URS-LIM-007 | Shots with ISO above 400 are converted without warranty; no test files exist. The strength of the colour noise reduction is fixed and does not depend on the ISO value. | OP-44, R-10 |
| URS-LIM-008 | For the DP3 Merrill and for the SD1 Merrill only one test file each exists. | R-04 |
| URS-LIM-009 | With the one test file of the SD1 Merrill, Adobe's default rendering stays brighter than the camera image. | R-13, OP-67 |
| URS-LIM-010 | The DNG is checked with the Adobe DNG Converter and `dng_validate` only. It is not checked in Lightroom and Photoshop themselves and not with raw converters of other makers. | OP-42, R-03, R-13, R-14 |
| URS-LIM-011 | With the luminance noise reduction switched on (URS-IMG-015), the noise in bright tones can be slightly higher than without it (measured: at most 0.02 steps of L*), and small coloured areas can become slightly brighter or darker. For ISO above 400 the effect is not tested. | 12.5, R-16 |
| URS-LIM-012 | The preview shows the image of the camera, not the DNG, and the histogram shows the raw data before the conversion. Neither changes with the conversion options. | 13.1, 13.2, OP-162 |
| URS-LIM-013 | The camera does not shift blue tones equally in every shot; the reason is only partly known (URS-LIM-016). With the blue tone adjustment switched on (URS-IMG-017), as after a fresh installation from version 0.3.0 on, light blue sky can therefore become too violet (seen in 2 of 22 measured shots). Shots in artificial light and with ISO above 400 are not tested with it. | 14.7, 15.4, R-17 |
| URS-LIM-014 | With the blue tone adjustment switched off, which is the default in version 0.2.0, cyan and blue tones of shots in the colour mode Neutral look greener in Adobe's rendering than in the camera image. | 14.6, OP-165 |
| URS-LIM-015 | The four colour profiles of a DNG (URS-IMG-018) share the raw data and the preview images, which belong to the profile that applies when the DNG is opened. While dark tones or highlights are desaturated, a profile with the other colour matrix therefore differs slightly from a new conversion with the switch changed (measured on 2 files: 0.3 and 0.5 of 255 steps on average). For shots in the colour mode Standard, whose matrix changes nothing, the profiles look the same in pairs. | 19, OP-175 |
| URS-LIM-016 | That the camera shifts cyan and blue tones in the colour mode Neutral only is probable but not proven: of 28 measured shots 4 are in Standard, among them the one of a colour chart, 1 is in Vivid and none in Portrait, Landscape or FC Blue. In single shots of these modes the colours can be farther from the camera image without the blue tone adjustment than with it (measured: 2 of 5, slightly). The colour profile with the adjustment can then be chosen in the raw converter. | 20, OP-183, R-17 |

## 5. Acceptance

| ID | Criterion | Source |
|----|-----------|--------|
| URS-ACC-001 | Each DNG converted from the acceptance test set passes the check with Adobe's `dng_validate` without errors. | 6.4, OP-29 |
| URS-ACC-002 | The Adobe DNG Converter reads each DNG converted from the acceptance test set without errors and renders it correctly. It uses the same image processing as Lightroom and Photoshop (Camera Raw); these programs themselves are not part of acceptance. | 6.4, OP-42 |
| URS-ACC-003 | For each file of the acceptance test set, Adobe's default rendering of the DNG is judged by visual comparison with the camera image. | 6.4, OP-42 |
| URS-ACC-004 | The acceptance test set consists of 7 public-domain files (CC0) from raw.pixls.us: 1 of the DP1 Merrill, 4 of the DP2 Merrill, 1 of the DP3 Merrill and 1 of the SD1 Merrill. | 6.4, OP-59 |
| URS-ACC-005 | The files of the acceptance test set are stored in the repository. | 6.4, OP-180 |
| URS-ACC-006 | The 20 private shots of the DP1 Merrill and DP2 Merrill are additional local test files. They are not stored in the repository. | 6.4, OP-28, OP-59 |
| URS-ACC-007 | Beyond the DNG, each requirement of this document is verified by a test, automatic or manual. The test concept defines the tests. | 6.4, OP-71 |
| URS-ACC-008 | The conversion time is not an acceptance criterion. | 6.4, OP-60 |
| URS-ACC-009 | The visual comparison (URS-ACC-003) is judged by the project owner by eye. An image passes when no disturbing difference is visible apart from the accepted deviations in section 4. No measured limit applies. | 6.4, OP-89 |

## 6. Related documents

| Document | Content |
|----------|---------|
| `Planning/Concept.md` | Concept with all decisions (`OP-nn`), risks (`R-nn`) and the findings of the feasibility prototype (in German); not part of the public repository (OP-201) |
| `Documentation/SRS.md` | Software Requirements Specification, refers back to this document |
| `Documentation/Architecture.md` | Architecture documentation (arc42) |
| `Documentation/TestConcept.md` | Test concept with the test cases for the requirements of this document |

## 7. Open points

None for version 0.2.0. URS-LIM-011 to URS-LIM-013 and the changes in this document for version
0.2.0 (OP-158, OP-162 and OP-166 of the concept) are confirmed with the order of
the project owner of 2026-12-30 to implement them (OP-168). The changes for
version 0.3.0 are confirmed with OP-171, OP-173 and OP-174 of the concept. The
changes for version 0.4.0 (URS-IMG-003, URS-IMG-012, URS-IMG-018, URS-LIM-015)
are confirmed with OP-164 and OP-175 of the concept, URS-ACC-005 with OP-180, and
the blue tone adjustment only for the colour mode Neutral (URS-IMG-017, URS-IMG-018,
URS-LIM-013, URS-LIM-014, URS-LIM-016) with OP-183.

The points that the first review left open (OP-76) are settled as follows.
Their identifiers are kept for reference.

| ID | Point | Settled by |
|----|-------|------------|
| URS-OPEN-01 | Files of the same name from different source directories; root of the reproduced directory structure | URS-OUT-009, URS-OUT-010, URS-OUT-011 |
| URS-OPEN-02 | Form of the new name with a counter | URS-OUT-012 |
| URS-OPEN-03 | Result log for skipped and cancelled files, failures at the target, files that are not X3F files | URS-BAT-004, URS-BAT-009, URS-INP-008 |
| URS-OPEN-04 | Extent of the stored settings; update and uninstalling | URS-UI-014, URS-INS-011 |
| URS-OPEN-05 | Display of the help; SmartScreen warning before the installation | URS-UI-015, URS-INS-009 |
| URS-OPEN-06 | Default for the desktop icon, entry in the start menu | URS-INS-004, URS-INS-010 |
| URS-OPEN-07 | Windows 11 for Arm | URS-PLT-003 |
| URS-OPEN-08 | Additional border correction without the camera value | URS-IMG-014 |
| URS-OPEN-09 | Visual comparison at acceptance | URS-ACC-009 |
