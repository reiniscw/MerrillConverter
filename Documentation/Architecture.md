# Merrill Converter - Architecture Documentation (arc42)

| | |
|---|---|
| Status | Released (OP-119) |
| Date | 2026-12-21 |
| Basis | `Documentation/URS.md`, `Documentation/SRS.md` and `Planning/Concept.md`, as of 2027-01-01 (decisions up to OP-197) |
| Template | arc42, <https://arc42.org> |

The names of projects, namespaces and types in this document are the planned
ones. The implementation may change a name where it has a reason; the
structure and the dependencies are binding. The names as built are in the
design documentation (`Documentation/SDD.md`).

## 1. Introduction and goals

### 1.1 Task

The Merrill Converter is a Windows desktop application that converts the raw
files (X3F) of the Sigma cameras DP1 Merrill, DP2 Merrill, DP3 Merrill and SD1
Merrill into Adobe DNG files for Adobe Lightroom and Photoshop (Camera Raw).
What it shall do is stated in the URS and, in detail, in the SRS.

The essential features:

* convert single files, lists of files and directories in one run,
* a DNG whose default rendering in Adobe software is comparable to the image
  the camera embeds in the X3F file,
* a simple graphical user interface in German and English,
* an installer.

### 1.2 Quality goals

| Priority | Quality goal | What it means here | Source |
|----------|--------------|--------------------|--------|
| 1 | Image quality | Adobe's default rendering of the DNG is comparable to the camera image, apart from the accepted deviations | URS-IMG-001, URS section 4 |
| 2 | Correct DNG files | Every DNG passes `dng_validate` and is read by the Adobe DNG Converter without errors | URS-ACC-001, URS-ACC-002 |
| 3 | Robust batch processing | A defective file does not stop a run; a cancelled or failed conversion leaves no unfinished file | URS-BAT-003, URS-BAT-006 |
| 4 | Simple operation | All options are visible in one window; no knowledge of the processing is needed | URS-UI-002 |
| 5 | Testability and maintainability | The conversion can be tested without the user interface and without Windows; every processing step can be tested on its own | URS-CON-005, URS-ACC-007 |

Running time is not a quality goal with a target value (URS-ACC-008).

### 1.3 Stakeholders

| Role | Expectation |
|------|-------------|
| Project owner | Decides the requirements, judges the image quality and accepts the product |
| User | A photographer with X3F files who edits in Lightroom or Photoshop; expects a simple tool that delivers DNG files |
| Developer | Implements and maintains the software; expects a structure in which the image processing can be changed and tested in isolation |
| Authors of the Kalpanika X3F Tools | Their source code serves as a template; they expect their copyright notice and licence text to be shipped (URS-LIC-006) |

## 2. Constraints

### 2.1 Technical constraints

| Constraint | Source |
|------------|--------|
| C# and .NET 10; the .NET runtime is shipped with the application | URS-CON-001, URS-INS-005 |
| User interface with WPF in Fluent design | URS-CON-002 |
| Installer as an unsigned MSI package, built with the WiX Toolset | URS-INS-001, URS-INS-006, URS-CON-003 |
| Automated tests with xUnit | URS-CON-004 |
| The conversion is a library of its own that does not depend on the user interface and uses no programming interface that exists only on Windows | URS-CON-005, SRS-GEN-006, SRS-GEN-007 |
| No Adobe DNG SDK, no OpenCV, no library or program of the Kalpanika X3F Tools; own DNG writer, own lossless JPEG encoder, own JPEG encoder, own colour noise reduction | URS-CON-006 to URS-CON-009, URS-LIC-004 |
| Windows 11, x64; one build for x64 | URS-PLT-001, URS-PLT-003 |
| No access to the internet | URS-PLT-004 |
| The code of the feasibility prototype is not the basis of the product code | URS-CON-010 |

### 2.2 Organisational constraints

| Constraint | Source |
|------------|--------|
| Open source under Apache-2.0; third-party components need a compatible licence, except some files of the .NET runtime (OP-150), and are listed in the licence files | URS-LIC-001 to URS-LIC-003 |
| The images are published under licence terms of their own, which exclude the training of models of artificial intelligence | URS-ART-009 |
| The origin from the Kalpanika X3F Tools is named in README, help and this document | URS-LIC-005 |
| Documents in English and Markdown in the folder `Documentation/` | Concept, section 10 |
| The acceptance test set is part of the repository; private shots and reference DNGs are not | URS-ACC-005, URS-ACC-006 |
| Over-engineering is to be avoided | Concept, section 10 |

### 2.3 Origin

The source code of the Kalpanika X3F Tools (<https://github.com/Kalpanika/x3f>,
BSD-style licence) served as a template for reading the X3F file, for the
colour conversion, for the selection of the border correction tables and for
the colour noise reduction. No code of the Kalpanika X3F Tools is included;
the corresponding parts are written anew in C#.

## 3. Context and scope

### 3.1 Business context

```mermaid
flowchart LR
    user["User"]
    app["Merrill Converter"]
    x3f[("X3F files")]
    dng[("DNG files")]
    adobe["Adobe Lightroom / Photoshop (Camera Raw)"]

    user -- "selects files, sets options, starts and cancels a run" --> app
    app -- "progress, results, shot data" --> user
    x3f -- "read only" --> app
    app -- "writes" --> dng
    dng -- "opened for editing" --> adobe
```

