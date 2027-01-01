# Merrill Converter - Software Design Documentation (SDD)

| | |
|---|---|
| Status | Released for version 0.1.0 (OP-149); brought up to date with the source code of version 0.5.0 |
| Date | 2027-01-01 |
| Basis | Source code of version 0.5.0; `Documentation/SRS.md`, `Documentation/Architecture.md` and `Planning/Concept.md` (decisions up to OP-199) |

## 1. Introduction

### 1.1 Purpose of this document

This document describes the Merrill Converter as it is built: the projects and
types, the data they exchange, the algorithms with the details that the
requirements leave open, and the measured values that the design rests on. It
is written for a developer who changes the program.

It does not repeat the other documents:

| Question | Document |
|----------|----------|
| What shall the application do, with which formulas and constants? | `Documentation/SRS.md` |
| Which building blocks are there, and why is it built this way? | `Documentation/Architecture.md` |
| How is it tested? | `Documentation/TestConcept.md` |
| How exactly is it built? | this document |

The names of types in the architecture documentation are the planned ones; the
names in this document are those of the source code. Section 2.3 lists where
the two differ.

### 1.2 Conventions

* Paths are relative to the repository root. In the sections 3 to 11 source
  files are given relative to `src/MerrillConverter.Core/`, in section 13
  relative to `src/MerrillConverter.App/`.
* "Prototype" is the feasibility prototype in `Prototype/MerrillProto/`. "As in
  the prototype" means that the same numbers are computed; section 6 of the SRS
  and section 14 of this document list these details.
* `H` and `W` are height and width of the stored image, `AH` and `AW` those of
  the active area, in pixels.
* 1 MiB is 1,048,576 bytes; 1 MB is 1,000,000 bytes.

## 2. Structure of the source code

### 2.1 Projects

| Project | Content | Target |
|---------|---------|--------|
| `src/MerrillConverter.Core` | Conversion library | `net10.0` |
| `src/MerrillConverter.App` | WPF application; the program file is `MerrillConverter.exe` | `net10.0-windows` |
| `installer/MerrillConverter.Installer.wixproj` | MSI package (section 15) | WiX Toolset 5.0.2 |
| `tests/MerrillConverter.Core.Tests` | Tests of the library | `net10.0` |
| `tests/MerrillConverter.App.Tests` | Tests of the application, and the tests of the library that need Windows | `net10.0-windows` |
| `tools/MerrillConverter.CommandLineConverter` | Converter for the command line and measuring program | not delivered |
| `tools/MerrillConverter.PreviewExtractor` | Takes preview images out of DNG and X3F files for the visual comparison | not delivered |
| `tools/MerrillConverter.DrawingTool` | Derives icon, logo and dialog images from the images in `assets/` | not delivered |

`MerrillConverter.slnx` holds all projects except the installer, which needs
the published application. Library and application use no NuGet package.

### 2.2 Folders and namespaces

The namespaces follow the folders. In the library:

| Folder | Content |
|--------|---------|
| (root) | What all parts share: `ConversionResult`, `ResultStatus`, `CauseCode`, `NoteCode`, `ConversionException`, `ConversionStep`, `StepContext`, `ValueCopy` |
| `X3f/` | Reader of the X3F file |
| `Processing/` | Steps 2 to 8 of the conversion |
| `Colour/` | Colour values, colour profile, tone curve |
| `Preview/` | Preview images |
| `Histogram/` | Histogram of the raw data for the main window |
| `Jpeg/` | Lossless and baseline JPEG encoder |
| `Dng/` | DNG writer |
| `Conversion/` | Conversion of one file, options, writing under a temporary name |
| `Batch/` | File list, plan and execution of a run |

In the application: `ViewModel/`, `Services/`, `Splash/`, `Resources/`; the
main window and `App.xaml` lie in the root of the project.

### 2.3 Differences from the architecture documentation

The structure and the dependencies are those of section 5 of the architecture
documentation. These points differ in name or detail:

| Architecture documentation | As built |
|----------------------------|----------|
| Building block `View` | No folder of that name: `MainWindow.xaml` in the root, the splash screen in `Splash/` |
| Building block `Assets` | No folder in the project: the files are linked from `assets/` at the repository root as resources `Assets/...` |
| Interface "shot data reader" of the library | `X3fReader.ReadShotData` returns the property list; `ShotDataDisplay` of the application takes camera, lens, exposure time, aperture and ISO value from it |
| Interface "options" of the library | Divided: `ConversionOptions` holds the switches of the image processing; target directory and `ExistingTargetFileRule` are parameters of `RunPlan.Create` |
| "Measuring program" of the test concept | `tools/MerrillConverter.CommandLineConverter` |
| Cause codes "with parameters" | One parameter: the text `ConversionResult.CauseMessage` |
| Start of the application, step 5: the splash screen closes and the main window is shown | The main window is shown first and the splash screen closes directly afterwards, so that the application is never without a window |

### 2.4 Build settings

`Directory.Build.props` holds what applies to all projects except the
prototype: the one version number (`Version`), nullable reference types,
warnings as errors, CA1416 (use of an interface that exists only on Windows)
as an error, and the output folder `artifacts/`.

The version reaches the program through the informational version of the
library: `DngWriter.ApplicationVersion` cuts off the source revision that the
build appends after a `+`. The main window, the splash screen and the field
`Software` of the DNG take it from there, the MSI package from the property
`Version`.

## 3. Data structures of the library

| Type | Content | Changed after creation |
|------|---------|------------------------|
| `X3fHeader` | Format version, rotation, white balance setting, colour mode | no |
| `PropertyList` | Names and values of the shot data, in the order of the file | no |
| `CameraData` | Texts, property lists and matrices of the camera data, by name | no |
| `CameraDataMatrix` | Dimensions and either whole numbers (`Integers`) or floating-point numbers (`Floats`) | no |
| `RawImage` | `Width`, `Height`, `Data` | `Data`, by the processing steps |
| `X3fContent` | The four parts above that the conversion needs: header, property list, camera data, raw image | only through `RawImage` |
| `PixelRectangle` | Left, top (inclusive), right, bottom (exclusive) in positions of the stored image | no |
| `BlackAndWhiteLevel` | Black level per layer (`double`), white level per layer (`int`) | no; step 4 returns a new one |
| `ColorValues` | White balance gains of the shot and of "Overcast", matrix `M` (`CameraToXyz`), the matrix with the other position of the switch for the colour mode (`OtherCameraToXyz`), ISO scaling | no |
| `BorderCorrectionTable`, `BorderCorrectionTables` | Rows, columns and factors of one layer; the tables of the three layers | no |
| `ColorProfile`, `ProfileVariant` | The values that all colour profiles of the DNG share, with the main profile and the additional ones; name, matrices and hue table of one profile | no |
| `PreviewImages` | Small preview image (`RgbImage`) and JPEG preview image (`JpegImage`) | no |
| `DngContent` | Everything the DNG writer stores | no |
| `CameraImage` | JPEG data of the camera image as stored, rotation, whether it is in Adobe RGB | no |
| `RawHistogram` | 110 classes for brightness, red, green and blue; share of the saturated pixels | no |

**Raw image.** `RawImage.Data` is one array of `ushort` with three values per
pixel: the value of layer `k` at column `x` and row `y` stands at
`(y * Width + x) * 3 + k`. `k` = 0 is the bottom layer of the sensor, 1 the
middle, 2 the top layer; in the DNG they are the planes 0, 1 and 2. The array
holds the whole stored image, not only the active area, and is changed in
place by the steps 3, 4, 5, 7 and 8. There is no second copy of it.

**Immutability.** The types with levels, colour values, tables and the colour
profile copy the lists they are given (`ValueCopy`), and `CameraData` offers its
dictionaries for reading only, so that a step cannot change the data of another
step. `RgbImage` and `JpegImage` hold the array they are given without a copy.
All types can be constructed by a test, so that the steps can be tested one by
one.

**Matrices.** A 3 x 3 matrix is a list of nine `double` values, row by row
(`Colour/Matrix3.cs`).