| Neighbour | Input to the application | Output of the application |
|-----------|--------------------------|---------------------------|
| User | Files and directories, conversion options, start, cancel, language | File list, preview, shot data and histogram of the selected file, progress, result of each file |
| X3F files | Raw image, camera data, shot data, camera image | None; source files are never changed (URS-INP-007) |
| DNG files | None | One DNG per X3F file |
| Adobe software | None | Reads the DNG; it is not called by the application |

### 3.2 Technical context

| Interface | Technology | Remarks |
|-----------|------------|---------|
| Source and target files | File system of Windows | Local drives, memory cards and network drives; files are addressed by path |
| Settings | One JSON file under `%AppData%\Merrill Converter` | Per Windows user (SRS-SET-003) |
| Help | HTML pages in the installation directory, opened in the default browser through the Windows shell | No web server, no access to the internet (SRS-HLP-001, SRS-HLP-002) |
| Windows | Display language, light or dark app mode, display scaling, number of processors, free physical memory | Read only |
| Installation | Windows Installer (MSI) | Start menu entry, optional desktop icon |

The application has no network interface.

Tools that are used for testing only and are not part of the product: Adobe
DNG Converter and `dng_validate` (URS-CON-006, URS-ACC-001, URS-ACC-002).

The images for logo, icon and splash screen are generated once with the
service Higgsfield (URS-ART-004). The finished image files are part of the
repository and of the installation; the application never contacts the
service.

## 4. Solution strategy

| Goal or constraint | Approach |
|--------------------|----------|
| Image quality | The processing steps and their values are those measured with the feasibility prototype and laid down in the SRS (sections 3.2 to 3.5, appendices A and B); the values added in version 0.2.0 (appendix C among them) are measured as sections 12, 14 and 15 of the concept describe. The colour is carried by a colour profile in the DNG; the raw values are changed only where the SRS demands it |
| Correct DNG files | One writer for the whole file, built on the DNG, EXIF and JPEG specifications; checked with `dng_validate` and the Adobe DNG Converter |
| Testability | The whole conversion and the logic of a run lie in a library without user interface and without Windows-specific code. Each processing step is a unit of its own with defined input and output |
| Robust batch processing | A conversion never throws across the boundary of the library; it returns a result. A DNG is written under a temporary name and renamed when complete |
| Simple operation | One main window; the logic behind it is separated from the window (MVVM), so that it can be tested |
| No third-party packages | The .NET base class library is sufficient; the product has no package dependency besides the .NET runtime (OP-103) |
| Avoid over-engineering | Three code projects, no plug-in mechanism, no dependency injection container, no logging framework, no database |

## 5. Building block view

### 5.1 Level 1: the whole system

```mermaid
flowchart TB
    subgraph product["Merrill Converter"]
        app["MerrillConverter.App<br/>WPF application"]
        core["MerrillConverter.Core<br/>conversion library"]
        installer["MerrillConverter.Installer<br/>MSI package"]
    end
    app -- "uses" --> core
    installer -. "packs" .-> app
    installer -. "packs" .-> core
```

| Building block | Responsibility | Target |
|----------------|----------------|--------|
| `MerrillConverter.Core` | Converts one X3F file into one DNG file; plans and executes a run over many files | `net10.0`, no Windows-specific code |
| `MerrillConverter.App` | Main window, settings, language, help; shows file list, options, preview, shot data and histogram, progress and results | `net10.0-windows`, WPF |
| `MerrillConverter.Installer` | MSI package with application, .NET runtime, help pages and licence files | WiX Toolset |

`MerrillConverter.App` depends on `MerrillConverter.Core`; there is no
dependency in the other direction (SRS-GEN-006).

Test projects: `MerrillConverter.Core.Tests` and `MerrillConverter.App.Tests`
(xUnit). They are not part of the product.

### 5.2 Level 2: MerrillConverter.Core

```mermaid
flowchart TB
    subgraph core["MerrillConverter.Core"]
        batch["Batch<br/>file list, target paths, run"]
        conversion["Conversion<br/>pipeline of one file"]
        x3f["X3f<br/>reader"]
        processing["Processing<br/>image data"]
        colour["Colour<br/>colour profile"]
        preview["Preview<br/>preview images"]
        dng["Dng<br/>writer"]
        jpeg["Jpeg<br/>lossless and baseline encoder"]
        histogram["Histogram<br/>raw data for the display"]
    end
    batch --> conversion
    conversion --> x3f
    conversion --> processing
    conversion --> colour
    conversion --> preview
    conversion --> dng
    preview --> jpeg
    dng --> jpeg
    histogram --> x3f
    histogram --> processing
    histogram --> colour
```

| Building block | Responsibility | SRS |
|----------------|----------------|-----|
| `X3f` | Reads file header, property list and camera data; decodes the raw image; recognises supported files; reads the shot data and the camera image for display without decoding the raw image | 3.1 |
| `Processing` | Black and white level, defective pixels, colour and luminance noise reduction, saturated pixels, border correction tables, desaturation of dark tones, highlight desaturation. Each step is a unit of its own that works on the image data in memory | 3.2, appendix B |
| `Colour` | White balance gains, colour matrix, ISO scaling, the values of the four colour profiles, the tone curve and the hue table of the blue tone adjustment | 3.3, appendices A and C |
| `Preview` | Renders the two preview images from the processed image data | 3.5 |
| `Jpeg` | Lossless JPEG encoder for the raw image, baseline JPEG encoder for the preview image, Huffman tables | SRS-DNG-005, SRS-PRV-011 |
| `Dng` | Writes the DNG file: image directories, raw image strips, gain maps, colour profiles, EXIF directory, preview images | 3.4, 3.5, 3.6 |
| `Histogram` | Computes the histogram of the raw data for the display, with the steps of `Processing` and `Colour` for levels, active area, saturated pixels and colour values; not part of the conversion | 3.14 |
| `Conversion` | Runs the steps of one file in the order of SRS section 2; applies the conversion options; reports progress; turns every failure into a result with a cause | SRS section 2, SRS-X3F-009, SRS-X3F-010, SRS-JOB-021 |
| `Batch` | Holds the file list; searches directories; computes target paths and applies the rule for existing target files; executes a run with several conversions at the same time; cancels | 3.7 |

Interfaces of the library that the application uses:

| Interface | Purpose |
|-----------|---------|
| File list | Add files and directories, remove files, empty the list (SRS-JOB-001 to SRS-JOB-003) |
| Shot data reader | Returns camera model, lens, exposure time, aperture and ISO value of one file (SRS-X3F-013) |
| Camera image | Returns the JPEG image that the camera stored in a file, with rotation and colour space, without decoding the raw image (SRS-X3F-015) |
| Histogram | Computes the histogram of the raw data of a file and the share of the saturated pixels; accepts a cancellation (SRS-HIS-001 to SRS-HIS-005) |
| Run | Takes the files to be converted, in the order of the file list, and the options; reports the progress of each file and the result of each file; accepts a cancellation (SRS-JOB-013 to SRS-JOB-023) |
| Options | The switches of the image processing, the target directory and the rule for existing target files |
| Result | One of converted, skipped, cancelled, failed; a cause code with its parameters; note codes |

Causes and notes leave the library as codes with parameters, not as texts.
The application translates them (SRS-JOB-020). This keeps the library free of
the language of the user interface.

### 5.3 Level 2: MerrillConverter.App

```mermaid
flowchart TB
    subgraph app["MerrillConverter.App"]
        view["View<br/>main window and splash screen (XAML)"]
        viewmodel["ViewModel<br/>state and commands of the main window"]
        services["Services<br/>settings, dialogs, help, Explorer, system information"]
        resources["Resources<br/>texts in German and English"]
        assets["Assets<br/>icon, logo, splash image"]
    end
    view --> assets
    view -- "data binding" --> viewmodel
    viewmodel --> services
    viewmodel -- "uses" --> corelib["MerrillConverter.Core"]
    view --> resources
    viewmodel --> resources
```

| Building block | Responsibility | SRS |
|----------------|----------------|-----|
| `View` | The main window: file list with its context menu, options, preview, shot data and histogram of the selected file, controls, progress. The window with the large preview. The window for messages and questions. The splash screen. Contains no logic besides the display | SRS-UI-001, SRS-UI-018 to SRS-UI-020, SRS-UI-024, SRS-UI-037, SRS-UI-039, SRS-UI-046 to SRS-UI-050, SRS-UI-052, SRS-UI-054 to SRS-UI-056, SRS-ART-003, SRS-ART-004, SRS-ART-009 |
| `ViewModel` | State of the main window and its commands: add and remove files, start a run with all files, with the selected ones or with those to be repeated, cancel it, lock during a run, open the Explorer, counts per result, translation of cause and note codes into texts. It uses the run, the reading of the shot data and the reading of preview and histogram through interfaces, so that a test can replace them. Preview and histogram are read in the background; the work for a file ends when another one is selected. It shows the messages for settings that cannot be stored, a directory that cannot be read or does not exist, and a help page or an Explorer that cannot be opened | SRS-UI-002 to SRS-UI-017, SRS-UI-021 to SRS-UI-023, SRS-UI-025, SRS-UI-028, SRS-UI-030, SRS-UI-031, SRS-UI-033 to SRS-UI-036, SRS-UI-038, SRS-UI-040, SRS-UI-045, SRS-UI-051, SRS-UI-053, SRS-SET-007, SRS-SET-008, SRS-HLP-008 |
| `Services` | Settings store (read and write the JSON file), decoding of the camera image for the preview with the JPEG decoder of Windows, file and directory dialogs, confirmation dialog, opening the help, opening the Explorer with a file marked, number of processors and free memory, the clock for the splash screen. Each service has an interface, so that the view model can be tested without Windows dialogs | 3.9, SRS-HLP-002, SRS-JOB-014, SRS-UI-035, SRS-UI-036 |
| `Resources` | All texts of the user interface in German and English | SRS-UI-015 |
| `Assets` | The image files that the application shows: icon and splash image | SRS-ART-007, SRS-ART-008 |

## 6. Runtime view

### 6.1 A run

```mermaid
sequenceDiagram
    actor U as User
    participant VM as ViewModel
    participant R as Run (Batch)
    participant C as Conversion
    participant FS as File system

    U->>VM: start
    VM->>R: start(files of the run, options)
    R->>R: compute target paths, apply rule for existing files
    par for each file, several at the same time
        R->>C: convert(source, target, options)
        C->>FS: read X3F file
        C->>C: process image data, colour profiles, preview images
        C-->>R: progress after each step
        C->>FS: write DNG under a temporary name
        C->>FS: rename to the final name
        C-->>R: result
    end
    R-->>VM: progress and result of each file
    VM-->>U: progress bar, result in the file list
    R-->>VM: run finished
    VM-->>U: count per result
```