## 4. Reading the X3F file

`X3fReader.Read` opens the file with `FileAccess.Read` and `FileShare.Read` and
without a buffer of its own, because it reads whole sections. All numbers are
little-endian. The order is chosen so that a file that is not supported is
recognised before anything is decoded:

1. file header, 2. directory of the sections, 3. type of the camera data,
4. search for the raw image, 5. camera data, 6. property list, 7. raw image.

`X3fReader.ReadShotData` executes the steps 1, 2 and 6 only.

`X3fReader.ReadCameraImage` executes the steps 1, 2 and 6 and reads the JPEG data
of the largest preview image (section type 2, format 18). It returns `null` when
there is none that can be read; only errors of the file system are exceptions.

### 4.1 File header and directory

* Header (`X3f/X3fHeader.cs`): 104 bytes; identifier `FOVb` at byte 0, version
  at 4 (main version in the upper 16 bits; 4 and higher means "camera not
  supported"), rotation at 36, white balance setting at 40 and colour mode at
  72, both as texts of up to 32 bytes.
* Directory (`X3f/X3fDirectory.cs`): the last 4 bytes of the file hold its
  position. It has the identifier `SECd`, a header of 12 bytes and one entry of
  12 bytes per section: position, size, type. A directory that cannot be read
  counts as a missing file header.

### 4.2 Property list

`X3f/PropertySection.cs` reads the section `PROP`: header of 24 bytes with the
number of entries at byte 8, then 8 bytes per entry with the positions of name
and value, then the texts in UTF-16. A list that cannot be interpreted counts as
empty. The entries state the positions of their texts; when all texts together have more
characters than the section has bytes, the list counts as not readable, so that many entries
that name the same long text do not use up the memory (SRS-X3F-017). When a name occurs more than once, the last value counts; an entry with
an empty value counts as not present.

### 4.3 Camera data

`X3f/CameraDataSection.cs` reads the section `CAMF`: identifier `SECc`, header
of 28 bytes with the type (byte 8), the decoded length (12), the start value
(16), the values per row (20) and the rows (24). Only type 4 is accepted.

* The data are compressed in the same way as a layer of the raw image
  (`TrueDecoder`, section 4.4). The Huffman table takes the first 32 bytes. The
  decoded values have 12 bits; two of them give 3 bytes.
* The decoded bytes hold a sequence of entries with the identifiers `CMbT`
  (text), `CMbP` (property list) and `CMbM` (matrix), each with a header of
  20 bytes. The entries have to fill the decoded bytes exactly; anything else means
  damaged camera data (SRS-X3F-016).
* A decoded length for which the compressed data have fewer bits than values, a row buffer
  longer than the number of values and more matrix dimensions than fit into the data are
  recognised before memory is allocated. The characters of names and texts, the matrix
  elements and the bytes of the lists of texts and dimensions together may be up to four
  times as many as the camera data have bytes (`ContentBudget`), because entries may share
  parts (SRS-X3F-017).
* Types of the matrix elements: 3 is a 32-bit floating-point number, 0 a signed
  16-bit number, 1 and 2 are unsigned 32-bit numbers, 5 unsigned 8-bit, 6
  unsigned 16-bit numbers.

`CameraData.GetMatrixForWhiteBalance` finds the matrix that belongs to a white
balance setting; for "Daylight" without an entry it takes "Sunlight".

### 4.4 Raw image

The raw image is the first section `IMAG` or `IMA2` whose type and format give
`0x0001001E` or `0x0003001E`. Sections of the type 2 are preview images. When a
file has raw images in other formats only, the camera counts as not supported;
without any raw image the cause is "raw image missing".

`X3f/RawImageDecoder.cs` reads the section: header of 28 bytes (columns at byte
16, rows at 20), three start values of 16 bits, 16 unused bits, the Huffman
table, the lengths of the three layers (32 bits each) and the layers, each
starting at a multiple of 16 bytes from the first one. The three layers are
decoded in parallel, each into its own positions of `RawImage.Data`.

`X3f/TrueDecoder.cs` decodes a layer:

* The Huffman codes have at most 8 bits. A table with 256 entries gives, for the
  next 8 bits of the data, the number of difference bits (upper byte) and the
  length of the code (lower byte).
* The difference follows with the given number of bits (up to 32). When its
  highest bit is 0, it is negative, as in JPEG.
* The pixels of a layer form cells of 2 x 2 pixels, and each of the four
  positions of a cell has a prediction of its own: a value is predicted from the
  value two columns to the left, the first two values of a row from those of the
  row two rows above, and those of the first two rows from the start value.
* Bits are taken from a buffer of 64 bits.

A value outside 0 to 65535 or a layer that takes more or fewer bytes than its
stated length counts as damaged; the file then fails with "raw image missing".
Damage inside the compressed data is found by these checks and by codes that the
Huffman table does not contain.

## 5. Conversion of one file

`Conversion/FileConverter.cs` implements `IFileConverter`, the interface that
the run uses and a test can replace. Two methods lead to the same steps: one
with paths, for the product, and one with an `X3fContent` and a stream, for
tests with constructed data.

### 5.1 Steps

| Step (`ConversionStep`) | Type | Option |
|-------------------------|------|--------|
| 1 `ReadFile` | `X3fReader` | |
| 2 `BlackAndWhiteLevel` | `LevelStep`, `ActiveAreaStep`, `ColorValuesStep`, `ColorNoiseReductionStep.MeasureBlackDeviation` | `ColorModeMatrix` |
| 3 `DefectivePixels` | `DefectivePixelStep` | |
| 4 `ColorNoiseReduction` | `ColorNoiseReductionStep` | `ColorNoiseReduction`, `LuminanceNoiseReduction` |
| 5 `SaturatedPixels` | `SaturatedPixelStep` | |
| 6 `BorderCorrectionTables` | `BorderCorrectionStep`, `AdditionalBorderCorrectionStep` | `AdditionalBorderCorrection` |
| 7 `DarkToneDesaturation` | `DarkToneDesaturationStep` | `DarkToneDesaturation` |
| 8 `HighlightDesaturation` | `HighlightDesaturationStep` | `HighlightDesaturation` |
| 9 `ColorProfile` | `ColorProfileStep` | `BlueToneAdjustment` |
| 10 `PreviewImages` | `PreviewRenderer` | `BlueToneAdjustment` |
| 11 `WriteDng` | `DngWriter`, `SafeFileWriter` | |

Step 2 determines everything whose absence lets a file fail, before the image
is changed: the levels, the active area and the colour values. It also measures
the standard deviation of the light-shielded areas, which step 4 needs and
which step 3 would change (OP-135).

Step 4 returns the levels for all later steps. With the colour noise reduction
switched on they are four times as large, like the layer values.

A step that is switched off is passed over; its progress is reported all the
same.

### 5.2 Step context

Every step gets a `StepContext`, one per conversion:

* **Cancel.** The steps check the cancellation signal in their loops, once per
  row, strip or tile, and the conversion checks it between the steps. Parallel
  loops get it in their `ParallelOptions`, so that a cancel ends a loop with one
  `OperationCanceledException` instead of an `AggregateException`.
* **Notes.** A step that has to be omitted adds a note. A note is kept once.
* **Progress.** `FileConverter` reports the progress after each step as the
  number of steps done divided by 11. The steps count alike although their
  running times differ (section 12.3).

### 5.3 Parallel loops

The steps 4, 7, 8, 10 and 11 divide the image into rows, bands, tiles or strips
and work on them with `Parallel.For`; step 1 decodes the three layers in
parallel. Each iteration writes only its own part of the result, so that the
result does not depend on the number of threads. The steps 2, 3 and 5 work on
few pixels and use one thread.

### 5.4 Writing the file

`Conversion/SafeFileWriter.cs` creates missing directories, writes to
`<final name>.<32 hexadecimal digits>.tmp` in the target directory (a final name of more
than 218 characters is cut off in it, because Windows allows 255), brings the
file to the disk and moves it to its final name. `PartwiseFlushedStream` flushes it to
the disk after every 8 MB (`PartLength`) and checks the cancellation signal before each
part; it splits longer writes for that. Windows cannot interrupt a flush, so that a
cancel waits for one part at most and not for the whole file. `TargetFile` states that name and
what happens when a file exists there (SRS-JOB-010): it is replaced only when
`ReplacesExisting` is set. Otherwise the move itself fails, without a check before it
that would leave a gap; then the paths of `OtherPaths` are tried one after the other
(rule "rename"), or, without them, nothing is written and `Write` returns null (rule
"skip"). A directory with the name is a failure. The temporary file is deleted after a failure, after a cancel and when nothing is written. An `IOException`
or `UnauthorizedAccessException` becomes the cause `WriteFailed` with the
message of Windows.

## 6. Processing of the image data

The formulas and constants are given in section 3.2 and appendix B of the SRS.
This section describes the algorithms and the details that the SRS leaves open.

### 6.1 Areas of the camera data

The camera data give areas in coordinates of the sensor: left, top, right,
bottom, all inclusive. `KeepImageArea` converts them to positions in the stored
image: an area is cut to the kept part of the sensor, shifted, and scaled in
whole numbers by the ratio of the size of the stored image to that of the kept
part. The ratio is 1 in full resolution. An area outside the kept part gives no
rectangle. `ReadShieldedAreas` gives the areas in which the black level and its deviation
are measured.

### 6.2 Black level, white level and their deviation

`LevelStep` adds up the layer values of up to three light-shielded areas in
64-bit whole numbers and divides once. A pixel that lies in two areas counts
twice. `ColorNoiseReductionStep.MeasureBlackDeviation` uses the same areas in
the same order for the standard deviation.

`ImageDepth` is used from 1 to 16; another value counts as not present, and the
values of `RawSaturationLevel` have to lie between 1 and 65535.

### 6.3 Defective pixels

`DefectivePixelStep` first collects all listed pixels in an array of flags and a
list, each pixel once. The lists have different forms:

| Entry | Form |
|-------|------|
| `BadPixels` | One 32-bit number per pixel: column in the bits 8 to 19, row in the bits 20 to 31, in coordinates of the sensor; the first column and row of `KeepImageArea` are subtracted, without scaling |
| `BadPixelsF20`, `Jpeg_BadClusters` | Three numbers per pixel: row, column, unused; positions in the stored image |
| `HighlightPixelsInfo` | A grid: first column, first row, step of the columns, step of the rows |
| `BadPixelsChromaF23` | Groups: row, then pairs of column and an unused number, ended by 0 |

Positions outside the image are ignored. Numbers that the camera data hold as
signed are read as unsigned (`CameraDataNumber.AsUnsigned`).

The replacement follows SRS-PRC-004 and SRS-PRC-005 in passes. A pixel that is
replaced counts as good only from the next pass on, so the result does not
depend on the order of the lists. The mean is computed in whole numbers and
rounded half up: `(sum + count / 2) / count`.

### 6.4 Colour noise reduction

`ColorNoiseReductionStep` controls the sequence of appendix B;
`NonLocalMeansFilter` and `PlaneFilters` hold the filters, `FloatPlane` a plane
of 32-bit floating-point numbers with a border.

**Same numbers as the prototype.** With the luminance noise reduction switched
off, the step computes bit for bit what the
prototype computes; the file tests compare the layer values with the reference
DNGs (TC-F-03). Every change of the number format, of the order of a sum or of
a rounding changes single layer values and therefore breaks these tests. In
particular:

* The planes hold 32-bit numbers. The values are computed in 64 bits and
  rounded when they are stored; the way back (step 6 of appendix B) computes
  the three layers in 32 bits.
* The weights come from a table over the sum of the 27 differences, truncated to
  a whole number. Its length is `(int)(9 * 4.6 * h) + 2` with the larger of the
  two strengths; a weight below 0.001 is stored as 0.
* The difference of two neighbourhoods is the sum of three row sums. The
  prototype adds them in an order that depends on the row inside its strips of
  32 rows (`row % 32 % 3`); the filter keeps this order.
* The stored result is rounded half to even and limited to 0 to 65535.

**Edges.** For the non-local means the planes are continued mirrored without
repeating the edge pixel (column -1 holds column 1), with a border of 6 pixels
for the first and 11 pixels for the second pass. The median and the cubic
interpolation repeat the edge pixel instead.

**Filters.** The median of 3 x 3 pixels uses a sorting network. The enlargement
of the second pass is a cubic interpolation with the parameter -0.75, first in
the width, then in the height; its result is subtracted from the plane directly,
without a plane of its own in full size.

**Running time.** The first pass takes the largest part. What makes it faster
than the prototype, without changing a number:

* The image is divided into tiles of 32 rows and about 256 columns, whose sums
  fit into the cache of the processor.
* All loops use vector instructions. Processors with 256-bit vectors take a path
  that looks up the weights and adds in one loop; the others take a path with
  `Vector<T>`.
* A vector of pixels whose weights are all 0 is skipped.
* When both planes have the same strength, as in the first pass, the weights are
  looked up and added up once.

**Memory.** The first pass filters the planes in place: `FilterInPlace` works in
bands of 128 rows and writes the result of a band into the planes only when the
next band, the last one that reads the old values, is done. It therefore needs
two buffers of one band per plane instead of a second plane. The median does the
same with bands of 256 rows. In full resolution, with an active area of 4704 x
3136 pixels, at most about 200 MB are in use at the same time in addition to the
image; 234 MB are allocated in all.

**Luminance noise reduction.** Before step 6 of appendix B `WeightedBrightness`
replaces the plane of the brightness by `0.15 b + 0.30 m + 0.55 t + U/10 - V/60`,
with the white-balanced values `b`, `m`, `t` that are still in the image at that
point and the filtered planes `U` and `V` (SRS-PRC-025, SRS-PRC-026). It needs no
memory of its own. With the option off the calculation of version 0.1.0 runs
unchanged. The option has no effect without the colour noise reduction, because
the whole step is then passed over (SRS-PRC-027).

Outside the active area the layer values are only multiplied by 4. When the
colour noise reduction is off, the step changes neither image nor levels.

### 6.5 Saturated pixels

`SaturatedPixelStep` walks through the pairs of each list. A run that reaches
beyond the end of the image is cut there; a single number at the end of a list
is ignored.

### 6.6 Border correction tables

`BorderCorrectionStep` computes one table per layer.

**Calibration sets.** `IncludeBlocks` names the property lists of the sets, in
one of two forms:

| Form | Used when | Aperture | Lens position |
|------|-----------|----------|---------------|
| `SpatialGainsProps_<n>_INF`, `SpatialGainsProps_<n>_MOD` | the camera data hold the matrix `SpatialGain_Fstop` | value `n` of this matrix | that of the focus distance infinity (`INF`) or of the shortest focus distance (`MOD`) |
| `SpatialGainsProps_<aperture>_<lens position>` | otherwise | from the name | from the name |

**Selection.** The lens position of a focus distance `d` is
`1 / (1 / f - 1 / d)` with the focal length `f`, both in millimetres; without
`ObjectDistance` the distance is infinity. Each set and the shot are points with
the coordinates 1 / aperture and lens position. In each of the four quadrants
around the shot the nearest set is selected. Of two sets at the same distance
the one that `IncludeBlocks` names later is taken, because the list is searched
from its end, as in the prototype.

**Weights.** The weights are those of a bilinear interpolation between the
selected sets. When the neighbouring quadrant in one direction is empty, there
is nothing to interpolate in this direction: the share cannot be computed (not a
number) and counts as 1. When a set is missing at a corner only, the weights do not add up
to 1, and the tables would make the whole image brighter or darker. The border correction
is then not available (OP-192).

**Tables.** `GainsTableR`, `GainsTableG` and `GainsTableB` of a set name its
matrices; `MinGains...` and `Delta...` hold the numbers of SRS-PRC-011. When an
entry is missing, a table has fewer than 2 rows or columns, or the tables of a
layer differ in size, the border correction is not available.

`BorderCorrectionTable.Interpolate(relativeX, relativeY)` gives the correction
at a point of the stored image; 0 and 1 are its edges, on which the outer points
of the table lie. The centre of pixel `x` lies at `(x + 0.5) / W`. `AreaBorderCorrection`
gives the same values, bit for bit, for all pixels of an area: it computes the position
between the points once per column and once per row.

`AdditionalBorderCorrectionStep` returns new tables whose points are multiplied
by the factor of SRS-PRC-016.

### 6.7 Desaturation of dark tones and highlights

Both steps work on `v = (x - black) * gain / (white - black) * correction` and
the brightness `Y`, the sum of the three values weighted with the second row of
the matrix `M`. `DesaturationValues` holds the common factors. The result is
converted back with the same factors and rounded half to even.

`DarkToneDesaturationStep` needs three passes, each parallel over the rows:

1. The level of each block. The blocks start at the top left corner of the
   active area; those at the right and bottom edge may be smaller. The border
   correction is taken 2 pixels to the right of and below the corner of the
   block, also for a smaller one.
2. The share of each block, from the mean of the levels of up to 9 blocks.
3. The pixels. The centre of block `b` lies at pixel position `4 * b + 1.5`;
   beyond the first and the last centre the share stays constant.

Levels and shares are stored as 32-bit numbers. The result is limited to 0 to
65535.

`HighlightDesaturationStep` works in one pass. It divides the camera white 0.6
by the ISO scaling first and compares with this value; the result is limited to
0 to the white level of the layer.

## 7. Colour

`ColorValuesStep` reads the colour values of the shot (SRS-COL-001 to
SRS-COL-005, SRS-COL-014). Gains and factors have to be positive and finite, and the matrix
`M` has to be invertible; otherwise the values count as missing. The three gain
factors `SensorAdjustmentGainFact`, `TempGainFact` and `FNumberGainFact` count
as 1 when they are missing.

The camera stores its colour matrices for the colour space that was set for the
shot. `ColorValuesStep` therefore takes the entry `COLORSPACE` from the property
list: with the value `AdobeRGB` it computes `M` with the matrix from linear Adobe
RGB, otherwise with that from linear sRGB. Nothing else depends on the colour
space, because all later steps use only `M`: the colour profile, the two preview
images, which are always in sRGB, and the brightness weights of the desaturation
of dark tones and highlights. The matrix of the colour mode is the same in both
colour spaces and is multiplied in between. Version 0.1.0 treated every matrix as
one to sRGB, as the prototype does (OP-163, section 14 of the concept).

**Colour mode.** `ColorValuesStep.GetColorMode` returns the colour mode that the
entry `CM_DESC` of the property list names, when the camera data hold a matrix for
it, otherwise that of the file header (SRS-COL-018). The step takes the matrix of
this mode; a matrix that is missing or cannot be inverted counts as not
available, as does one with which a value of `ColorMatrix1` or `ForwardMatrix1` would
exceed 2147, the limit of a signed rational with the denominator 1,000,000. It computes `M` with and without this matrix, whatever the switch says.
`CameraToXyz` is the one of the switch, and every later step uses only it;
`OtherCameraToXyz` serves only the additional colour profiles. The note about a
missing matrix appears only while the switch is on.

`ColorProfileStep` computes the fields of the colour profile (SRS-COL-006 to
SRS-COL-011) from them. The constant matrices lie in `Matrix3`:

| Matrix | Values, row by row |
|--------|--------------------|
| Linear sRGB to XYZ (D65) | 0.4124, 0.3576, 0.1805; 0.2126, 0.7152, 0.0722; 0.0193, 0.1192, 0.9505 |
| Linear Adobe RGB (1998) to XYZ (D65) | 0.57667, 0.18556, 0.18823; 0.29734, 0.62736, 0.07529; 0.02703, 0.07069, 0.99134 |
| Bradford adaptation D65 to D50 | 1.0478112, 0.0228866, -0.0501270; 0.0295424, 0.9904844, -0.0170491; -0.0092345, 0.0150436, 0.7521316 |
| Linear ProPhoto RGB to XYZ (D50) | 0.79767, 0.13519, 0.03135; 0.28804, 0.71187, 0.00009; 0, 0, 0.82521 |
| XYZ to linear sRGB | 3.2406, -1.5372, -0.4986; -0.9689, 1.8758, 0.0415; 0.0557, -0.2040, 1.0570 |

`ToneCurve` holds the 50 points of appendix A of the SRS and the camera white
0.6. The DNG writer and the preview use the same points.

**Four colour profiles.** `ColorProfileStep` builds one `ProfileVariant` for each
combination of the two switches (SRS-COL-019 to SRS-COL-021), or two when there is
no matrix of the colour mode. The one that corresponds to the switches, for the blue
tones together with the colour mode of the shot, is the main profile. `ProfileVariant.Name` derives the name from the two properties. The names
must not change: Lightroom stores the name with an edited image and looks for it
when the file has been converted again.

**Blue tone adjustment.** `BlueToneAdjustment` holds the shifts of appendix C of
the SRS, one per 10 degrees of hue. The option is on in a fresh installation since
version 0.3.0 (OP-171). It acts only on shots in the colour mode Neutral, which the
table fits (`ActsOn`, SRS-COL-022, OP-183; section 20 of the concept). `FileConverter`
combines the option with the colour mode that `ColorValuesStep.GetColorMode` finds;
this one value decides whether the main profile has the table and whether the hues of
the preview images are shifted. A shot in another colour mode therefore gives the same
DNG as with the option off. The table
(`ProfileHueSatMapDims` 36 x 2 x 1, `ProfileHueSatMapData1`) holds hue by hue
and for each of the two saturations shift, 1, 1. `ShiftHue` applies the same
table to a pixel in linear ProPhoto RGB for the preview images: hue, saturation
and value of the HSV model, linear interpolation between two hues. Grey and hues
from 250 over 0 to 130 degrees stay as they are.

## 8. Preview images

`PreviewRenderer` renders each of the two images directly from the layer values:
sum of the pixels of a block, black level and range, border correction at the
centre of the block, gains and ISO scaling, limit, linear ProPhoto RGB, blue tone
adjustment, camera white, tone curve, linear sRGB, 8 bits.
In full resolution the active area of 4704 x 3136 pixels gives a small image of
247 x 165 pixels (factor 19) and a JPEG image of 1176 x 784 pixels (factor 4).

`PreviewToneCurve.Apply` applies the tone curve so that the hue stays
(SRS-PRV-016, OP-167): the largest and the smallest of the three values go through
the curve, the middle one keeps its relative place between them. Adobe's programs
treat `ProfileToneCurve` in the same way, so the preview resembles their rendering.
Up to version 0.3.0 the curve was applied to each of red, green and blue in linear
sRGB, as in the prototype; saturated colours changed their hue.

All pixels take the way through linear ProPhoto RGB, with and without the blue tone
adjustment (SRS-PRV-015), because the tone curve works there. A pixel whose hue has
no shift therefore has the same value in both cases. Values below 0 in linear
ProPhoto RGB become 0.

## 9. Writing the DNG file

### 9.1 Lossless JPEG encoder

`Jpeg/LosslessJpegEncoder.cs` compresses the raw image in strips of 64 rows; the
last one may be lower. The strips are independent of each other and are encoded
in parallel. For each strip:

* The first pass counts the categories of the differences, the second writes the
  codes. Each strip and each layer has a Huffman table of its own.
* Predictor 1: the value to the left; the first value of a row is predicted from
  the value above it, that of the first row from 2^15.
* The differences are computed modulo 2^16. The category 16 (difference 32768)
  has no additional bits.

`Jpeg/HuffmanTable.cs` builds the tables after annex K.2 of ITU-T T.81: codes of
at most 16 bits, with the code of only 1 bits kept free.
`Jpeg/JpegStreamWriter.cs` writes the bits and adds a zero byte after each byte
`0xFF`.

### 9.2 Baseline JPEG encoder

`Jpeg/BaselineJpegEncoder.cs` encodes the JPEG preview image: JFIF header, YCbCr
without subsampling, cosine transform in 64-bit floating-point numbers, Huffman
tables built for the image. At the right and bottom edge incomplete blocks are
filled by repeating the last column and row.

### 9.3 Layout of the file

`DngWriter` computes the whole layout in memory with `TiffLayout` and then
writes the file from its first byte to its last. `TiffLayout` gives each block
an even position when it is added. A directory can therefore refer only to
blocks added before it, which determines the order:

1. header (8 bytes) with the position of the first image directory,
2. pixels of the small preview image,
3. JPEG preview image,
4. strips of the raw image,
5. EXIF directory,
6. directory of the raw image, with the gain maps,
7. directory of the JPEG preview image,
8. blocks of the additional colour profiles,
9. first image directory.

Before each directory stand its values that are longer than 4 bytes. The entries
are sorted by their tags; a tag that occurs twice is a programming error and
raises an exception. A file larger than 4 GB is refused.

**Additional colour profiles.** `ExtraCameraProfiles` in the first image directory
holds the positions of the blocks (SRS-COL-019). A block is built like a small TIFF
file with one directory, but with the identifier 0x4352 in place of 42, and all
positions in it count from its own beginning. `TiffLayout.ToProfileBlock` therefore
uses a `TiffLayout` of its own for each block. `DngWriter.ProfileFields` gives the
fields of a profile, for the main one and the additional ones alike.
`AsShotNeutral`, `CameraCalibration1` and `BaselineExposure` belong to the shot and
stand only in the first image directory. The three blocks make a file about 4 KB larger.

`DngTag` holds the numbers of the tags, `TiffEntry` creates the entries of each
type.

### 9.4 Number formats of the fields

| Field | Type | Denominator |
|-------|------|-------------|
| `BlackLevel` | RATIONAL | 10,000 |
| `WhiteLevel` | LONG | |
| `AsShotNeutral` | RATIONAL | 1,000,000 |
| `ColorMatrix1`, `ForwardMatrix1`, `CameraCalibration1`, `BaselineExposure` | SRATIONAL | 1,000,000 |
| `ProfileToneCurve` | FLOAT | |
| `ProfileHueSatMapDims` | LONG | |
| `ProfileHueSatMapData1` | FLOAT | |
| `ExposureTime` from `SH_DESC` | RATIONAL | that of the fraction, for example 160 for "1/160"; 10 for a number of seconds |
| `ExposureTime` from `SHUTTER` | RATIONAL | 1,000,000 |
| `FNumber`, `FocalLength`, `LensSpecification`, `LensInfo` | RATIONAL | 10 |
| `ExposureBiasValue` | SRATIONAL | 1,000,000 |

`DngShotData` builds the fields of the shot data. Values are trimmed and read
independently of the language of Windows; a value that cannot be read or does
not fit is left out. The unknown aperture of a zoom lens is written as 0/0.
Without camera maker or model in the property list, `Make` is "SIGMA" and
`Model` "SIGMA (unknown model)".

### 9.5 Gain maps

`GainMapOpcodeList` writes the border correction tables as three opcodes of the
type 9 (`GainMap`, version 1.3.0.0) into `OpcodeList2`, one per layer. The
numbers of an opcode list are big-endian, in contrast to the rest of the file.

A map refers to the active area, a table to the whole stored image. The spacing
of the points is therefore `H / AH / (rows - 1)` vertically and
`W / AW / (columns - 1)` horizontally, and the origin is `-top / AH` and
`-left / AW`, with `top` and `left` of the active area. The factors are 32-bit
floating-point numbers.

## 10. Results, causes and notes

`FileConverter` turns every end of a conversion into a `ConversionResult`:

| End | Result |
|-----|--------|
| normal | `Converted` with the notes |
| `OperationCanceledException` after a cancel | `Cancelled` |
| `ConversionException` | `Failed` with its cause and message |
| any other exception | `Failed` with `UnexpectedError` and the message |

`Skipped` carries the path of the existing target file (`ExistingFile`). It comes
from the run, or from the conversion when the file appeared only by the time the DNG
was complete. `Converted` carries the path of the DNG file that was written
(`WrittenFile`), also when the rule "rename" gave it another name. The causes (`CauseCode`):

| Cause | Raised by |
|-------|-----------|
| `NotAnX3fFile`, `FileHeaderMissing` | file header, directory |
| `CameraNotSupported` | format version, type of the camera data, format of the raw image |
| `CameraDataMissing` | camera data |
| `RawImageMissing` | search for the raw image, decoder |
| `BlackLevelAreasMissing`, `WhiteLevelMissing` | `LevelStep` |
| `ActiveAreaMissing` | `ActiveAreaStep`, `KeepImageArea` |
| `WhiteBalanceGainsMissing`, `OvercastGainsMissing`, `ColorMatrixMissing` | `ColorValuesStep` |
| `SourceFileNotReadable` | opening and reading of the X3F file |
| `WriteFailed` | `SafeFileWriter` |
| `UnexpectedError` | every other exception |

The notes (`NoteCode`) are `BorderCorrectionNotAvailable`,
`AdditionalBorderCorrectionNotAvailable`, `ColorModeMatrixNotAvailable` and
`IsoValuesNotAvailable`.

The messages of the library are in English and meant for the developer. The
application shows them only for `WriteFailed`, `SourceFileNotReadable` and
`UnexpectedError`; for all other causes it shows its own text alone.

## 11. Run

### 11.1 File list

`FileList` holds entries `FileListEntry(SourcePath, AddedDirectory)`;
`AddedDirectory` is null for a file that was added individually. A path is
taken once, without regard to upper and lower case. A directory is searched when
it is added; its files are sorted by their path. Hidden files and directories,
those of the system and subdirectories without access are passed over; junctions and
symbolic links to directories are not followed, directories of a cloud storage are. When the
added directory itself cannot be read, the exception reaches the caller. The
list is used by one thread only. `FindFiles` searches a directory without touching
the list, so that the application can call it on another thread ("Access
to drives" in the chapter on the application), and ends when its token is cancelled.

### 11.2 Plan

`RunPlan.Create` fixes the target path of every file before the first conversion
starts, in the order of the file list. The target paths planned so far count as
existing files. A `PlannedFile` states the target path, whether the file is
skipped, and, with the rule "overwrite", the index of the earlier file with the
same target (`PrecedingFile`). The check whether a file exists is a parameter,
so that a test needs no files. `GetTarget` gives the conversion the `TargetFile`
of a planned file, with which the rule stays in force until the DNG file gets its name
(section 5.4).

### 11.3 Execution

`ConversionRun.ExecuteAsync` takes the files in the order of the plan with
`Parallel.ForEachAsync` and the given number of conversions at the same time.

* A file with a `PrecedingFile` waits until that one has its result. Because the
  files are taken in order, it never waits for a file that has not been started.
* After a cancel the remaining files get the result "cancelled"; the loop itself
  is not cancelled, so that every file gets exactly one result.
* The events `FileStarted` (with the index of the file in the plan), `FileCompleted` and
  `ProgressChanged` are raised under a lock, one
  at a time, on the threads of the run. The reported progress only grows. An exception of
  a handler ends the run.
* An exception that leaves a conversion in spite of section 10 becomes "failed"
  with `UnexpectedError`.

## 12. Memory demand and running time

### 12.1 Measured memory demand of one conversion

Measured in WP-5.5 with `tools/MerrillConverter.CommandLineConverter`, one
conversion per process, release build, options of a fresh installation of version
0.1.0, full resolution. Computer: Intel Core i5-7500T, 4 logical processors, 31.8 GiB of
memory, .NET 10.0.15, no other load.

| Files | Peak working set | Peak private bytes |
|-------|------------------|--------------------|
| 7 files of the acceptance test set | 513 to 546 MiB | 502 to 538 MiB |
| Private shots | 493 to 545 MiB | - |

**The largest measured memory demand of one conversion is 546 MiB.** The largest
parts:

| Part | Size | In use |
|------|------|--------|
| Compressed raw image, as read from the file | less than the file, which has 45 to 61 MB | step 1 |
| Layer values (`RawImage.Data`) | 97 MB | all steps |
| Planes and buffers of the colour noise reduction | at most about 200 MB, 234 MB allocated in all | step 4 |
| Compressed strips of the raw image | nearly the size of the DNG file | step 11 |

These parts are not all in use at the same time. The .NET runtime frees large
arrays only later, which explains why the peak lies above the largest sum in use
at one moment.

### 12.2 Number of conversions at the same time

`ConversionConcurrency.Compute` gives

`max(1, min(logical processors, free physical memory / 768 MiB))`.

The application reads both values at the start of each run
(`SystemInformation`). When Windows does not state the free memory, it counts as
0, and one conversion runs at a time.

The 768 MiB (`MainViewModel.MemoryDemandPerConversion`) are the measured demand
with a margin of about 40 %. The margin is needed because the runtime frees the
arrays of finished conversions late. Runs with the 7 files of the acceptance
test set in one process, on the same computer:

| Conversions at the same time | Peak private bytes | Peak per conversion | Running time |
|------------------------------|--------------------|---------------------|--------------|
| 1 | 1300 MiB | 1300 MiB | 21.9 s |
| 2 | 1386 MiB | 693 MiB | 19.7 s |
| 3 | 2509 MiB | 836 MiB | 19.1 s |
| 4 | 2288 MiB | 572 MiB | 19.5 s |

With 1 and 3 conversions the peak lies above 768 MiB per conversion. This was
measured with most of the 32 GiB free, when the runtime has little reason to
free memory; no measurement with little free memory is recorded.

More conversions at the same time shorten a run only a little, because each
conversion already uses all processors in its longest steps.

A change of the step order, of the planes of the colour noise reduction or of
the layout of the raw image can change the demand. It then has to be measured
again and the constant adapted.

### 12.3 Running time

On the same computer (WP-4.4), each of the 7 files of the acceptance test set in
a process of its own, options of a fresh installation:

| | Merrill Converter | Prototype |
|---|---|---|
| Colour noise reduction | 2.64 to 2.80 s | 6.76 to 7.22 s |
| Whole conversion | 4.2 to 4.6 s | 8.5 to 9.2 s |

Inside a run a conversion takes about 2.9 s from the second file on.

These values are those of version 0.1.0. For version 0.2.0 the 7 files were
converted twice with and twice without the luminance noise reduction, each in a
process of its own, on 2026-12-30:

| | With the luminance noise reduction | Without |
|---|---|---|
| Colour noise reduction | 2.76 to 3.47 s, on average 3.1 s | 2.92 to 3.38 s, on average 3.1 s |
| Whole conversion | 4.63 to 5.25 s | 4.70 to 5.22 s |
| Peak working set | 511 to 544 MiB | 512 to 544 MiB |

The option costs about 0.05 s, less than the scatter between two conversions, and
no memory. The computer was slower on
that day than at the first measurement; the two are not comparable.

## 13. Application

### 13.1 Start

`App.OnStartup` calls `StartupSplash.Show` with a function that prepares the
main window. `SplashSequence` holds the order: show the splash screen and wait
until it is drawn; start the clock of 2 seconds; read the settings, set the
language, create view model and main window; wait for the clock; show the main
window; close the splash screen. The clock (`ISplashClock`) and the window
(`ISplashView`) are interfaces, so that the test does not have to wait.

`SplashWindow` computes its position itself, because
`WindowStartupLocation.CenterScreen` would centre it on the monitor under the
mouse pointer. It refuses to close until the sequence closes it, so that Alt+F4
has no effect. The image is the unchanged file of Higgsfield, which WPF scales
when it decodes it (OP-147).

`App.OnStartup` is also the only place where the parts are put together; there
is no dependency injection container.

### 13.2 View model

`MainViewModel` holds the whole state of the main window. It gets everything
that touches Windows through its constructor:

| Parameter | Implementation in the product |
|-----------|-------------------------------|
| `ISettingsStore` | `SettingsStore` |
| `IDialogService` | `DialogService`: file and directory dialog; question and message with `MessageWindow` |
| `IShotDataReader` | `ShotDataReader`: `X3fReader.ReadShotData`; every exception means "cannot be read" |
| `IPictureReader` | `PictureReader`: preview with `X3fReader.ReadCameraImage` and `PreviewDecoder`, histogram with `HistogramCalculator`; every exception except a cancellation means "cannot be read" |
| `ISystemInformation` | `SystemInformation`: number of processors, free memory from `GlobalMemoryStatusEx` |
| `IHelpService` | `HelpService`: opens `help\<language>\index.html` beside the program file |
| `IExplorerService` | `ExplorerService`: marks a file with the shell function `SHOpenFolderAndSelectItems`, because the command line of `explorer.exe` splits a path at a comma; opens a directory with the shell |
| `IFileConverter` | `FileConverter` |
| `Action<Action>` | `Dispatcher.BeginInvoke` of the main window |

What a test seldom replaces is a property with the real function as its default:
`FileExists`, `DirectoryExists`, `Clock` (the time for the estimate of the remaining time) and `PreventSleep` (`SleepPrevention`, which calls
`SetThreadExecutionState`).

`ObservableObject` (change notification) and `RelayCommand` are the only helper
classes for the data binding.

**Threads.** The view model works on the thread of the user interface. The run
raises its events on other threads; the view model passes them on with the
dispatcher, in their order. The end of the run takes the same way and therefore
comes after the last result.

**Shot data, preview and histogram.** `ShowFile` starts three tasks for the first
selected file, one for each of them, so that none waits for another. All
three wait 150 ms first
(`PictureDelay`), so that going quickly through the list does not start to read
every file on the way. A new selection cancels their token, which is also checked
after each MB of the raw image that is read from the file. The result comes back through
the dispatcher and is shown only if the token is not cancelled; both happen on
the thread of the user interface, so that no late result of another file can
appear. When only more files join the selection, nothing is read again; while
files are removed, the selections that the list reports in between are ignored.

`PreviewDecoder` lets the JPEG decoder of Windows reduce the camera image to a
quarter (1176 x 784 pixels), turns it by the rotation of the file header and
converts Adobe RGB to sRGB with a table for each of the two curves. The image is
frozen, so that the window can use it.

**Large preview.** `LargePreviewViewModel` holds the state of `PreviewWindow` and
follows the file that the main window shows (`ShownFile`). It reads the camera
image with all its 4704 x 3136 pixels, about 44 MB, in the background; until then
the small preview stands in its place. The arrow keys call `SelectFile` of
`MainViewModel`, which tells the main window to mark the row. `PreviewWindow`
limits the image to its own pixels on the screen (SRS-UI-037). In the actual size the image gets
exactly these pixels and lies in a `ScrollViewer`, which the mouse and Ctrl with the arrow keys move
(SRS-UI-056); without Ctrl the arrow keys still go through the list. The main window owns
the window, keeps at most one and restores it when it is minimised; closing it ends
the reading. Then the keyboard focus of the file list moves to the selected row.

`HistogramCalculator` reads the file and executes the steps for levels, active
area, colour values (without the matrix of the colour mode) and saturated pixels
of the conversion; then it counts the four values of each pixel of the active
area in parallel rows (section 3.14 of the SRS).

**Run.** `StartAsync` takes all files, `StartSelectedAsync` the selected ones and
`RetryAsync` those that failed or were cancelled, always in the order of the file
list. The common part, `RunAsync`, clears the results of these files, creates the plan, computes the number
of conversions, locks file list and options and starts the run. `EndRun` enters
the results of the run, counts them and unlocks the window. Should the run itself fail,
every file without a result gets "failed", so that the window never stays
locked. From the start to `EndRun` Windows is kept from going to sleep on its own
(SRS-JOB-024); both calls come from the thread of the user interface, to which Windows
binds this state. `RunEnded` tells the window that it may draw the attention of the user
(SRS-UI-050); it is not raised when the window closes.

**Progress.** `ProgressText` counts the files with a result. `RemainingTime` estimates the rest:
the time since the start, times the open share, divided by the finished share of the files that are
not skipped. It gives no value before the first conversion has ended, because the steps of a
conversion take different times, and a new one at most once per second, rounded (SRS-UI-051). The
taskbar is bound to the same progress with `TaskbarItemInfo`; `TaskbarAttention` lets the button
flash with `FlashWindowEx`, unless a window of the application is active.

**Result of a file.** `FileItemViewModel` forms the texts. `ResultText` is the
complete result and the tooltip of the column. The list shows `ResultSummary` in one
line, for a skipped file with the last two names of the directory of the existing target
file. `State` (`FileState`) chooses the symbol before it: the run sets "waiting" for all
its files, `FileStarted` "converting" and the result the last state (SRS-UI-045).
`AccessibleName` is the row as a screen reader reads it. `DngFile` is the written or the existing DNG file,
which `ShowDngFileCommand` marks in the Explorer. If it no longer exists, its
directory opens; if that is missing as well, a message names it (SRS-UI-035).

**Access to drives.** An access to a network drive that does not answer waits about
20 seconds. The view model therefore looks at no file and no directory on the thread
of the user interface (SRS-UI-041). `BackgroundReading.RunAsync` gives the work a
thread outside the thread pool, so that several such waits do not take the threads
that a run needs.

* *Adding files:* `StartAdding` searches the directories with `FileList.FindFiles`
  and passes what it finds to the list path by path. The list itself is changed only
  on the thread of the user interface. While `IsAddingFiles` is set, no run can start
  (SRS-UI-042). Files that are added at the same time by several actions appear in the
  order in which they are found. `StopAdding` cancels the token of all pending
  additions; what arrives later is dropped. `CancelCommand` calls it and keeps the list,
  `ClearList` calls it and empties the list. A dragged path that is no directory, has no
  extension `.x3f` and is not found as a file gives a message (SRS-UI-043). The failures of
  one action are collected and shown in one message at its end (SRS-UI-023).
* *Removing files:* `FileCollection.RemoveAll` takes any number of files out of the list
  with one notification, because the list view goes through its selection at each.
* *Start of a run:* `RunPlan.Create` runs on a thread of its own as well. A run that is
  cancelled meanwhile does not wait for it; every file is "cancelled" then.

**Opening the Explorer.** `OpenExplorer` checks the paths and calls
`IExplorerService` on a thread of its own (SRS-UI-041). The thread has a
single-threaded apartment, which the functions of the shell need, and is a
background thread, so that the application can end meanwhile. `IsWaiting`
changes the mouse pointer while the Explorer is being opened or files are being added; a path that is being opened is not opened a second time.

**Closing.** During a run `RequestClose` asks the user, cancels the run and
refuses to close, unless the run has ended while the question was open; after the end of the run the view model raises
`CloseRequested`, and the window closes. When the Windows session ends,
`App.OnSessionEnding` calls `EndSession`, which cancels the run and waits up to 3 seconds
for it on the thread of the user interface; the run needs that thread only to show its
results. WPF then closes the window, and `RequestClose` no longer asks (SRS-UI-044).

**Messages** are shown through the dispatcher after the current action has
returned, so that, for example, the Explorer does not wait for the message after
files have been dropped.

`MainWindow.xaml.cs` contains only what cannot be bound: dropping files, the
selection of the list, the closing of the window, the opening of the large
preview, the frame while files are dragged over the window, the widths of the columns (SRS-UI-048),
the opaque colour of the secondary text for the light and the dark mode (SRS-UI-055)
and the arrangement for a narrow window (`IsNarrow`, less than 650 for the area of the file
list): some commands show only their symbol, and the shot data stand in one line below preview
and histogram instead of between them. The area of the run always has the height of its two
lines, so that nothing moves when they change (SRS-UI-054). `HistogramView` draws the histogram.

**Options.** `ResetOptionsCommand` replaces all options by those of a new `AppSettings` and keeps
target directory and language (SRS-UI-053).

**Messages and questions.** `MessageWindow` shows a text with one or two buttons over the main
window (SRS-UI-052). The button that leaves everything as it is is the default button and the one
for Esc. Ctrl+C copies the text, as in the message box of Windows.

### 13.3 Settings

`SettingsStore` reads and writes `%AppData%\Merrill Converter\settings.json`:

| Entry | Values | Fresh installation |
|-------|--------|--------------------|
| `targetDirectory` | path or `null` | `null` |
| `existingTargetFile` | `Skip`, `Overwrite`, `Rename` | `Skip` |
| `includeSubdirectories` | `true`, `false` | `false` |
| `colorNoiseReduction` | `true`, `false` | `true` |
| `luminanceNoiseReduction` | `true`, `false` | `true` |
| `darkToneDesaturation` | `true`, `false` | `true` |
| `highlightDesaturation` | `true`, `false` | `false` |
| `additionalBorderCorrection` | `true`, `false` | `true` |
| `colorModeMatrix` | `true`, `false` | `false` |
| `blueToneAdjustment` | `true`, `false` | `true` |
| `language` | `de`, `en` or `null` | `null` |
| `window` | `left`, `top`, `width`, `height` in pixels of the screen, `maximized` | missing |

Each entry is read on its own; one that is missing or has another value gets the
value of a fresh installation. A file of version 0.1.0 therefore gives the two
options added in version 0.2.0 their values of a fresh installation. A value that version 0.2.0 has stored
stays, also the blue tone adjustment as "off", which was its value of a fresh
installation then (OP-173). At every change `Save` reads the file again, applies only this
change and writes the result, so that a change of a second window stays (SRS-SET-004). When
the file cannot be read, the settings of the window take its place. The file is written
under a temporary name, brought to the disk and moved over the old one. A failure to
write is reported once per cause; the change stays in effect and is stored with the next one.

The entry `window` is written when the main window closes, without a message when this fails, and
read only as a whole: without one of its values, or with a size that is not above 0, the window opens
as in a fresh installation. `WindowPlacer` takes and sets it with `GetWindowPlacement` and
`SetWindowPlacement`, which know the normal size of a maximised window and bring a window whose
monitor is missing to one that is there (SRS-SET-008).

### 13.4 Texts

The texts lie in `Resources/Texts.resx` (English, neutral language) and
`Resources/Texts.de.resx` (German, satellite assembly). XAML uses the markup
extension `{r:Text <key>}`, the code `Texts.Get`. `{r:AccessText <key>}` underlines the letter
that `AccessKey_<key>` gives for each language, and `{r:ShortcutText}` adds the key to a tooltip
(SRS-UI-049). WPF also takes a letter without Alt for an access key when no control has handled
it; `MainWindow.OnTextInput` keeps such letters from the commands. A text that a narrow window
leaves out has the width 0 and is not collapsed, because WPF ignores the letter of a collapsed
one. `MainWindow.OnPreviewKeyDown` drops the repetitions of a held Esc, which otherwise would
cancel a run after closing the large preview. The keys of the codes of the
library are formed from their names: `Result_<status>`, `Cause_<cause>`,
`Note_<note>`. A new code therefore needs a text in both files; a missing key
raises an exception, and a test checks that every key exists in both languages.

### 13.5 Appearance

`App.xaml` merges `Themes/Fluent.xaml` of `PresentationFramework.Fluent`, which
follows the light or dark mode of Windows. `app.manifest` declares per-monitor
v2 DPI awareness and the rights of the calling user (`asInvoker`).

**File list.** The style `FileListRow` sets the height of a row to 24
without a gap; the Fluent theme has 40 and a gap of 2 (OP-161, OP-197).

**Histogram.** `HistogramView` tells the light from the dark mode by the
brightness of the text colour and takes the colours of the curves accordingly.

**Place of the windows.** `WindowFitter` keeps the main window and the window with
the large preview inside the work area of their monitor (OP-154). It works when the window has its handle but
is not yet visible, and after the messages of Windows for a changed scaling,
resolution or work area:

* The smallest size of the window (main window: 760 x 620) is reduced to the work area where
  the work area is smaller. At 200 % a screen of 1920 x 1200 pixels has only
  about 960 x 552 device-independent pixels.
* `Fit` limits the size to the work area and moves the window only as far as
  necessary. A window that fits is not touched.
* While the user moves the window or changes its size, its place is left alone,
  also when it comes to a monitor with another scaling. A maximised or minimised
  window is fitted when it gets its normal size back.

The class computes in pixels of the screen, because device-independent pixels
differ between monitors. In a small window the options scroll and the file list
is lower.

## 14. Details taken over from the prototype

Section 6.2 of the SRS lists the details of the prototype that are
requirements. The following details of the calculation are in addition those of
the prototype; the reference DNGs, with which the file tests compare the
results, contain them.

| Detail | Section | Source file |
|--------|---------|-------------|
| Areas are scaled in whole numbers; a pixel in two light-shielded areas counts twice | 6.1, 6.2 | `Processing/KeepImageArea.cs`, `Processing/LevelStep.cs` |
| The standard deviation is measured before the defective pixels are replaced (OP-135) | 5.1 | `Processing/ColorNoiseReductionStep.cs` |
| Forms of the lists of defective pixels; mean rounded half up | 6.3 | `Processing/DefectivePixelStep.cs` |
| Planes with 32-bit numbers; way back in 32 bits; rounding half to even | 6.4 | `Processing/ColorNoiseReductionStep.cs` |
| Table of the weights, its length and the limit 0.001 | 6.4 | `Processing/NonLocalMeansFilter.cs` |
| Order of the three row sums, dependent on the row | 6.4 | `Processing/NonLocalMeansFilter.cs` |
| Mirrored border for the non-local means, repeated edge pixels for median and cubic interpolation, parameter -0.75 | 6.4 | `Processing/FloatPlane.cs`, `Processing/PlaneFilters.cs` |
| Selection of the calibration sets by quadrants, order of the search, weights, share 1 when it cannot be computed | 6.6 | `Processing/BorderCorrectionStep.cs` |
| Focus distance infinity when `ObjectDistance` is missing | 6.6 | `Processing/BorderCorrectionStep.cs` |
| Position of the blocks, of the border correction and of the block centres; levels and shares as 32-bit numbers | 6.7 | `Processing/DarkToneDesaturationStep.cs` |
| Constant matrices with the given number of digits | 7 | `Colour/Matrix3.cs` |
| Denominators of the rational numbers; "SIGMA" as the maker when it is missing | 9.4 | `Dng/DngWriter.cs`, `Dng/DngShotData.cs` |
| Spacing and origin of the gain maps | 9.5 | `Dng/GainMapOpcodeList.cs` |

Differences from the prototype that do not change the layer values: the colour
noise reduction works in tiles with more vector instructions, and a conversion
can be cancelled. The reference DNGs are written without compression; the file
tests compare the layer values, not the files.

## 15. Installer

`installer/MerrillConverter.Installer.wixproj` publishes the application
self-contained for `win-x64` into an emptied folder and packs it with the licence
files into `artifacts/installer/MerrillConverter-<version>-x64.msi`. The debug
symbols are left out.

`Package.wxs` describes the package, `InstallerUI.wxs` the sequence of the
dialogs: welcome, licence terms, scope, directory, features. Points that are
easily broken:

* **Licence page.** It shows the notice on warranty and liability (SRS-GEN-020) and the
  terms of the Microsoft files (SRS-INS-015). `New-LicenceText.ps1` writes its text at
  every build from `DISCLAIMER.txt` and section 5 of `THIRD-PARTY-NOTICES.txt`; the
  build fails when it does not find the notice or the section. The
  script replaces the headings of the section, and the references to them, by
  headings that count from part 1 to part 5 (OP-179, OP-189); the build also fails when one of
  them is no longer found. The numbers inside the licences of Microsoft stay.
  A silent installation does not show the page.
* **Upgrade code.** It identifies the product across all versions and must never
  change.
* **Directories of the scopes.** They are computed from `LocalAppDataFolder` and
  the environment variable `ProgramW6432`, because Windows Installer redirects
  `ProgramFiles64Folder` while the package is in the mode for the current user.
* **Search for an installed version.** `FindRelatedProducts` runs after the
  dialogs, so that it searches in the chosen scope. The check ICE27 reports this
  order and is suppressed on purpose, as is ICE57, which does not apply to a
  package for both scopes.
* **Remembered directory.** The installation directory is written to
  `Software\Merrill Converter` in the registry of the scope and read back by an
  update (OP-131). A directory on the command line takes precedence.
* **Desktop icon.** It is a feature of level 2 and therefore offered but not
  selected.

## 16. Build pipeline and tools

`.gitlab-ci.yml` has four jobs on a Windows runner: `test` builds the solution
in Release and runs the tests except the file tests, `file-tests` runs the file tests,
`installer` builds the MSI package, `release` runs for a tag `v<version>` only and
publishes the package with `tools/Publish-Release.ps1`.

The pipeline belongs to the private repository, in which the application is developed.
The public repository on GitHub gets one commit for each release that is published
there, and between the releases commits that change only documents. `tools/Export-PublicRelease.ps1` makes it from a commit or tag: it leaves out
`Planning/`, the pipeline and the two scripts for publishing, searches the other files for
private data and checks that they are complete and unchanged (OP-201).

The file tests are the tests in the namespaces `Files` of the two test projects;
the two jobs select them, or leave them out, by this name. They take
about 11 minutes on the runner; in Debug they took more than an hour. Therefore
`file-tests` runs by itself only on `master` and for a tag, where `installer` waits for
it. On any other branch it is started by hand and the pipeline does not wait for it. Its time limit is 3 hours (OP-182).

| Tool | Purpose |
|------|---------|
| `tools/acceptance-test-set.json` | List of the files of the acceptance test set in `TestData/`, with origin and checksums; read by the tests |
| `tools/New-ReferenceDngs.ps1` | Writes the reference DNGs with the prototype |
| `tools/Test-Installer.ps1` | Tests the MSI package on the development computer, for the current user |
| `tools/Publish-Release.ps1` | Creates the release in GitLab; only in the private repository |
| `tools/Export-PublicRelease.ps1` | Prepares a release for the public repository on GitHub, without uploading it; only in the private repository |

## 17. From the requirements to the design

| SRS | Section | Main source files |
|-----|---------|-------------------|
| 3.1 Reading the X3F file | 4, 10 | `X3f/X3fReader.cs`, `X3f/CameraDataSection.cs`, `X3f/RawImageDecoder.cs`, `X3f/TrueDecoder.cs` |
| 3.2 Processing of the image data, appendix B | 5, 6 | `Processing/` |
| 3.3 Colour profile, appendices A and C | 7 | `Colour/` |
| 3.4 DNG file | 9 | `Dng/DngWriter.cs`, `Jpeg/LosslessJpegEncoder.cs`, `Dng/GainMapOpcodeList.cs` |
| 3.5 Preview images | 8, 9.2 | `Preview/`, `Jpeg/BaselineJpegEncoder.cs` |
| 3.6 Shot data | 9.4 | `Dng/DngShotData.cs` |
| 3.7 Run | 5.4, 11, 12 | `Batch/`, `Conversion/SafeFileWriter.cs` |
| 3.8 User interface | 13 | `MainWindow.xaml`, `PreviewWindow.xaml`, `ViewModel/MainViewModel.cs`, `ViewModel/LargePreviewViewModel.cs`, `Services/PictureReader.cs`, `Services/ExplorerService.cs` |
| 3.9 Settings | 13.3 | `Services/SettingsStore.cs` |
| 3.10 Help | 13.2 | `Services/HelpService.cs`, `help/` |
| 3.11 Installer | 15 | `installer/Package.wxs`, `installer/InstallerUI.wxs` |
| 3.12 Platform, licence and constraints | 2 | `Directory.Build.props` |
| 3.13 Logo, icon and splash screen | 13.1 | `Splash/`, `assets/` |
| 3.14 Histogram | 13.2 | `Histogram/HistogramCalculator.cs`, `HistogramView.cs` |

SRS-JOB-014 demands that the memory demand of one conversion is recorded in this
document: section 12.1.