* The target paths of all files are fixed before the first conversion starts,
  in the order of the file list. This makes the outcome independent of which
  conversion finishes first (SRS-JOB-011).
* A file whose target exists and whose rule is "skip" gets its result without
  being read. The rule applies once more when the DNG file is renamed to its final
  name (section 8.4).
* With the rule "overwrite", a later file of the list with the same target
  file overwrites the earlier one: its conversion starts only after the
  earlier one has its result, so that the target holds the last file of the
  list (SRS-JOB-011).

### 6.2 Cancel

```mermaid
sequenceDiagram
    actor U as User
    participant VM as ViewModel
    participant R as Run (Batch)
    participant C as Conversion
    participant FS as File system

    U->>VM: cancel
    VM->>R: cancel
    R->>C: cancellation signal
    C->>C: stops at the next check
    C->>FS: delete the temporary file
    C-->>R: result "cancelled"
    R-->>VM: result "cancelled" for stopped and not started files
    VM-->>U: results, count per result
```

A conversion checks the cancellation signal between its steps and inside the
long loops of the image processing and of the writing, so that it stops within
a fraction of a second (URS-BAT-006). Closing the main window during a run
follows the same path after the user has confirmed (SRS-UI-014). A file that
was planned as "skipped" but not reached before the cancel gets the result
"cancelled", like the other files that were not started (SRS-JOB-018).

### 6.3 Failure of one file

1. A step of the conversion finds that the file cannot be opened or read, is
   not an X3F file, comes from a camera that is not supported, lacks basic
   data, or the DNG cannot be written.
2. The conversion deletes its temporary file, if there is one, and returns
   the result "failed" with a cause code.
3. The run continues with the other files (SRS-JOB-015).

When only the data for a single step are missing, the conversion omits the
step, adds a note code to its result and continues (SRS-X3F-010).

### 6.4 Start of the application

1. The splash screen is shown with the splash image, the name and the
   version (SRS-ART-003, SRS-ART-004).
2. The settings file is read; when it is missing or unreadable, the values of
   a fresh installation apply (SRS-SET-005).
3. The language is set: the stored one or, when none is stored, German or
   English according to the display language of Windows (SRS-UI-016).
4. The main window is prepared with the stored options and an empty file
   list.
5. When the main window is ready and the splash screen has been visible for
   at least 2 seconds, the splash screen closes and the main window is shown
   (SRS-ART-005).

A change of the language is stored and takes effect at the next start
(SRS-UI-017).

## 7. Deployment view

```mermaid
flowchart TB
    subgraph pc["Computer of the user: Windows 11, x64"]
        subgraph install["Installation directory"]
            exe["MerrillConverter.exe<br/>MerrillConverter.Core.dll"]
            runtime[".NET 10 runtime (self-contained)"]
            help["help/de, help/en (HTML)"]
            licence["LICENSE, LICENSE-IMAGES,<br/>third-party notices"]
        end
        settings["%AppData%/Merrill Converter/settings.json"]
        shortcuts["Start menu entry, optional desktop icon"]
        browser["Default browser"]
    end
    exe -- "reads and writes" --> settings
    exe -- "opens" --> help
    help --> browser
    shortcuts --> exe
```

| Element | Description |
|---------|-------------|
| MSI package | One package for x64, unsigned. It installs either for the current user (`%LocalAppData%\Programs\Merrill Converter`, no administrator rights) or for all users (`%ProgramFiles%\Merrill Converter`, administrator rights) (SRS-INS-001 to SRS-INS-003). Its dialogs show the licence terms of some Microsoft files and continue only when the user accepts them (SRS-INS-015) |
| Application | Published self-contained for `win-x64`, so that no .NET installation is needed (SRS-INS-006). On Windows 11 for Arm the x64 build runs in the emulation of Windows |
| Settings file | Created by the application at the first change of a setting; not touched by installing or uninstalling (SRS-SET-006) |
| Update | A newer MSI package replaces the installed version of the same scope (SRS-INS-008). There is no update function in the application |
| Remembered installation directory | The package writes the installation directory into the registry of its scope (`Software\Merrill Converter`, value `InstallDirectory`, under `HKCU` for the current user and `HKLM` for all users) and reads it back at the next installation: a remembered directory takes the place of the proposed one of its scope, in the dialogs and in a silent installation, so that an update stays in the chosen directory; a directory given on the command line still wins. Uninstalling removes the value (SRS-INS-014, OP-131) |

Repository layout:

| Folder | Content |
|--------|---------|
| `src/MerrillConverter.Core`, `src/MerrillConverter.App` | Product code |
| `tests/MerrillConverter.Core.Tests`, `tests/MerrillConverter.App.Tests` | Automated tests |
| `installer/` | WiX project of the MSI package |
| `help/` | Sources of the help pages |
| `assets/` | Images for logo, icon and splash screen: the images as Higgsfield delivered them with the record of model, prompt and date, and the files derived from them (ICO, PNG) |
| `tools/` | Scripts and programs for test and build, not part of the product: list of the acceptance test set, writing of the reference DNGs, preview extractor, measuring program, tool that derives the icon, logo and splash files |
| `Documentation/`, `Planning/` | Documents; `Planning/` is not part of the public repository (OP-201) |
| `Prototype/` | Feasibility prototype; not part of the product |

## 8. Cross-cutting concepts

### 8.1 Image data in memory

* The raw image is held as one array of 16-bit values, three per pixel, for
  the whole stored image. The processing steps change it in place.
* One conversion needs several hundred megabytes: the X3F file (45 to 61 MB),
  the image array (97 MB in full resolution) and the working planes of the
  colour noise reduction. The value decides how many files are converted at
  the same time (SRS-JOB-014).
* Measured (WP-5.5, with the measuring program; i5-7500T, 4 logical
  processors, 31.8 GiB, .NET 10.0.15, release build, quiet machine): the peak
  working set of one conversion in full resolution with the default options of
  version 0.1.0
  is 513 to 546 MiB (peak private bytes 502 to 538 MiB) for the 7 files of the
  acceptance test set and 493 to 545 MiB for the private shots.
* Value used for SRS-JOB-014: 768 MiB per conversion
  (`MainViewModel.MemoryDemandPerConversion`). The margin above the measured
  demand is chosen by the developer because the .NET runtime frees the large
  arrays of finished conversions late in a run: the peak private bytes of
  runs with the 7 files were 1300, 1386, 2509 and 2288 MiB with 1, 2, 3 and 4
  conversions at the same time.

### 8.2 Parallel processing

* A run converts several files at the same time; their number is limited by
  the processors and the free memory (SRS-JOB-014).
* Inside a conversion the loops over image rows and strips run in parallel.
* Both levels use the thread pool of .NET, which limits the number of threads
  that work at the same time to the number of processors. No own threads are
  created.
* The user interface runs on its own thread and is never blocked by a run;
  progress and results are passed to it asynchronously.
* Measured (same computer as in section 8.1): a run with the 7 files of the
  acceptance test set took 21.9 s, 19.7 s, 19.1 s and 19.5 s with 1, 2, 3 and
  4 conversions at the same time.

### 8.3 Results instead of exceptions

* Inside the library a step reports an error by an exception that carries a
  cause code. The conversion of a file catches every exception, deletes its
  temporary file and returns a result. No exception leaves the conversion.
* An unexpected exception becomes the result "failed" with the cause
  "unexpected error" and the message of the exception.
* Causes and notes are codes with parameters; the application holds the texts
  in German and English.
* The result "skipped" carries the path of the existing target file; the
  application shows its directory (SRS-UI-004, OP-153). The result "converted"
  carries the path of the DNG file that was written (SRS-JOB-023).
* A source file that cannot be opened or read and a DNG file that cannot be
  written each have a cause code of their own; the message of Windows is
  passed on as a parameter of the code (SRS-X3F-014, SRS-JOB-016,
  SRS-JOB-020).

### 8.4 Writing files

* A DNG file is written under a temporary name in its target directory and
  renamed to its final name when complete. Only with the rule
  "overwrite" does the rename replace an existing file; with the other rules a file
  that has appeared since the plan was made is skipped or gets a number
  (SRS-JOB-010). After a failure or a cancel the temporary
  file is deleted (SRS-JOB-012, SRS-JOB-016, SRS-JOB-017).
* The file is brought to the disk in parts of 8 MB, with a check of the cancellation
  signal before each. Windows cannot interrupt this, so that a single flush of the whole
  file would hold up a cancel on a slow disk.
* Source files are opened for reading only (SRS-X3F-012).

### 8.5 User interface

* MVVM without a third-party package: the view model exposes properties and
  commands; two small helper classes provide change notification and commands
  (OP-103).
* The Fluent theme of WPF is switched on declaratively in the XAML of the
  application, in the form that follows the app mode of Windows: the resource
  dictionary `Themes/Fluent.xaml` of `PresentationFramework.Fluent` is merged
  into the resources of the application in `App.xaml`. The property
  `ThemeMode` is not set from code, because this use is marked as
  experimental (section 11, T-01).
* A WPF application is only system DPI aware by default. The application
  therefore declares per-monitor v2 DPI awareness in its application
  manifest, so that it adapts to the display scaling of each monitor; symbols
  are drawn as vector graphics.
* WPF centres a window that is larger than the work area all the same, so that
  its title bar lies outside the screen. The main window and the window with the
  large preview are therefore fitted into the work area of their monitor when
  they open and when the scaling or the work area changes (SRS-UI-024, OP-154).
  The main window first gets its size and place of the last time (SRS-SET-008).
* Messages and questions appear in a window of the application instead of the
  message box of Windows, which has no dark mode and no answers of its own
  wording (SRS-UI-052).

### 8.6 Language

* All texts lie in resource files, one set for English and one for German.
* The language is fixed at the start of the application and applies to the
  user interface, to causes and notes, and to the help that is opened.
* Numbers and names in files (X3F, DNG, settings) are always read and written
  independently of the language.

### 8.7 Settings

* The settings are one small JSON file. Whenever a setting changes, the file is
  read again and only this setting is changed in it, because the application can
  be open several times. The new file replaces the old one as a whole
  (SRS-SET-004).
* Unknown or missing entries are replaced by the values of a fresh
  installation, so that a file of an older or a newer version can be read.
* When the file cannot be written, the change stays in effect while the
  application runs, and the user gets a message once per cause
  (SRS-SET-007).

### 8.8 Version

One version number is defined in one place of the build. It appears in the
main window, in the `Software` field of the DNG and in the MSI package
(SRS-UI-022, SRS-DNG-011).

### 8.9 Tests

* The unit tests of the library do not need Windows: each
  processing step with small synthetic image data, the encoders by decoding
  their output again, the planning of target paths without the file system.
* The few tests that need file locks, access rights, the system information
  or the JPEG decoder of Windows lie in the test project of the application.
* For the tests, camera data and property list are data structures that a
  test can build; the conversion can be started with data in memory; the run
  takes the conversion as a part that a test can replace; the language and
  the settings folder can be set by a test.
* Tests that need real X3F files use the acceptance test set, which is part of the
  repository, and further test files that are present on the computer.
* The test concept defines the tests and the manual checks (URS-ACC-007).

### 8.10 Licence files

The repository and the installation contain the licence text of Apache-2.0,
the licence terms of the images (`LICENSE-IMAGES.txt`), a notice on warranty
and liability (`DISCLAIMER.txt`) and a file with the third-party notices. The
notice explains sections 7 and 8 of Apache-2.0, whose text stays unchanged
(SRS-GEN-020, OP-189). Apache-2.0 does not apply to the images, because the
terms of use of Higgsfield do not permit their use for the training of models
of artificial intelligence, which Apache-2.0 would allow (SRS-ART-016,
OP-146). The third-party notices hold the copyright notice and the licence
text of the Kalpanika X3F Tools. The installation
contains in addition the .NET runtime and the .NET Windows Desktop runtime
(SRS-INS-006), third-party components under the MIT licence; their licence
texts and their third-party notices are part of the licence files. Some
files of these runtimes, for example `D3DCompiler_47_cor3.dll` and
`vcruntime140_cor3.dll`, are under the .NET Library License or the Windows
SDK License of Microsoft instead (SRS-GEN-012, OP-150); section 5 of the
third-party notices names them and holds both licence texts. Both licences
demand that end users agree to terms that protect these files; the installer
therefore has a licence page, whose text the build takes from section 5 of
the notices and from `DISCLAIMER.txt`, with headings of its own (SRS-INS-015, OP-151, OP-179). The MSI
package contains in addition components of the WiX UI extension under MS-RL;
they are listed with the licence text and the link to the source (section 11,
T-07). The full text of the MS-RL and the third-party notices of the .NET
Windows Desktop runtime are taken from their official sources: `LICENSE.TXT`
of `wixtoolset/wix`, tag `v5.0.2`, and `THIRD-PARTY-NOTICES.TXT` of
`dotnet/wpf`, tag `v10.0.15` (OP-130). Further components are listed only if
some are added (SRS-GEN-011 to SRS-GEN-014, SRS-GEN-020).

### 8.11 Logo, icon and splash screen

* The motifs are generated with Higgsfield. The delivered images and a record
  of model, prompt and date lie in `assets/`; the files that the product
  uses are derived from them by scaling, cropping, removal of the background
  and conversion of the file format only. For the dialog images of the
  installer, which have a fixed size, the logo (banner) or a section of the
  image of the packaging (welcome and closing dialogs) is in addition placed
  on a plain single-coloured area (SRS-ART-013, SRS-ART-014, OP-129, OP-187).
* One icon file with several sizes serves the program file, the window, the
  shortcuts and the entry in the list of installed apps (SRS-ART-008).
* The splash screen is a small window of the application. Name and version
  are text of the application, so that the version comes from the one place
  of section 8.8 and the image file holds no text.
* The application contains the splash image as the unchanged file that
  Higgsfield delivered (2720 x 1530 pixels, 5.8 MB), because the terms of use
  do not permit removing its marks of origin, and a scaled file would lose
  them. WPF scales it to 1280 x 720 pixels when it decodes the file
  (SRS-ART-017, OP-147).
* The splash screen holds no text that depends on the language.
* Logo and icon show the motif on a light tile with rounded corners, cut out
  of the white background of the generated image. One version thereby serves
  the light and the dark mode (SRS-ART-012, OP-115).

## 9. Architecture decisions

"Project owner" marks a decision recorded in section 8 of the concept. The
others are decisions of this document.

| No. | Decision | Reason | Decided by |
|-----|----------|--------|------------|
| AD-01 | Own conversion library in C# with own X3F decoder and own DNG writer | No library of the Kalpanika X3F Tools and no Adobe DNG SDK shall be included | Project owner (OP-05, OP-06) |
| AD-02 | Lossless JPEG encoder and baseline JPEG encoder as own code | No package is needed; the library stays independent of Windows | Project owner (OP-63, OP-65) |
| AD-03 | The logic of a run lies in the same library as the conversion | It is independent of the user interface and can be tested automatically; one library is the least effort | Project owner (OP-102) |
| AD-04 | MVVM without a third-party package | One window needs only two small helper classes; the product stays free of third-party packages | Project owner (OP-103) |
| AD-05 | Diagrams of this document in Mermaid | Text in Markdown, versioned with the document | Project owner (OP-104) |
| AD-06 | The library targets `net10.0`, the application `net10.0-windows` | Enforces at build time that the library uses nothing that exists only on Windows | This document |
| AD-07 | Results with cause codes instead of exceptions and texts at the boundary of the library | A failure of one file must not stop a run; the library stays free of the language of the user interface | This document |
| AD-08 | Temporary file and rename for every DNG | The simplest way to guarantee that no unfinished DNG is visible | This document |
| AD-09 | Parallelism on two levels with the thread pool of .NET, without own threads | Uses all processors without managing threads; the number of files at the same time is limited by memory | This document |
| AD-10 | Fluent theme switched on in the XAML of the application; `ThemeMode` is not set from code | Setting it from code is marked as experimental and may change | This document |
| AD-11 | Texts in resource files; language fixed at the start | Standard mechanism of .NET; a change at run time is not required | This document, following OP-96 |
| AD-12 | Settings as a JSON file, read and written with the JSON support of .NET | Readable, no package, no registry | This document, following OP-101 |
| AD-13 | Self-contained deployment for `win-x64` | The .NET runtime is shipped | Project owner (OP-24) |
| AD-14 | One MSI package that installs per user or per machine (dual-purpose package of Windows Installer; `Package/@Scope="perUserOrMachine"` in WiX) | One package for both scopes, as required | This document, following URS-INS-002 |
| AD-15 | No dependency injection container, no logging framework, no plug-in mechanism | Three projects and one window do not need them; there is no log file | This document, following OP-93 |
| AD-16 | The splash screen is a window of the application, not the static start image that WPF offers | It has to show the version as text and to stay for at least 2 seconds; the static start image can do neither | This document, following OP-110, OP-111 |
| AD-17 | The images are generated with Higgsfield and stored in the repository together with the record of their generation | Required; the record makes the origin of every image traceable | Project owner (OP-109) |

## 10. Quality requirements

### 10.1 Quality tree

| Quality | Refinement |
|---------|------------|
| Functional suitability | Image quality; correct DNG files; complete shot data |
| Reliability | A failure stays with its file; no unfinished files; source files untouched |
| Usability | One window; German and English; light and dark mode; sharp at every scaling |
| Maintainability | Library without user interface and without Windows; steps testable on their own; no third-party packages |
| Performance | No target value; the colour noise reduction is faster than in the prototype |
| Portability | Out of scope for the product; the library is nevertheless free of Windows-specific code |

### 10.2 Quality scenarios

| No. | Scenario | Expected behaviour | Source |
|-----|----------|--------------------|--------|
| Q-01 | The 7 files of the acceptance test set are converted with the default options | Each DNG passes `dng_validate`; the Adobe DNG Converter reads it; its rendering is comparable to the camera image | URS-ACC-001 to URS-ACC-003 |
| Q-02 | A run contains a file that is not an X3F file, a Quattro file and a file cut off in the middle | These three get the result "failed" with their cause; all other files are converted | SRS-X3F-001, SRS-X3F-003, SRS-X3F-009, SRS-JOB-015 |
| Q-03 | The user cancels a run of 100 files while 4 are being converted | The 4 conversions stop at once; no unfinished file remains; finished DNG files remain; all other files have the result "cancelled" | SRS-JOB-017, SRS-JOB-018 |
| Q-04 | The disk becomes full during a run | The affected files get the result "failed" with the cause; no partly written file remains; the run continues | SRS-JOB-016 |
| Q-05 | Two files of the same name from different directories are converted into one target directory | The first in the file list is written; the rule for existing files applies to the second; the outcome is the same in every run | SRS-JOB-011 |
| Q-06 | A developer changes a processing step | The step is verified by automated tests of the library without starting the application and without X3F files | URS-CON-005 |
| Q-07 | The library is built | The build fails when the library uses a programming interface that exists only on Windows | SRS-GEN-007 |
| Q-08 | The application runs on a monitor scaled to 150 % in dark mode | Texts and symbols are sharp; the window follows the dark mode | SRS-UI-019, SRS-UI-020 |

## 11. Risks and technical debt

The risks of the project as a whole are listed in section 9 of the concept
(R-01 to R-17). The following concern the architecture.

| No. | Risk | Measure |
|-----|------|---------|
| T-01 | The Fluent theme of WPF is young. Setting `ThemeMode` from code is marked as experimental in .NET 9 (diagnostic WPF0001), and the documentation of .NET 10 calls the Fluent style support still in progress. Whether switching the theme on in XAML follows the app mode of Windows reliably in .NET 10 is not verified | Verify at the start of the implementation with a minimal window. Fallback: accept the experimental interface, which the build then has to allow explicitly. Result of the trial (WP-0.10, 2026-12-21, .NET 10.0.15, SDK 10.0.404): the theme is switched on by merging `Themes/Fluent.xaml` of `PresentationFramework.Fluent` into the resources in `App.xaml`; WPF then treats the application as `ThemeMode.System`. No interface marked as experimental is used: the build passes with warnings as errors and without suppressing WPF0001, which in .NET 10 is still an error for every use of `ThemeMode` from code, independent of the warning settings. In the automated trial light and dark were rendered correctly including the title bar, all standard controls were styled, and the splash window without frame was shown before the main window. WPF is only system DPI aware by default; the application declares per-monitor v2 in its manifest (section 8.5). The fallback is not needed. Still open (manual, project owner, A-11 of the plan): following a change of the app mode at run time, and the display at other scalings |
| T-02 | An MSI package for both scopes is more demanding than a package for one scope: choice of the scope in the dialogs, different default directories, no replacement across scopes (OP-98) | Build and test the installer early, in both scopes, including update and uninstall. Result of the trial (WP-0.11, 2026-12-21, WiX 5.0.2): a dual-purpose package (`Package/@Scope="perUserOrMachine"`) with an own dialog sequence of WixUI dialogs (WelcomeDlg, InstallScopeDlg, InstallDirDlg, FeaturesDlg) passes the ICE validation (ICE27 and ICE57 suppressed on purpose). On the development computer, without elevation, installation for the current user, major upgrade, refusal of an older version (exit code 1603) and uninstallation succeeded, silent and through the dialogs; the log confirms that no elevation was needed. The default directories of both scopes are set by own actions, because Windows Installer redirects ProgramFiles64Folder in per-user mode. FindRelatedProducts runs by default before the scope is chosen and is not repeated in the execute sequence; it is moved behind the dialogs. The dialogs take images of 493 x 58 and 493 x 312 pixels (BMP or any format of the Windows imaging component). A directory chosen at the first installation was not kept by an upgrade; settled with OP-131 (SRS-INS-014): the package remembers the directory in the registry of its scope (section 7), and the automated installer check (`tools/Test-Installer.ps1`) shows for the current user that an update stays in the chosen directory. A standard user without administrator rights is offered the current user only. No recorded test exists for the installation for all users and the behaviour across the scopes (TC-S-02, TC-S-04, TC-S-05); the project owner has tested the package and accepts this for 0.1.0 (OP-148) |
| T-03 | The memory demand of one conversion is only estimated. With several conversions at the same time the free memory can become the limit | Measure during implementation; the number of conversions at the same time follows the measurement (SRS-JOB-014). Result (WP-5.5): 493 to 546 MiB peak working set per conversion in full resolution; the application counts 768 MiB per conversion (section 8.1) |
| T-04 | The own encoders (lossless JPEG, baseline JPEG) are checked only with the Adobe DNG Converter and Windows (R-14) | Automated tests that decode the output again; `dng_validate` at acceptance. First run on 2026-12-29 (WP-9.1): no error for 14 DNGs, and the raw data decoded by it are identical to those of the uncompressed reference DNGs |
| T-05 | The colour noise reduction dominates the running time (R-08) | Improve with reasonable effort (SRS-GEN-019); no target value. Result (WP-4.4, computer of section 8.1, each file in its own process): the colour noise reduction of the product takes 2.64 to 2.80 s per file of the acceptance test set, that of the prototype 6.76 to 7.22 s; the ratio is 0.38 to 0.41 for all 27 test files. A whole conversion with the default options takes 4.2 to 4.6 s (prototype 8.5 to 9.2 s), inside a run from the second file on about 2.9 s. The product computes bit for bit what the prototype computes (TC-F-03). These values are those of version 0.1.0, that is without the luminance noise reduction; section 12 of the SDD has those of version 0.2.0 |
| T-06 | Which raw format the Sigma SD1 writes is not known; the recognition of supported files by the data format may also accept files of older cameras (SRS section 6.2) | Without warranty; correct when a file of such a camera is available |
| T-07 | For WiX v7 an "Open Source Maintenance Fee" applies when the binary releases are used for revenue-generating activities above a threshold. The Merrill Converter is open source without revenue; the terms of the version used have to be read before the installer is built | Check the terms when the WiX version is chosen, at the start of the implementation (`Planning/ImplementationPlan.md`, WP-0.11). Result (WP-0.11, 2026-12-21): WiX v5 and older are published under MS-RL only. From v6 the binary releases fall under the Open Source Maintenance Fee agreement; the fee is owed only for revenue-generating use by users with an annual gross revenue of at least US$10,000, so the Merrill Converter would be exempt, but v7 requires an explicit acceptance of the agreement before building, also from exempt users. The project owner chose WiX 5.0.2, which needs no agreement (OP-127 of the concept); its community security fixes ended on 2026-02-05. The MSI package contains components of the WiX UI extension under MS-RL (uica.dll for the check of the path, four small icons, the dialog definitions and their English texts); they are listed in the third-party notices with the licence text and the link to the source (section 8.10) |
| T-08 | The terms of use of Higgsfield can restrict the publication of the generated images | Checked on 2026-12-29; the result is recorded in `assets/README.md`. Use, publication and sublicensing are permitted, independent of the subscription; the training of models of artificial intelligence with the images is not. The images are therefore published under licence terms of their own instead of Apache-2.0 (OP-146, SRS-ART-016). The terms also do not permit removing the marks of origin that Higgsfield embeds; the application therefore contains the splash image as the unchanged delivered file (OP-147, SRS-ART-017) |
| T-09 | A generated image is rich in detail; reduced to 16 pixels the motif may not be recognisable | Generate a simplified drawing of the same motif for the small sizes (SRS-ART-007); judge the icon in its real sizes early |
| T-10 | A generated image can resemble an existing logo or product without this being intended | Inspection of the images by the project owner before they are used (SRS-ART-015) |

Technical debt: none at the start of the implementation. The feasibility
prototype stays in the repository as a reference for measurements; it is not
maintained.

## 12. Glossary

The terms of the URS (section 1.3) and of the SRS (section 1.2) apply. In
addition:

| Term | Meaning |
|------|---------|
| arc42 | Template for architecture documentation with twelve sections |
| MVVM | Model-View-ViewModel: a pattern that separates a window (view) from its state and commands (view model) |
| Self-contained deployment | A way of publishing a .NET application in which the .NET runtime is delivered with it |
| Dual-purpose package | An MSI package that can be installed for the current user or for all users |
| Thread pool | The set of worker threads that .NET provides and manages |
| Cause code, note code | The identifier of a cause or a note that the library returns; the application turns it into a text |
| Temporary file | The file under which a DNG is written before it gets its final name |
| Splash screen | The window that the application shows while it starts |
| Higgsfield | The service with which the images of the application are generated |
