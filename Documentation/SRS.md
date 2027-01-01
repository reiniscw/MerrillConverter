# Merrill Converter - Software Requirements Specification (SRS)

| | |
|---|---|
| Status | Released (OP-119), reviewed against URS, concept and prototype; the changes for version 0.2.0 (OP-156 to OP-163, OP-165, OP-166) are released with the order of the project owner of 2026-12-30 to implement them (OP-168); the changes for version 0.3.0 (OP-171, OP-173, OP-174) and for version 0.4.0 (OP-164, OP-167, OP-175, OP-178, OP-179) are released with the orders of the project owner of 2026-12-30 to implement them; OP-181 is implemented with the order of 2026-12-31; OP-183 is released with the order of 2026-12-31 to implement it; so is OP-187 |
| Date | 2026-12-21 |
| Basis | `Documentation/URS.md` and `Planning/Concept.md`, as of 2027-01-01 (decisions up to OP-197) |

## 1. Introduction

### 1.1 Purpose of this document

This document states what the software of the Merrill Converter shall do, in
the detail that design, implementation and test need. Every requirement refers
back to the requirements of the User Requirements Specification (URS) it
fulfils.

It does not describe the structure of the software; that is the subject of the
architecture documentation. Where a value in this document comes from a
measurement, the measurement is described in section 11.3 of the concept, for
the values added in version 0.2.0 in sections 12, 14 and 15.

### 1.2 Terms

The terms of the URS (section 1.3) apply. In addition:

| Term | Meaning |
|------|---------|
| Layer | One of the three measured values of a pixel. In the X3F file the first is the value of the bottom layer of the sensor (strongest in red), the second that of the middle layer (green), the third that of the top layer (blue) |
| Stored image | The whole image as stored in the X3F file, including border areas that are not part of the picture (4928 x 3264 pixels in full resolution) |
| Active area | The part of the stored image that is the picture (4704 x 3136 pixels in full resolution) |
| File header | The fixed part at the start of the X3F file. It holds the format version, the rotation, the white balance setting and the colour mode |
| Camera data | The data block of the X3F file in which the camera stores calibration values and values of the shot (called CAMF in the description of the format) |
| Property list | The list of named text values of the X3F file with the shot data (called PROP) |
| White balance setting | The white balance that was set on the camera for the shot, for example Auto, Sunlight or Custom |
| White balance gains | The three factors, one per layer, with which the layers are balanced for a white balance setting (SRS-COL-002) |
| Normalised layer value | (layer value - black level) / (white level - black level) |
| White-balanced layer value | The normalised layer value multiplied by the white balance gain of its layer |
| ISO scaling | The ISO value of the shot divided by the base ISO value of the sensor (SRS-COL-005) |
| Camera white | The white-balanced layer value, multiplied by the ISO scaling, at which the camera image reaches white: 0.6 |
| Brightness | The Y value of the CIE XYZ colour space, computed from the white-balanced layer values with the second row of the matrix `M` of section 3.3. The three weights of this row add up to 1 |
| File list | The list of X3F files in the main window from which a run takes its files |
| Run | The conversion of all files of the file list, of the selected files or of the files to be repeated (SRS-JOB-013), from the start to the last result |
| Result | What a run reports for a file: converted, skipped, cancelled or failed |
| Cause | The text that says why a file has the result "failed" |
| Note | A text that a result carries in addition, for example that a processing step was omitted |

### 1.3 Conventions

* Each requirement has a unique identifier `SRS-<area>-<number>`. Identifiers
  are not reused.
* "Shall" marks a requirement. Text outside the requirement tables is
  explanation.
* The column "URS" names the requirements of the URS that the requirement
  fulfils or refines.
* Names in `code style` are names of fields in the X3F file or in the DNG.
* Texts in quotation marks that the user sees (causes, notes) stand for a
  text with this meaning in the language of the user interface (SRS-JOB-020).

### 1.4 References

| Reference | Used for |
|-----------|----------|
| Kalpanika X3F Tools, source code and description of the X3F format, <https://github.com/Kalpanika/x3f> | Structure of the X3F file, decoding of the raw image and of the camera data, layout of the lists of defective pixels, selection and weighting of the border correction tables, sequence and strengths of the colour noise reduction. Where this document says "as in the Kalpanika X3F Tools", this source is the reference |
| Adobe Digital Negative (DNG) Specification, version 1.4 | Names and meaning of the DNG fields, `GainMap` |
| EXIF specification, version 2.3 | Names and meaning of the EXIF fields |
| ITU-T Recommendation T.81 | Lossless JPEG and baseline JPEG |
| Higgsfield, <https://higgsfield.ai> | Service with which the images for logo, icon and splash screen are generated |
| `Planning/Concept.md`, sections 11.3, 12, 14 and 15 | Measurements behind the values in this document |

## 2. Overview

The software consists of three parts:

* the conversion library, which reads an X3F file, processes the image data
  and writes the DNG file (URS-CON-005),
* the desktop application, with which the user selects files, sets the
  options, starts a run and sees the results,
* the installer.

The conversion of one file runs in this order:

1. Read the X3F file: file header, property list, camera data, raw image (section 3.1)
2. Determine black level and white level (section 3.2)
3. Replace defective pixels (section 3.2)
4. Reduce the colour noise, if switched on, and with it the luminance noise, if
   switched on (section 3.2)
5. Set saturated pixels to the white level (section 3.2)
6. Compute the border correction tables (section 3.2)
7. Desaturate dark tones, if switched on (section 3.2)
8. Desaturate highlights, if switched on (section 3.2)
9. Compute the colour profile (section 3.3)
10. Compute the preview images (section 3.5)
11. Write the DNG file (sections 3.4 and 3.6)

## 3. Requirements

### 3.1 Reading the X3F file

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-X3F-001 | The conversion library shall recognise an X3F file by the identifier `FOVb` at the start of the file. A file without it shall be reported as failed with the cause "not an X3F file". | URS-INP-001, URS-BAT-003 |
| SRS-X3F-002 | The conversion library shall read X3F files of the format versions 2.3 and 3.0. | URS-INP-001 |
| SRS-X3F-003 | A file of the format version 4.0 or higher (Quattro cameras) shall be reported as failed with the cause "camera not supported". | URS-BAT-003 |
| SRS-X3F-004 | A file of any other format version below 4.0 shall be read in the same way as the versions 2.3 and 3.0, without warranty. | URS-INP-001, URS-INP-002 |
| SRS-X3F-005 | The conversion library shall recognise the file of a supported camera by its data format and not by the name of the camera: the camera data are stored in the form of type 4, and the raw image is stored in the Merrill raw format (type and format `0x0001001E`) or in the format `0x0003001E`. A file that does not meet both conditions shall be reported as failed with the cause "camera not supported"; this includes a file whose raw image is stored only in another format. A file that has no raw image at all shall be reported as failed with the cause "raw image missing" (SRS-X3F-009). | URS-INP-001, URS-INP-002, URS-BAT-003 |
| SRS-X3F-006 | The conversion library shall read from the file: from the file header the format version, the rotation, the white balance setting and the colour mode; the property list; the camera data; the raw image. | URS-INP-001 |
| SRS-X3F-007 | The conversion library shall decode the raw image without loss into three layer values per pixel for the whole stored image. | URS-INP-001, URS-OUT-007 |
| SRS-X3F-008 | Files in the raw resolutions Medium and Low shall be processed with the same steps as files in full resolution, without warranty. | URS-INP-003 |
| SRS-X3F-009 | The file shall be reported as failed, with a cause that names what is missing, when one of the following is missing or cannot be interpreted: the file header, the camera data, the raw image, the areas for the black level (SRS-PRC-001), the white level (SRS-PRC-003), the active area (`ActiveImageArea`, `KeepImageArea`), the white balance gains of the shot and those for "Overcast" (SRS-COL-002, SRS-COL-009), the colour matrix (SRS-COL-003). A directory of the sections of the file that cannot be read, for example in a file that is cut off, shall count as a file header that cannot be interpreted. | URS-BAT-003, URS-BAT-004 |
| SRS-X3F-010 | When camera data that only a single step needs are missing, the file shall be converted without this step, and its result shall carry a note that names the omitted step. This applies to: the border correction tables (SRS-PRC-014), the value for the additional border correction (SRS-PRC-018), the colour matrix of the colour mode (SRS-COL-004) and the ISO values (SRS-COL-005). | URS-BAT-004, URS-IMG-014 |
| SRS-X3F-011 | A list of defective or saturated pixels that the camera data do not contain shall count as empty. A property list that cannot be interpreted shall count as empty; the file shall not fail because of it. An entry of the property list that is missing or empty shall count as not present. | URS-INP-001 |
| SRS-X3F-012 | The source file shall be opened for reading only. | URS-INP-007 |
| SRS-X3F-013 | The conversion library shall be able to read the shot data of a file for display without decoding the raw image. The shot data of a file of the format version 4.0 or higher shall not be read; they count as shot data that cannot be read (SRS-UI-011). | URS-UI-003 |
| SRS-X3F-014 | When the source file cannot be opened or read, for example because it does not exist, because access to it is denied or because of a read error, the file shall be reported as failed with the cause "source file not readable". The message of Windows may be added (SRS-JOB-020). | URS-BAT-003, URS-BAT-004 |
| SRS-X3F-015 | The conversion library shall be able to read the camera image of a file for display without decoding the raw image: the JPEG data of the largest preview image of the file as they are stored (image section of type 2, format 18), the rotation from the file header and the colour space from the property list (`COLORSPACE`). A camera image of a file of the format version 4.0 or higher shall not be read. A file without a camera image shall be reported as such. | URS-UI-016 |
| SRS-X3F-016 | The entries of the decoded camera data shall follow each other without a gap and fill the camera data exactly. Camera data for which this does not hold shall count as camera data that cannot be interpreted (SRS-X3F-009). | URS-INP-001, URS-BAT-003 |
| SRS-X3F-017 | Lengths, counts and positions in an X3F file that its data cannot hold shall be recognised before memory is allocated for them, so that a damaged file of usual size does not use up the memory. | URS-BAT-003 |

### 3.2 Processing of the image data

The steps run in the order of the table; SRS-PRC-025 to SRS-PRC-027 belong to
the colour noise reduction (SRS-PRC-006 to SRS-PRC-008).

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-PRC-001 | The black level of each layer shall be measured as the mean of the layer values in the light-shielded border areas that the camera data name: `DarkShieldTop`, `DarkShieldBottom` and the left column range of `DarkShieldColRange` (its first two numbers) over all rows. The right column range of `DarkShieldColRange` shall not be used. When some of the three areas are missing or lie outside the stored image, the black level shall be measured in the areas that are present; only when all three are missing or lie outside the stored image shall the areas count as missing (SRS-X3F-009). | URS-IMG-001 |
| SRS-PRC-002 | The areas of the camera data are given in coordinates of the sensor; they shall be converted to positions in the stored image with `KeepImageArea`. | URS-IMG-001 |
| SRS-PRC-003 | The white level shall be `2^ImageDepth - 1` for all layers; when the camera data do not contain `ImageDepth`, it shall be the three values of `RawSaturationLevel`. | URS-IMG-001 |
| SRS-PRC-004 | The pixels that the camera data list as defective (`BadPixels`, `BadPixelsF20`, `Jpeg_BadClusters`, `HighlightPixelsInfo`, `BadPixelsChromaF23`, read as in the Kalpanika X3F Tools) shall be replaced in passes. In a pass a listed pixel shall be replaced, in each layer, by the rounded mean of its four direct neighbours (left, right, above, below) when none of them is defective; otherwise by the mean of its left and right neighbour when neither is defective; otherwise by the mean of the neighbours above and below when neither is defective. A replaced pixel shall count as not defective from the next pass on. | URS-IMG-005 |
| SRS-PRC-005 | When a pass replaces no pixel, the following passes shall in addition replace a listed pixel that has exactly two direct neighbours that are not defective by the mean of these two. The step shall end when such a pass replaces no pixel; listed pixels that are left shall keep their values. | URS-IMG-005 |
| SRS-PRC-006 | When the colour noise reduction is switched on, the colour of the active area shall be smoothed as described in appendix B. The mean of the three white-balanced layer values of each pixel shall stay unchanged, unless SRS-PRC-025 applies. | URS-IMG-006, URS-IMG-007 |
| SRS-PRC-007 | The strength of the colour noise reduction shall be the fixed values of appendix B. It shall not depend on the ISO value of the shot. | URS-IMG-006 |
| SRS-PRC-008 | After the colour noise reduction all layer values of the stored image shall be stored with steps four times as fine as those of the X3F file (values multiplied by 4, limited to 65535); black level and white level shall be multiplied by 4. Without the colour noise reduction the steps of the X3F file shall be kept. | URS-IMG-006 |
| SRS-PRC-009 | The pixels that the camera data list as saturated shall be set to the white level of their layer. There is one list per layer (`SatMapR` for the first, `SatMapG` for the second, `SatMapB` for the third layer). Each list is a sequence of pairs: the number of pixels to skip and the number of saturated pixels that follow, counted row by row over the whole stored image. | URS-IMG-011 |
| SRS-PRC-010 | A pixel listed as saturated whose value lies below `black level + 0.9 * (white level - black level)` shall be left as it is. | URS-IMG-011 |
| SRS-PRC-011 | The border correction table of each layer shall be computed from the calibration sets of the camera data (the property lists `SpatialGainsProps_...` that `IncludeBlocks` names), each of which holds one table per layer for one aperture and one focus distance. The value of a table point shall be `MinGains + Delta * stored value`, with `MinGains` and `Delta` of the layer from the calibration set. | URS-IMG-008 |
| SRS-PRC-012 | The tables shall be blended for the aperture (`CaptureAperture`) and the focus distance (`ObjectDistance`, in centimetres) of the shot; the up to four nearest calibration sets shall be selected and weighted as in the Kalpanika X3F Tools. The focal length shall be taken from the property list (`FLENGTH`), 30 mm when it is missing. The shortest focus distance shall be 200 mm when `LensInformation` is 1003, 226 mm when it is 1005 and 280 mm otherwise. | URS-IMG-008 |
| SRS-PRC-013 | A border correction table spans the whole stored image. Between its points the correction shall be interpolated linearly in both directions. | URS-IMG-008 |
| SRS-PRC-014 | When the camera data do not contain `CaptureAperture`, calibration sets or complete tables, or when the weights of the selected calibration sets (SRS-PRC-012) do not add up to 1 because sets around the shot are missing, the border correction shall be omitted: the DNG shall contain no correction table, the steps that use the border correction shall run without it, and the result shall carry the note "border correction not available" and not in addition the note of SRS-PRC-018. A table with fewer than 2 points in one direction shall count as incomplete. | URS-IMG-008, URS-BAT-004 |
| SRS-PRC-015 | The border correction shall not be applied to the layer values stored in the DNG. | URS-IMG-008 |
| SRS-PRC-016 | When the additional border correction is switched on and the camera data contain the value `WhiteBalanceColorShadingFactor` (2 x 2 numbers) for the white balance setting of the shot, each point of the table of the first layer shall be multiplied by `1 + f1*r^2 + f0*r^4` and each point of the table of the third layer by `1 + g1*r^2 + g0*r^4`. `f0, f1` is the first and `g0, g1` the second row of the value. | URS-IMG-009 |
| SRS-PRC-017 | In SRS-PRC-016, `r^2 = (9*dx^2 + 4*dy^2) / 13`, where `dx` runs from -1 at the left to 1 at the right edge of the table and `dy` from -1 at its top to 1 at its bottom edge. | URS-IMG-009 |
| SRS-PRC-018 | When the additional border correction is switched on and the camera data do not contain this value, the step shall be omitted and the result shall carry the note "additional border correction not available". The file shall count as converted. | URS-IMG-014 |
| SRS-PRC-019 | When the desaturation of dark tones is switched on, the active area shall be divided into blocks of 4 x 4 pixels. The level of a block shall be the brightness computed from the mean layer values of the block, with the border correction at the centre of the block, multiplied by the ISO scaling. | URS-IMG-010 |
| SRS-PRC-020 | The share of the colour that a block keeps shall be `1 + 0.16 * log2(L / 0.115)`, limited to the range from 0.35 to 1, where `L` is the mean of the levels of the block and of the up to eight blocks around it. When `L` is not greater than 0, the share shall be 0.35. | URS-IMG-010 |
| SRS-PRC-021 | The share of a pixel shall be interpolated linearly in both directions between the centres of the blocks. A pixel with a share of 0.999 or more shall stay unchanged. For every other pixel each white-balanced, border-corrected layer value `v` shall become `Y + share * (v - Y)`, where `Y` is the brightness of the pixel. | URS-IMG-010 |
| SRS-PRC-022 | When the highlight desaturation is switched on, the share of the move of a pixel of the active area shall be `(Y * S / 0.6 - 0.56) / (0.96 - 0.56)`, limited to the range from 0 to 1, where `Y` is the brightness of the pixel computed from its white-balanced, border-corrected layer values and `S` the ISO scaling. | URS-IMG-013 |
| SRS-PRC-023 | For a pixel with a share above 0 each white-balanced, border-corrected layer value `v` shall become `v + share * (T - v)`, where `T` is the larger of `Y` and `0.6 / S`. The result shall be limited to the white level of the layer. | URS-IMG-013 |
| SRS-PRC-024 | The desaturation of dark tones and the highlight desaturation shall be computed on the layer values with white balance and border correction applied; the results shall be stored as layer values without them, rounded to whole numbers. | URS-IMG-010, URS-IMG-013 |
| SRS-PRC-025 | When the colour noise reduction and the luminance noise reduction are both switched on, step 4 of section 2 shall keep, instead of the mean of SRS-PRC-006, the weighted mean `0.15*b + 0.30*m + 0.55*t` of the white-balanced layer values of each pixel of the active area unchanged, apart from rounding and the limits of the number format; `b`, `m` and `t` are the values of the first, second and third layer. The smoothed colour differences shall be the same as without the luminance noise reduction (appendix B, step 6). | URS-IMG-015 |
| SRS-PRC-026 | The shares of SRS-PRC-025 shall be fixed. They shall not depend on the camera, the ISO value or the brightness. | URS-IMG-015 |
| SRS-PRC-027 | When the luminance noise reduction or the colour noise reduction is switched off, the layer values shall be the same as those of a conversion without the function of SRS-PRC-025. | URS-IMG-007, URS-IMG-015 |

### 3.3 Colour profile

`M` is the 3 x 3 matrix that converts white-balanced layer values to the CIE
XYZ colour space: the matrix from the colour space of the shot (SRS-COL-014) to
XYZ (white point D65), multiplied by the colour matrix of SRS-COL-003 and
SRS-COL-004. The colour matrix of the camera leads to the linear values of the
colour space that was set in the camera, not always to sRGB.

From version 0.4.0 on the DNG contains several colour profiles (SRS-COL-019).
Where another section uses `M`, it is the matrix of the main profile.

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-COL-001 | Where the camera data hold values per white balance setting and have no entry for the setting "Daylight" of a shot, the entry for "Sunlight" shall be used. | URS-INP-001, URS-INP-002 |
| SRS-COL-002 | The white balance gains for a white balance setting shall be the gains that the camera data hold for it (`WhiteBalanceGains`), multiplied layer by layer by the gain factors of the camera data (`SensorAdjustmentGainFact`, `TempGainFact`, `FNumberGainFact`). A factor that the camera data do not contain shall count as 1. | URS-IMG-002 |
| SRS-COL-003 | The colour matrix shall be the matrix that the camera data hold for the white balance setting of the shot (`WhiteBalanceColorCorrections`). | URS-IMG-003 |
| SRS-COL-004 | When the colour matrix of the colour mode is switched on, the colour matrix of the main profile (SRS-COL-019) shall be multiplied from the left by the matrix that the camera data hold for the colour mode of the shot (`ColorModeCompensations`, SRS-COL-018). When the camera data do not contain it, or `M` cannot be inverted with it, or a field of the colour profile computed with it does not fit the number format of the DNG, the colour matrix shall stay unchanged and the result shall carry the note "colour matrix of the colour mode not available". | URS-IMG-012, URS-BAT-004 |
| SRS-COL-005 | The ISO scaling shall be `CaptureISO / SensorISO` from the camera data. When one of the two is missing, it shall be 1 and the result shall carry the note "ISO values not available". | URS-IMG-004, URS-BAT-004 |
| SRS-COL-006 | The DNG shall contain `AsShotNeutral` with the reciprocals of the white balance gains of the shot. | URS-IMG-002 |
| SRS-COL-007 | Each colour profile shall contain `ColorMatrix1` with the inverse of `M` and `ForwardMatrix1` with `M` adapted from D65 to D50 by the Bradford method. | URS-IMG-003 |
| SRS-COL-008 | Each colour profile shall contain `CalibrationIlluminant1` with the value for D65 and shall not contain a second colour matrix. | URS-IMG-003 |
| SRS-COL-009 | The DNG shall contain `CameraCalibration1` as a diagonal matrix with the reciprocals of the white balance gains for the white balance setting "Overcast" (SRS-COL-002). | URS-IMG-002, URS-IMG-003 |
| SRS-COL-010 | Each colour profile shall contain `ProfileToneCurve` with the tone curve of the camera image given in appendix A. | URS-IMG-004 |
| SRS-COL-011 | The DNG shall contain `BaselineExposure` with the value `log2(S * g / 0.6)`, where `S` is the ISO scaling and `g` the smallest of the three white balance gains of the shot. | URS-IMG-004 |
| SRS-COL-012 | Each colour profile shall contain `DefaultBlackRender` with the value "none". | URS-IMG-001 |
| SRS-COL-013 | Each colour profile shall contain `ProfileName` with the name that SRS-COL-020 gives it. | URS-IMG-003, URS-IMG-018 |
| SRS-COL-014 | The colour space of the shot shall be Adobe RGB when the entry `COLORSPACE` of the property list has the value `AdobeRGB`, otherwise sRGB, also when the entry is not present. For Adobe RGB, `M` shall be computed with the matrix from linear Adobe RGB (1998) to XYZ: 0.57667, 0.18556, 0.18823; 0.29734, 0.62736, 0.07529; 0.02703, 0.07069, 0.99134 (row by row). | URS-IMG-003, URS-IMG-016 |
| SRS-COL-015 | A colour profile with the blue tone adjustment shall contain `ProfileHueSatMapDims` with 36 hues, 2 saturations and 1 value and `ProfileHueSatMapData1` with the hue shifts of appendix C, the same for both saturations; the factors for saturation and value shall be 1. A colour profile without it shall contain neither of the two fields. | URS-IMG-017 |
| SRS-COL-016 | The hue shifts shall be fixed. They shall not depend on the camera, the white balance setting, the ISO value, the colour space or the colour mode of the shot. | URS-IMG-017 |
| SRS-COL-017 | The switch of the blue tone adjustment shall change nothing in the DNG but the choice of the main profile (SRS-COL-019) and the preview images (SRS-PRV-015), and nothing at all for a shot on which it does not act (SRS-COL-022). | URS-IMG-017 |
| SRS-COL-018 | The colour mode of the shot shall be the entry `CM_DESC` of the property list when the camera data hold a matrix for it in `ColorModeCompensations`, otherwise the colour mode of the file header. | URS-IMG-012 |
| SRS-COL-019 | The DNG shall contain four colour profiles, one for each combination of with and without the blue tone adjustment and with and without the colour matrix of the colour mode. The main profile shall be the one with the blue tone adjustment when it acts on the shot (SRS-COL-022), otherwise one without it, and with or without the matrix as the switch of the colour matrix says; it is the one whose fields stand in the first image directory. The other three shall be written with `ExtraCameraProfiles`, in the order of SRS-COL-020. When the camera data do not contain the matrix of the colour mode, or it cannot be used (SRS-COL-004), the DNG shall contain only the two profiles without it; when the switch is off, this shall give no note. | URS-IMG-018 |
| SRS-COL-020 | The names of the colour profiles shall be "Merrill Converter" (with the blue tone adjustment, without the matrix of the colour mode), "Merrill Converter Blue Off" (without both), "Merrill Converter Color Mode" (with both) and "Merrill Converter Color Mode Blue Off" (only with the matrix). They shall depend neither on the switches nor on the language of the user interface. | URS-IMG-018 |
| SRS-COL-021 | The colour profiles of a DNG shall differ only in `ProfileName`, in `ColorMatrix1` and `ForwardMatrix1` according to SRS-COL-007 with the matrix `M` of the profile, and in the two fields of SRS-COL-015. The layer values and the preview images shall be computed with the main profile. | URS-IMG-018 |
| SRS-COL-022 | The blue tone adjustment shall act on a shot when its switch is on and the colour mode of the shot (SRS-COL-018) is `Neutral`. For any other colour mode the DNG shall be the same as with the switch off. This shall give no note. | URS-IMG-017, URS-IMG-018 |

### 3.4 DNG file

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-DNG-001 | The conversion library shall write one DNG file per X3F file, in little-endian byte order, with `DNGVersion` 1.4.0.0 and `DNGBackwardVersion` 1.3.0.0. | URS-OUT-001 |
| SRS-DNG-002 | The raw image shall be stored with `NewSubFileType` 0, `PhotometricInterpretation` LinearRaw, three samples per pixel in pixel order (`PlanarConfiguration` 1) and 16 bits per sample, in the size of the stored image. | URS-OUT-007 |
| SRS-DNG-003 | The DNG shall contain `ActiveArea` with the active area from the camera data (`ActiveImageArea`). | URS-OUT-001 |
| SRS-DNG-004 | The DNG shall contain `BlackLevel` with the measured black level of each layer, not rounded to a whole number, and `WhiteLevel` with the white level of each layer. | URS-IMG-001 |
| SRS-DNG-005 | The raw image shall be stored in strips of 64 rows. Each strip shall be compressed as a lossless JPEG data stream according to ITU-T T.81 (`Compression` 7) with three components, a precision of 16 bits and predictor 1, by an encoder that is part of the conversion library. | URS-OUT-008, URS-CON-008 |
| SRS-DNG-006 | Decoding the compressed raw image shall yield exactly the layer values that the processing produced. | URS-OUT-008 |
| SRS-DNG-007 | The border correction tables shall be stored as one `GainMap` per layer in `OpcodeList2`. Applied to the active area, the maps shall yield at every pixel the correction of SRS-PRC-013. | URS-IMG-008, URS-IMG-009 |
| SRS-DNG-008 | The DNG shall contain `ChromaBlurRadius` with the value 0. | URS-IMG-001 |
| SRS-DNG-009 | The DNG shall contain `Make` and `Model` from the property list (`CAMMANUF`, `CAMMODEL`) and `UniqueCameraModel` with the camera model. | URS-MET-001 |
| SRS-DNG-010 | The DNG shall contain `Orientation`, derived from the rotation in the file header so that the image is displayed upright: 6 for 90 degrees, 3 for 180, 8 for 270 and 1 for every other value. The image data shall be stored unrotated. | URS-MET-003 |
| SRS-DNG-011 | The DNG shall contain `Software` with the name and the version of the application, separated by a space, for example "Merrill Converter 0.1.0". | URS-OUT-001 |

### 3.5 Preview images

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-PRV-001 | The first image directory of the DNG shall hold the small preview image: `NewSubFileType` 1, uncompressed, RGB, 8 bits per sample. | URS-MET-004 |
| SRS-PRV-002 | The raw image and the JPEG preview image (`NewSubFileType` 1) shall be stored in sub-directories of the first image directory (`SubIFDs`), the raw image first. | URS-MET-004, URS-MET-005 |
| SRS-PRV-003 | The small preview image shall be the active area reduced by the smallest whole factor with which its longer side is at most 256 pixels. | URS-MET-004 |
| SRS-PRV-004 | The JPEG preview image shall be the active area reduced by the largest whole factor with which its longer side is at least 1024 pixels; the factor shall be 1 when the active area is smaller. | URS-MET-005 |
| SRS-PRV-005 | A pixel of a preview image shall be computed from the mean of the layer values of the pixels it stands for. Pixels at the right and the bottom edge that do not fill a whole pixel of the preview image shall be left out. | URS-MET-004, URS-MET-005 |
| SRS-PRV-006 | The DNG shall not contain any further preview image. | URS-MET-006 |
| SRS-PRV-007 | Both preview images shall be computed from the layer values after all processing steps, in this order: normalised layer values, border correction, white balance gains and ISO scaling, limiting (SRS-PRV-008), conversion to linear ProPhoto RGB with `M` (appendix C, step 1), shift of the hue when the blue tone adjustment acts on the shot (SRS-PRV-015), division by the camera white, tone curve (SRS-PRV-016), conversion to linear sRGB, encoding with the sRGB curve to 8 bits. | URS-MET-007 |
| SRS-PRV-008 | Before the colour conversion each of the three values shall be limited to the smallest of the three white balance gains multiplied by the ISO scaling. This is the lowest value at which a layer is saturated; overexposed areas thereby become white. | URS-MET-007 |
| SRS-PRV-009 | Between the points of the tone curve the output shall be interpolated linearly; an input below 0 shall give 0 and an input above 1 shall give 1. | URS-MET-007 |
| SRS-PRV-010 | The preview images shall be stored unrotated, like the raw image, and shall be marked as sRGB (`PreviewColorSpace`). | URS-MET-003, URS-MET-004, URS-MET-005 |
| SRS-PRV-011 | The JPEG preview image shall be a baseline JPEG with a JFIF header, 8 bits per sample, in the YCbCr colour model without chroma subsampling. Its quantisation tables shall be the tables of annex K of ITU-T T.81 with every value multiplied by 0.2 and rounded (quality 90 of the usual scale). | URS-MET-005 |
| SRS-PRV-012 | The image directory of the JPEG preview image shall state `Compression` 7, `PhotometricInterpretation` YCbCr, `YCbCrCoefficients` 0.299, 0.587, 0.114, `YCbCrSubSampling` 1, 1, `YCbCrPositioning` 1 and `ReferenceBlackWhite` 0, 255, 128, 255, 128, 255. | URS-MET-005 |
| SRS-PRV-013 | The JPEG encoder shall be part of the conversion library and shall use neither the imaging component of Windows nor a third-party package. | URS-CON-009 |
| SRS-PRV-014 | The camera image of the X3F file shall not be written into the DNG. | URS-MET-007 |
| SRS-PRV-015 | When the blue tone adjustment acts on the shot (SRS-COL-022), the colours of both preview images shall be changed by the hue shifts as described in appendix C, before the tone curve is applied (SRS-PRV-007). | URS-IMG-017, URS-MET-007 |
| SRS-PRV-016 | The tone curve of appendix A shall be applied to the preview images so that the hue is kept, as raw converters apply it: of the three values in linear ProPhoto RGB, limited to 0 to 1, the largest and the smallest shall go through the curve; the middle one shall keep its relative place between them. | URS-MET-007 |

### 3.6 Shot data

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-MET-001 | The conversion library shall write the entries of the property list into the DNG according to table 1. A field whose entry is not present, or whose value table 1 does not name, shall be left out of the DNG. A field whose value is not a valid number or does not fit the number format of the field shall be left out as well; the file shall be converted. | URS-MET-001 |
| SRS-MET-002 | The EXIF fields shall be stored in an EXIF directory of the DNG with `ExifVersion` 2.3. | URS-MET-001 |
| SRS-MET-003 | The capture time (`TIME`) shall be read as the local time of the camera in seconds since 1970-01-01, without a time zone, and written without conversion to another time zone. | URS-MET-001 |
| SRS-MET-004 | The lens data shall be written as shortest and longest focal length and largest aperture. For a zoom lens the largest aperture at the longest focal length shall be written as unknown. A lens name shall not be written. | URS-MET-001 |
| SRS-MET-005 | The DNG shall contain `OriginalRawFileName` with the name of the X3F file. A name that consists of ASCII characters only shall be written as ASCII; a name with other characters shall be written in UTF-8 with the type BYTE, as the DNG specification permits, so that every character is kept. | URS-MET-001 |
| SRS-MET-006 | Entries of the property list and of the camera data that table 1 and section 3.4 do not name shall not be written into the DNG. This includes firmware version, autofocus mode, drive mode, colour mode, the contrast, saturation and sharpness setting, and the sensor temperature. | URS-MET-002 |

Table 1: Shot data

| Entry of the property list | Field in the DNG | Value |
|----------------------------|------------------|-------|
| `TIME` | `DateTime`, `DateTimeOriginal`, `DateTimeDigitized` | See SRS-MET-003; left out when not greater than 0 |
| `SH_DESC`; when not present, `SHUTTER` | `ExposureTime` | `SH_DESC` is the exposure time as the camera shows it, for example "1/160"; `SHUTTER` is the time in seconds |
| `AP_DESC`; when not present, `APERTURE` | `FNumber` | The aperture number |
| `ISO` | `PhotographicSensitivity` (tag 34855) | The ISO value, from 1 to 65535 |
| `PMODE` | `ExposureProgram` | `M`: 1 (manual), `P`: 2 (normal program), `A`: 3 (aperture priority), `S`: 4 (shutter priority) |
| `EXPCOMP` | `ExposureBiasValue` | The exposure compensation |
| `AEMODE` | `MeteringMode` | `8`: 5 (pattern), `C`: 6 (partial), `A`: 2 (centre-weighted average) |
| `FLASH` | `Flash` | `ON`: 9 (fired, forced), `OFF`: 0 (not fired) |
| `FLENGTH` | `FocalLength` | The focal length in millimetres |
| `FLEQ35MM` | `FocalLengthIn35mmFilm` | From 1 to 65535 |
| `WB_DESC` | `WhiteBalance` | `Auto`: 0 (automatic), every other value: 1 (manual) |
| `LENSFRANGE`, `LENSARANGE` | `LensSpecification`, `LensInfo` | `LENSFRANGE` is "19" or "17 to 50"; of `LENSARANGE` ("2.8 to 16") the first value is the largest aperture. See SRS-MET-004 |
| `CAMSERIAL` | `BodySerialNumber`, `CameraSerialNumber` | The text |

### 3.7 Run

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-JOB-001 | The file list shall take individual files and the files of directories. When a directory is added, it shall be searched at once: the files directly in it shall be taken and, when the option to include subdirectories is set at this moment, the files of all its subdirectories. Hidden files and directories, files and directories of the system (for example the recycle bin `$RECYCLE.BIN` of a drive) and subdirectories without the right of access shall be passed over without notice. Junctions and symbolic links to other directories shall not be followed. | URS-INP-004, URS-INP-005 |
| SRS-JOB-002 | Only files with the extension `.x3f`, in any capitalisation, shall be taken into the file list. All other files shall be ignored without notice; for a path that is not found see SRS-UI-043. | URS-INP-008 |
| SRS-JOB-003 | A file shall be listed only once. When it is added again, individually or with a directory, the way it was added first shall stay valid. | URS-INP-004 |
| SRS-JOB-004 | When no target directory is set, the DNG file shall be written into the directory of its X3F file. | URS-OUT-003 |
| SRS-JOB-005 | When a target directory is set, the DNG file of an individually added file shall be written directly into the target directory. | URS-OUT-002, URS-OUT-010 |
| SRS-JOB-006 | When a target directory is set, the DNG file of a file that was added with a directory shall be written into the target directory under the name of the added directory, followed by the path of the file relative to the added directory. | URS-OUT-002, URS-OUT-005, URS-OUT-009 |
| SRS-JOB-007 | When the added directory is the root of a drive, which has no name, its part of the target path shall be left out: the relative path of the file follows the target directory directly. | URS-OUT-009 |
| SRS-JOB-008 | Directories that the target path needs and that do not exist shall be created, including the target directory itself. | URS-OUT-002, URS-OUT-005 |
| SRS-JOB-009 | The DNG file shall have the name of the X3F file with its extension replaced by `.dng`. | URS-OUT-004 |
| SRS-JOB-010 | When the target file exists, the chosen rule shall apply: the file is skipped, the target file is overwritten, or the DNG file is written as `<name> (<n>).dng`, where `n` is the smallest whole number from 1 upwards for which no file exists. The rule shall also apply when a file is found at the target path only at the moment the DNG file is complete. Only the rule "overwrite" shall ever replace an existing file. | URS-OUT-006, URS-OUT-012 |
| SRS-JOB-011 | When several files of a run have the same target file, the file that stands first in the file list shall be written as if the others did not exist; for each later one the target file shall count as existing. The outcome shall not depend on which conversion finishes first. | URS-OUT-011 |
| SRS-JOB-012 | A DNG file shall appear under its final name only when it is completely written. With the rule "overwrite", the existing file shall be replaced only by a completely written DNG file. The temporary name under which it is written shall not make the writing fail for a final name that Windows allows. | URS-BAT-005, URS-BAT-006 |
| SRS-JOB-013 | A run shall convert either all files of the file list, the selected files (SRS-UI-033) or the files to be repeated (SRS-UI-034), always in the order of the file list. The files that do not belong to the run shall not be read or written and shall keep their results. | URS-BAT-001, URS-BAT-010, URS-BAT-011 |
| SRS-JOB-014 | Several files shall be converted at the same time. Their number shall be at most the number of logical processors and at most the number of conversions whose memory demand fits into the free physical memory at the start of the run; it shall be at least 1. The memory demand of one conversion is measured during implementation and recorded in the design documentation. | URS-BAT-002 |
| SRS-JOB-015 | A failure of one file shall not stop the run and shall not affect the result of another file. | URS-BAT-003, URS-BAT-009 |
| SRS-JOB-016 | When a DNG file cannot be written, the file shall be reported as failed with a cause that says so, for example "target directory not writable" or "disk full", and no partly written file shall remain. | URS-BAT-009 |
| SRS-JOB-017 | On cancel, no further file shall be started, conversions in progress shall be stopped without being completed, and the files they have partly written shall be deleted. DNG files that are complete shall remain. | URS-BAT-005, URS-BAT-006 |
| SRS-JOB-018 | Each file of a run shall get exactly one result: "converted", "skipped" (target file exists), "cancelled" or "failed" with the cause. Files that were not started and files whose conversion was stopped on cancel shall get the result "cancelled". | URS-BAT-004 |
| SRS-JOB-019 | A result may carry notes. The notes are those of SRS-X3F-010. | URS-BAT-004, URS-IMG-014 |
| SRS-JOB-020 | Causes and notes shall be texts of the user interface in German and in English. For a failure to read the source file (SRS-X3F-014) and for a failure to write (SRS-JOB-016), the message of Windows may be added in the language of Windows. | URS-BAT-004, URS-UI-008 |
| SRS-JOB-021 | The conversion library shall report the progress of a file at least after each step of section 2. | URS-UI-005 |
| SRS-JOB-022 | The progress of a run shall be the mean of the progress of its files: a file with a result counts as 1, a file in conversion with the share of its steps that are done, a file not yet started as 0. | URS-UI-005 |
| SRS-JOB-023 | The result "converted" shall name the DNG file that was written, also when the rule "rename" gave it another name. | URS-UI-019 |
| SRS-JOB-024 | During a run the application shall keep Windows from going to sleep on its own. The screen may be switched off. | URS-BAT-012 |
| SRS-JOB-025 | The conversion library shall announce for each file the start of its conversion. A skipped file, and a file that is cancelled before its start, shall not be announced. | URS-BAT-013 |

### 3.8 User interface

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-UI-001 | The application shall have one main window with these parts: file list, conversion options, shot data, preview and histogram of the selected file, controls to start and to cancel a run, progress display. | URS-UI-001, URS-UI-002, URS-UI-003, URS-UI-016, URS-UI-017 |
| SRS-UI-002 | The user shall be able to add files and directories with a file dialog, with a directory dialog and by dragging them into the main window. | URS-INP-004, URS-INP-006 |
| SRS-UI-003 | The user shall be able to remove selected files from the file list and to empty the file list. | URS-INP-004 |
| SRS-UI-004 | The file list shall show for each file its name, its directory and, during and after a run, its result with cause and notes, for a skipped file also the directory of the existing target file. A row shall show this in one line; a directory path may be shortened and a long result cut off when the tooltip shows it completely. There shall be no separate log window and no log file. | URS-BAT-004, URS-IMG-014 |
| SRS-UI-005 | At the end of a run the main window shall show the number of files of this run for each of the four results. | URS-BAT-004 |
| SRS-UI-006 | The conversion options shall be shown together and shall all be visible without opening a further window: target directory, rule for an existing target file, inclusion of subdirectories, colour noise reduction, luminance noise reduction, desaturation of dark tones, highlight desaturation, additional border correction, colour matrix of the colour mode, blue tone adjustment. | URS-UI-002 |
| SRS-UI-007 | In a fresh installation the options shall have these values: no target directory, existing target file "skip", subdirectories not included, colour noise reduction on, luminance noise reduction on, desaturation of dark tones on, highlight desaturation off, additional border correction on, colour matrix of the colour mode off, blue tone adjustment on (from version 0.3.0; off in version 0.2.0). | URS-INP-005, URS-OUT-003, URS-OUT-006, URS-IMG-006, URS-IMG-009, URS-IMG-010, URS-IMG-012, URS-IMG-013, URS-IMG-015, URS-IMG-017 |
| SRS-UI-008 | The target directory shall be chosen with a directory dialog and shall be removable again, so that the DNG files are written beside the X3F files. | URS-OUT-002, URS-OUT-003 |
| SRS-UI-009 | For the file selected in the file list the main window shall show: camera model, lens, exposure time, aperture and ISO value. When several files are selected, it shall show those of the first selected file. | URS-UI-003 |
| SRS-UI-010 | The lens shall be shown as focal length and largest aperture of the lens from the property list (`LENSFRANGE`, `LENSARANGE`), in the form "19 mm F2.8" and, for a zoom lens, "17-50 mm F2.8". | URS-UI-004 |
| SRS-UI-011 | When the shot data of the selected file cannot be read, the main window shall say so in place of the shot data. This includes a file of the format version 4.0 or higher (SRS-X3F-013). | URS-UI-003 |
| SRS-UI-012 | During a run the main window shall show the progress of the run (SRS-JOB-022) as the number of its files that have a result ("4 of 14 done") and as a progress bar. | URS-UI-005 |
| SRS-UI-013 | During a run the file list and the conversion options shall not be changeable; the control to cancel shall be available. The language can be changed during a run as well (SRS-UI-017). | URS-BAT-005 |
| SRS-UI-014 | When the user closes the main window during a run, the application shall ask for confirmation; the two answers shall say what they do ("Cancel and close", "Keep converting"). When the user confirms, the application shall cancel the run and then close. | URS-BAT-005, URS-BAT-006 |
| SRS-UI-015 | All texts of the user interface shall be available in German and in English. | URS-UI-008 |
| SRS-UI-016 | As long as no language is stored in the settings, the language shall be German when the display language of Windows is German, otherwise English. | URS-UI-009 |
| SRS-UI-017 | The user shall be able to choose the language in the main window. The choice shall be stored and shall take effect at the next start of the application; the application shall say so when the language is changed. | URS-UI-010 |
| SRS-UI-018 | The user interface shall be built with WPF and shall use its Fluent theme with the standard controls. | URS-UI-011, URS-CON-002 |
| SRS-UI-019 | The user interface shall be shown in the light or the dark mode according to the app mode that is set in Windows. | URS-UI-012 |
| SRS-UI-020 | The application shall adapt to the display scaling of each monitor; texts and symbols shall be sharp at every scaling. | URS-UI-013 |
| SRS-UI-021 | The main window shall have a control that opens the help. | URS-UI-007 |
| SRS-UI-022 | The main window shall show the name of the application in its title bar and the version in the window. | URS-UI-001 |
| SRS-UI-023 | When a directory that the user adds with the directory dialog or by dragging cannot be read, nothing shall be added from it, and the application shall show a message that names the directory, with the message of Windows. The other files and directories that are dragged in together with it shall be added. When several paths of one action cannot be added, for this reason or for that of SRS-UI-043, there shall be one message for all of them after the other files have been added: it shall name the first five, each with its reason, and the number of the others. | URS-INP-004, URS-INP-006 |
| SRS-UI-024 | The main window shall lie completely inside the work area of its monitor (the screen without the taskbar) when it opens, and again after a change of the display scaling, the resolution or the work area. If the work area is smaller than the window, the window shall become smaller; all controls shall stay reachable, if necessary by scrolling. The user may move the window partly outside the screen. | URS-UI-013 |
| SRS-UI-025 | While the colour noise reduction is switched off, the option for the luminance noise reduction shall not be changeable and shall keep its value. | URS-IMG-015, URS-UI-002 |
| SRS-UI-026 | For the file whose shot data are shown (SRS-UI-009) the main window shall show the camera image as a preview: the whole image, undistorted and upright according to the rotation in the file header. A camera image whose colour space is `AdobeRGB` shall be converted to sRGB for the display. | URS-UI-016 |
| SRS-UI-027 | For the same file the main window shall show the histogram of section 3.14 in one diagram: the brightness as a filled area, red, green and blue as lines in these colours. Every stop shall have the same width. The heights shall be proportional to the number of pixels, and the highest class of the four curves shall fill the height of the diagram. A line shall mark the camera white. | URS-UI-017 |
| SRS-UI-028 | Below the histogram the main window shall show the share of the saturated pixels (SRS-HIS-005) as a percentage with two decimals. A share above 0 that would be rounded to 0 shall be shown as less than 0.01 %. | URS-UI-017 |
| SRS-UI-029 | Preview, shot data and histogram shall stand together in one area below the file list. Down to a window size of 760 x 620 device-independent pixels all three and at least three rows of the file list shall be visible before, during and after a run; preview and histogram may become smaller for this. | URS-UI-016, URS-UI-017 |
| SRS-UI-030 | Reading the camera image and computing the histogram shall not block the main window, also during a run. The shot data shall not wait for them. When the user goes quickly through the list, files that are selected only for a moment need not be read. When another file is selected or the selection is removed, work in progress for the previous file shall be stopped, and its result shall not be shown. | URS-UI-016, URS-UI-017 |
| SRS-UI-031 | When the camera image of the selected file cannot be read or decoded, the main window shall say so in place of the preview; when the histogram cannot be computed, in place of the histogram. One shall not depend on the other. When no file is selected, the main window shall show neither preview nor histogram. | URS-UI-016, URS-UI-017 |
| SRS-UI-032 | A row of the file list shall be 24 device-independent pixels high, without a gap to the next row. This holds for every result. | URS-UI-018 |
| SRS-UI-033 | The main window shall have a control that starts a run with the selected files. It shall be available when at least one file is selected and no run is in progress. | URS-BAT-010 |
| SRS-UI-034 | The main window shall have a control that starts a run with all files of the file list whose result is "failed" or "cancelled". It shall be available when there is such a file and no run is in progress. The run shall use the options as they are set at its start. | URS-BAT-011 |
| SRS-UI-035 | The main window shall have a control that opens the Windows Explorer with the DNG file of the selected file marked: for "converted" the file that was written (SRS-JOB-023), for "skipped" the existing target file. When several files are selected, the first one of SRS-UI-009 shall count. For a file without such a result the control shall not be available. When the DNG file no longer exists, its directory shall be opened; when that does not exist either, the application shall show a message that names it. | URS-UI-019 |
| SRS-UI-036 | Beside the target directory the main window shall have a control that opens it in the Windows Explorer. It shall be available when a target directory is set. When the directory does not exist, the application shall show a message that says so and shall not create it. | URS-UI-019 |
| SRS-UI-037 | A click on the preview, or a key when it has the focus, shall open a window of its own that shows the camera image as large as the window allows: the whole image, undistorted, upright and in sRGB as in SRS-UI-026, but not larger than its own pixels (for the actual size see SRS-UI-056). The size of the window shall be changeable; Esc shall close it. SRS-UI-020 and SRS-UI-024 apply to it as well. There shall be at most one such window, and it shall close with the main window. | URS-UI-020 |
| SRS-UI-038 | The window of SRS-UI-037 shall show the file that is selected in the main window and its name. The arrow keys left and right shall select the previous and the next file of the file list. Reading the image shall not block the application; when the image cannot be read, the window shall say so. | URS-UI-020 |
| SRS-UI-039 | The file list shall have a context menu with the commands of SRS-UI-033, SRS-UI-035 and SRS-UI-037 and the removal of the selected files, each available under the same conditions as its control. | URS-BAT-010, URS-UI-019, URS-UI-020 |
| SRS-UI-040 | The controls of SRS-UI-035 to SRS-UI-038 shall also be available during a run. | URS-UI-019, URS-UI-020 |
| SRS-UI-041 | Access to files and directories shall not block the main window, also when a network drive does not answer. This holds for adding files and directories, for reading the shot data of the selected file, for determining the target files at the start of a run, and for opening the Windows Explorer (SRS-UI-035, SRS-UI-036) including the check whether the DNG file and the directory exist. While files are being added or the Explorer is being opened, the mouse pointer shall show that the application is working. While the Explorer is being opened, the same command for the same path shall have no further effect. When a run is cancelled while the target files are being determined, it shall end without waiting for the drive. | URS-INP-004, URS-INP-006, URS-BAT-005, URS-UI-003, URS-UI-019 |
| SRS-UI-042 | While files are being added, it shall not be possible to start a run, so that no run leaves out files that are still to come. Further files can be added meanwhile. "Cancel" and emptying the file list shall end the adding; no file of it shall appear afterwards. With "Cancel" the files that are already in the list shall stay. | URS-INP-004, URS-BAT-001 |
| SRS-UI-043 | When a path that is dragged into the main window is found neither as a file nor as a directory, for example because its drive does not answer, the application shall show a message that names the path; for several paths see SRS-UI-023. A path with the extension `.x3f` shall be taken into the file list without this check. The other files and directories that are dragged in together with it shall be added. | URS-INP-004, URS-INP-006 |
| SRS-UI-044 | When the user signs out of Windows or Windows shuts down during a run, the application shall cancel the run without asking and close. It shall wait at most 3 seconds for the end of the conversions. | URS-BAT-005, URS-BAT-006 |
| SRS-UI-045 | The file list shall show during a run for each file of the run whether it waits or is being converted, and afterwards its result. Each of these states and each result shall have a symbol of its own beside the text, whose shape and not only its colour differs. A file that does not belong to the run shall keep what it shows. | URS-BAT-004, URS-BAT-013 |
| SRS-UI-046 | The empty file list shall say how files are added. While files or directories are dragged over the window, a frame around the file list shall show that they can be dropped. When no file is selected, a hint shall take the place of preview, shot data and histogram. While the histogram is being computed, the main window shall say so in its place. | URS-UI-021 |
| SRS-UI-047 | Each conversion option shall have a tooltip that explains it in one or two sentences, also while the option is locked. | URS-UI-021 |
| SRS-UI-048 | The columns of the file list shall together fill its width. When the width changes, the directory and the result shall share it. A width that the user has given to the name or to the directory shall stay; the result then takes the rest. | URS-UI-018 |
| SRS-UI-049 | These keys shall call commands: Ctrl+O add files, Ctrl+Shift+O add a directory, Del remove the selected files (in the file list), Esc cancel, F1 help. Each command of the main window that is a button with a name and each option shall have a letter that, together with Alt, calls or changes it; no letter shall occur twice; the choice of the language has none. A letter without Alt shall call nothing. Esc that is held down since it closed another window of the application shall not cancel. Tooltips shall name the keys. | URS-UI-021 |
| SRS-UI-050 | The button of the application in the taskbar shall show the progress during a run. At the end of a run it shall flash when the user works in another application. | URS-BAT-013 |
| SRS-UI-051 | During a run the main window shall show an estimate of the remaining time as soon as a file of the run has been converted or has failed. It shall be computed from the time since the start and the progress of the files that are not skipped, be renewed at most once per second and be rounded. | URS-BAT-013 |
| SRS-UI-052 | Messages and questions shall appear in a window of the application that lies over the main window and follows its language and its light or dark mode. In a question the answer that leaves everything as it is shall have the focus and shall be the one for Enter and Esc. | URS-UI-011, URS-UI-012 |
| SRS-UI-053 | The options shall stand in four groups: target, noise, colour and border. A command shall set them to the values of a fresh installation (SRS-UI-007); the target directory and the language shall stay. It shall be available when an option has another value and no run is in progress. | URS-UI-002 |
| SRS-UI-054 | The parts of the main window shall keep their place and their size when a run begins and when it ends. | URS-UI-011 |
| SRS-UI-055 | For a screen reader each control shall have a name, and each row of the file list the name of its file with the state or the result. Secondary text shall have a contrast of at least 4.5 : 1 to its background in the light and in the dark mode. A command that is not available shall be recognisable by its grey text and symbol. | URS-UI-021 |
| SRS-UI-056 | The window of SRS-UI-037 shall have controls for the previous and the next file, which are not available at the ends of the file list, and shall show the place of the file in the list ("3 of 14"). The user shall be able to choose between the whole image and the actual size, in which one pixel of the image is one pixel of the screen; then the visible part shall be movable with the mouse and with the keyboard. | URS-UI-020 |

### 3.9 Settings

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-SET-001 | The application shall store these settings: all conversion options of SRS-UI-006 including the target directory, the language, and the size and the place of the main window (SRS-SET-008). | URS-UI-006, URS-UI-010, URS-UI-014 |
| SRS-SET-002 | The file list shall not be stored. | URS-UI-014 |
| SRS-SET-003 | The settings shall be stored in a file in the application data directory of the Windows user (`%AppData%\Merrill Converter`). | URS-UI-006 |
| SRS-SET-004 | The settings shall be stored when they change and read at the start of the application. Only the changed setting shall be stored; the others shall stay as they are stored, also when another window of the application has changed them meanwhile. An interruption while the settings are being stored shall leave either the old or the new settings. | URS-UI-006 |
| SRS-SET-005 | When the settings file is missing or cannot be read, the application shall start with the values of a fresh installation. | URS-UI-006 |
| SRS-SET-006 | Neither installing a newer version nor uninstalling shall change or delete the settings file. | URS-INS-011 |
| SRS-SET-007 | When the settings cannot be stored, the changed setting shall stay in effect while the application runs, and the application shall show a message that says that the settings cannot be stored, with the message of Windows. While the failure persists with the same cause, the message shall not be shown again. | URS-UI-006 |
| SRS-SET-008 | When the main window closes, the application shall store its size, its place and whether it is maximised, and restore them at the next start. SRS-UI-024 shall hold then as well, also when the monitor of then is missing or has become smaller. An entry that is incomplete or cannot be right shall be ignored. When it cannot be stored, there shall be no message. | URS-UI-006, URS-UI-014 |

### 3.10 Help

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-HLP-001 | The help shall consist of HTML pages in German and in English that are installed with the application and need no access to the internet. | URS-UI-007, URS-UI-008, URS-UI-015 |
| SRS-HLP-002 | The help shall be opened in the default browser of the user, in the language of the user interface. | URS-UI-015 |
| SRS-HLP-003 | The help shall describe the operation of the application and the effect of each conversion option. | URS-UI-007 |
| SRS-HLP-004 | The help shall explain the SmartScreen warning that Windows shows when the unsigned MSI package is started. | URS-INS-007 |
| SRS-HLP-005 | The help shall name the place where the settings are stored. | URS-INS-011 |
| SRS-HLP-006 | The help shall state that the source code of the Kalpanika X3F Tools served as a template. | URS-LIC-005 |
| SRS-HLP-007 | The help shall state that an installed version has to be uninstalled before the application is installed for a different scope (current user or all users). | URS-INS-008 |
| SRS-HLP-008 | When the help page cannot be opened, the application shall show a message that names the help page. | URS-UI-015 |
| SRS-HLP-009 | From version 0.4.0 on the help shall describe with illustrations how the Foveon sensor of the Merrill cameras works and how it differs from a sensor with a Bayer filter, and shall point out that the DNG files, other than the X3F files, can be edited directly in Lightroom and Photoshop. | URS-UI-007 |

### 3.11 Installer

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-INS-001 | The application shall be delivered as one MSI package for x64. | URS-INS-001, URS-PLT-003 |
| SRS-INS-002 | The installer shall let the user choose between an installation for the current user, which shall need no administrator rights, and an installation for all users, which shall request administrator rights. The installation for the current user shall be preselected. | URS-INS-002 |
| SRS-INS-003 | The installer shall let the user choose the installation directory. It shall propose `%ProgramFiles%\Merrill Converter` for all users and `%LocalAppData%\Programs\Merrill Converter` for the current user. | URS-INS-003 |
| SRS-INS-004 | The installer shall offer the option to create a desktop icon; the option shall not be selected by default. | URS-INS-004 |
| SRS-INS-005 | The installer shall always create an entry in the start menu. | URS-INS-010 |
| SRS-INS-006 | The MSI package shall contain the .NET runtime that the application needs, so that no .NET installation is required on the computer. | URS-INS-005 |
| SRS-INS-007 | The MSI package shall not be signed. | URS-INS-006 |
| SRS-INS-008 | Installing an MSI package of a newer version shall remove the installed version of the same scope (current user or all users) and install the new one. An installed version of the other scope is not replaced. | URS-INS-008 |
| SRS-INS-009 | The installer shall refuse to install an older version over a newer one. | URS-INS-008 |
| SRS-INS-010 | The installer shall not check the version or the edition of Windows, so that the installation is possible on Windows 10 and on Windows 11 for Arm. | URS-PLT-002, URS-PLT-003 |
| SRS-INS-011 | The installer shall install the help pages and the licence files. | URS-UI-015, URS-LIC-003, URS-LIC-006 |
| SRS-INS-012 | The application shall be removable with the uninstall function of Windows. Uninstalling shall remove the installed files, the start menu entry and the desktop icon. | URS-INS-001, URS-INS-011 |
| SRS-INS-013 | The dialogs of the installer shall be in English. | URS-INS-001 |
| SRS-INS-014 | The installer shall remember the installation directory for its scope. When a version of the same scope is installed, the installer shall propose its directory in place of the directory of SRS-INS-003, and installing a newer version (SRS-INS-008) shall install it into that directory. A directory that is given on the command line or chosen in the dialog shall take precedence. | URS-INS-003, URS-INS-008 |
| SRS-INS-015 | At an installation, also of a newer version, the dialogs of the installer shall show the licence terms of the files excepted in SRS-GEN-012, with the names of the files, before the user chooses anything. The installer shall continue only when the user has accepted the terms; they shall not be accepted beforehand. A silent installation shows no dialogs and does not ask. The headings that the page adds to the terms shall be numbered from 1 on; the wording and the numbering of the terms themselves shall not be changed. | URS-INS-012 |

### 3.12 Platform, licence and constraints

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-GEN-001 | The application shall run on Windows 11, x64. | URS-PLT-001 |
| SRS-GEN-002 | The application shall not access the internet. | URS-PLT-004 |
| SRS-GEN-003 | The application shall be written in C# for .NET 10. | URS-CON-001 |
| SRS-GEN-004 | The installer shall be built with the WiX Toolset. | URS-CON-003 |
| SRS-GEN-005 | Automated tests shall be written with xUnit. | URS-CON-004 |
| SRS-GEN-006 | The conversion library shall be an assembly of its own that contains the X3F decoder, the processing of the image data, the colour profile and the DNG writer. It shall not reference the user interface. | URS-CON-005 |
| SRS-GEN-007 | The conversion library shall not use any programming interface that exists only on Windows. | URS-CON-009 |
| SRS-GEN-008 | The software shall not contain the Adobe DNG SDK, OpenCV or any library or program of the Kalpanika X3F Tools. | URS-CON-006, URS-CON-007, URS-LIC-004 |
| SRS-GEN-009 | The colour noise reduction shall be implemented in C# in the conversion library. | URS-CON-007 |
| SRS-GEN-010 | The product code shall be written anew; the code of the folder `Prototype/` shall not be taken over as its basis. | URS-CON-010 |
| SRS-GEN-011 | The repository shall contain the licence text of Apache-2.0 as the licence of the Merrill Converter, with the exception of the images (SRS-ART-016). | URS-LIC-001 |
| SRS-GEN-012 | A third-party component shall be used only when its licence is compatible with Apache-2.0. Excepted are the files of the .NET runtime that Microsoft provides under the .NET Library License or the Windows SDK License; they shall be delivered unmodified. | URS-LIC-002 |
| SRS-GEN-013 | The licence files shall list every third-party component with its copyright notice and licence text. | URS-LIC-003 |
| SRS-GEN-014 | The licence files shall contain the copyright notice and the licence text of the Kalpanika X3F Tools. | URS-LIC-006 |
| SRS-GEN-015 | The README of the repository shall state that the source code of the Kalpanika X3F Tools served as a template. | URS-LIC-005 |
| SRS-GEN-016 | The README of the repository shall explain the SmartScreen warning and how to install nevertheless, and shall state that an installed version has to be uninstalled before the application is installed for a different scope. | URS-INS-009, URS-INS-008 |
| SRS-GEN-017 | The architecture documentation shall state that the source code of the Kalpanika X3F Tools served as a template. | URS-LIC-005 |
| SRS-GEN-018 | The time that the conversion of each file of the acceptance test set takes shall be measured and recorded in the test documentation, together with the computer used. | URS-BAT-007 |
| SRS-GEN-019 | The colour noise reduction shall take less time per file than in the prototype, measured on the same computer with the same files, one conversion at a time. The prototype needs 5.7 to 7.3 seconds per file in full resolution on a computer with 4 processor cores. | URS-BAT-008 |
| SRS-GEN-020 | A notice on warranty and liability, `DISCLAIMER.txt`, shall belong to the licence files (SRS-INS-011). It shall state that the application was developed, checked and tested to the best of the author's knowledge and belief without this being a guarantee, shall exclude warranty and liability to the extent permitted by applicable law, and shall name the cases in which liability is mandatory. It shall not change the Apache License. The licence page of the installer (SRS-INS-015) and the help, in both languages, shall contain the notice; the README shall summarise it. | URS-LIC-007 |

### 3.13 Logo, icon and splash screen

The splash image is the image that the splash screen shows.

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-ART-001 | The application shall have a logo and an icon that show the same motif. The motif shall stand for the conversion of the raw files of a camera and shall contain an element of photography, for example a lens, an aperture or a camera. | URS-ART-001, URS-ART-003 |
| SRS-ART-002 | The splash image shall symbolise the purpose of the application, the conversion of the raw files of a camera into another raw format, and shall contain an element of photography. | URS-ART-002, URS-ART-003 |
| SRS-ART-003 | At its start the application shall show the splash screen: a window without title bar and frame, centred on the primary monitor, that shows the splash image. | URS-ART-002 |
| SRS-ART-004 | The splash screen shall show the name "Merrill Converter" and the version of the application (SRS-UI-022) as text that the application draws over the splash image. The text shall not be part of the image file. | URS-ART-005 |
| SRS-ART-005 | The splash screen shall stay visible for at least 2 seconds and until the main window is ready. It shall then close by itself, and the main window shall appear. | URS-ART-006 |
| SRS-ART-006 | The splash screen shall need no action of the user and shall offer none. | URS-ART-002 |
| SRS-ART-007 | The icon shall be an ICO file that contains the motif at least in the sizes 16, 24, 32, 48 and 256 pixels. The motif shall be recognisable in the size of 16 pixels; for the small sizes a simplified drawing of the same motif may be used. | URS-ART-001, URS-ART-011 |
| SRS-ART-008 | The icon shall be the icon of the program file, of the main window and its button in the taskbar, of the start menu entry, of the desktop icon and of the entry in the list of installed apps of Windows. | URS-ART-007 |
| SRS-ART-009 | The main window shall show the logo, as the icon of the application, beside the name in its title bar. | URS-ART-008 |
| SRS-ART-010 | Every help page shall show the logo in its head. | URS-ART-008 |
| SRS-ART-011 | The dialogs of the installer shall show the logo. The welcome and the closing dialogs shall show it as part of an image of a packaging of the software that bears the name "Merrill Converter". | URS-ART-008 |
| SRS-ART-012 | Logo and icon shall show the motif on a light tile with rounded corners, so that it is recognisable on the light and on the dark background of the main window and of Windows. The tile shall be cut out of the light background of the generated image. | URS-ART-011 |
| SRS-ART-013 | The motifs of logo, icon, splash image and the packaging in the installer shall be generated with Higgsfield. After the generation only changes that leave the motif as it is are permitted: scaling, cropping, removal of the background, placing of the image or a section of it on a plain single-coloured area where an image of a fixed size is needed (the dialog images of the installer), and conversion of the file format. | URS-ART-004 |
| SRS-ART-014 | The repository shall contain the images as Higgsfield delivered them and a record of the model, the prompt and the date of each. | URS-ART-004 |
| SRS-ART-015 | The images shall not contain names, logos or trademarks of third parties, in particular not of Sigma, Foveon or Adobe, and shall not depict a recognisable product. | URS-ART-010 |
| SRS-ART-016 | The images shall be published under licence terms of their own, `LICENSE-IMAGES.txt`, which belong to the licence files (SRS-INS-011). The terms shall permit the use and distribution of the images as part of the Merrill Converter, also of a modified version, and shall exclude their use for the training of models of artificial intelligence. README, third-party notices and help shall state that Apache-2.0 does not apply to the images. The result of the check of the terms of use of Higgsfield shall be recorded with the images. | URS-ART-009 |
| SRS-ART-017 | The application shall contain the splash image as the unchanged file that Higgsfield delivered, with the marks of origin embedded in it, and shall scale the image only when it shows it. | URS-ART-009 |

### 3.14 Histogram

The histogram describes the raw data of a file for the display in the main
window. It is not part of the conversion and has no effect on the DNG.

| ID | Requirement | URS |
|----|-------------|-----|
| SRS-HIS-001 | The conversion library shall compute the histogram from the pixels of the active area, from the layer values as decoded, after the saturated pixels have been set to the white level (SRS-PRC-009, SRS-PRC-010). No other step of section 3.2 shall be applied, and the conversion options shall have no effect. | URS-UI-017 |
| SRS-HIS-002 | For each pixel four values shall be computed from its white-balanced layer values: the brightness, and red, green and blue in linear sRGB, computed with `M` without the matrix of SRS-COL-004 and the matrix from XYZ to sRGB. Each value shall be multiplied by the ISO scaling and divided by 0.6, so that the camera white has the value 1. | URS-UI-017 |
| SRS-HIS-003 | Each of the four values shall be counted in 110 classes, each a tenth of a stop wide, from 8 stops below to 3 stops above the camera white. A value outside this range shall not be counted. | URS-UI-017 |
| SRS-HIS-004 | When one of the data that SRS-X3F-009 names is missing or cannot be interpreted, or when the file cannot be read, the library shall report that there is no histogram, with the cause. A missing ISO value shall count as an ISO scaling of 1 (SRS-COL-005). | URS-UI-017 |
| SRS-HIS-005 | The library shall compute the share of the saturated pixels: the number of pixels of the active area of which at least one layer value has reached the white level after SRS-PRC-009 and SRS-PRC-010, divided by the number of pixels of the active area. | URS-UI-017 |

## 4. Verification

How each requirement is verified is defined in the test concept (URS-ACC-007).
The acceptance criteria for the DNG are those of section 5 of the URS.

## 5. Traceability

Every requirement of URS sections 3.1 to 3.11 and the SRS requirements that fulfil it.

| URS | SRS |
|-----|-----|
| URS-INP-001 | SRS-X3F-001, SRS-X3F-002, SRS-X3F-004, SRS-X3F-005, SRS-X3F-006, SRS-X3F-007, SRS-X3F-011, SRS-X3F-016, SRS-COL-001 |
| URS-INP-002 | SRS-X3F-004, SRS-X3F-005, SRS-COL-001 |
| URS-INP-003 | SRS-X3F-008 |
| URS-INP-004 | SRS-JOB-001, SRS-JOB-003, SRS-UI-002, SRS-UI-003, SRS-UI-023, SRS-UI-041, SRS-UI-042, SRS-UI-043 |
| URS-INP-005 | SRS-JOB-001, SRS-UI-007 |
| URS-INP-006 | SRS-UI-002, SRS-UI-023, SRS-UI-041, SRS-UI-043 |
| URS-INP-007 | SRS-X3F-012 |
| URS-INP-008 | SRS-JOB-002 |
| URS-OUT-001 | SRS-DNG-001, SRS-DNG-003, SRS-DNG-011 |
| URS-OUT-002 | SRS-JOB-005, SRS-JOB-006, SRS-JOB-008, SRS-UI-008 |
| URS-OUT-003 | SRS-JOB-004, SRS-UI-007, SRS-UI-008 |
| URS-OUT-004 | SRS-JOB-009 |
| URS-OUT-005 | SRS-JOB-006, SRS-JOB-008 |
| URS-OUT-006 | SRS-JOB-010, SRS-UI-007 |
| URS-OUT-007 | SRS-X3F-007, SRS-DNG-002 |
| URS-OUT-008 | SRS-DNG-005, SRS-DNG-006 |
| URS-OUT-009 | SRS-JOB-006, SRS-JOB-007 |
| URS-OUT-010 | SRS-JOB-005 |
| URS-OUT-011 | SRS-JOB-011 |
| URS-OUT-012 | SRS-JOB-010 |
| URS-IMG-001 | SRS-PRC-001, SRS-PRC-002, SRS-PRC-003, SRS-COL-012, SRS-DNG-004, SRS-DNG-008 |
| URS-IMG-002 | SRS-COL-002, SRS-COL-006, SRS-COL-009 |
| URS-IMG-003 | SRS-COL-003, SRS-COL-007, SRS-COL-008, SRS-COL-009, SRS-COL-013, SRS-COL-014 |
| URS-IMG-004 | SRS-COL-005, SRS-COL-010, SRS-COL-011 |
| URS-IMG-005 | SRS-PRC-004, SRS-PRC-005 |
| URS-IMG-006 | SRS-PRC-006, SRS-PRC-007, SRS-PRC-008, SRS-UI-007 |
| URS-IMG-007 | SRS-PRC-006, SRS-PRC-027 |
| URS-IMG-008 | SRS-PRC-011, SRS-PRC-012, SRS-PRC-013, SRS-PRC-014, SRS-PRC-015, SRS-DNG-007 |
| URS-IMG-009 | SRS-PRC-016, SRS-PRC-017, SRS-DNG-007, SRS-UI-007 |
| URS-IMG-010 | SRS-PRC-019, SRS-PRC-020, SRS-PRC-021, SRS-PRC-024, SRS-UI-007 |
| URS-IMG-011 | SRS-PRC-009, SRS-PRC-010 |
| URS-IMG-012 | SRS-COL-004, SRS-COL-018, SRS-UI-007 |
| URS-IMG-013 | SRS-PRC-022, SRS-PRC-023, SRS-PRC-024, SRS-UI-007 |
| URS-IMG-014 | SRS-X3F-010, SRS-PRC-018, SRS-JOB-019, SRS-UI-004 |
| URS-IMG-015 | SRS-PRC-025, SRS-PRC-026, SRS-PRC-027, SRS-UI-007, SRS-UI-025 |
| URS-IMG-016 | SRS-COL-014 |
| URS-IMG-017 | SRS-COL-015, SRS-COL-016, SRS-COL-017, SRS-COL-022, SRS-PRV-015, SRS-UI-007 |
| URS-IMG-018 | SRS-COL-013, SRS-COL-019, SRS-COL-020, SRS-COL-021, SRS-COL-022 |
| URS-MET-001 | SRS-DNG-009, SRS-MET-001, SRS-MET-002, SRS-MET-003, SRS-MET-004, SRS-MET-005 |
| URS-MET-002 | SRS-MET-006 |
| URS-MET-003 | SRS-DNG-010, SRS-PRV-010 |
| URS-MET-004 | SRS-PRV-001, SRS-PRV-002, SRS-PRV-003, SRS-PRV-005, SRS-PRV-010 |
| URS-MET-005 | SRS-PRV-002, SRS-PRV-004, SRS-PRV-005, SRS-PRV-010, SRS-PRV-011, SRS-PRV-012 |
| URS-MET-006 | SRS-PRV-006 |
| URS-MET-007 | SRS-PRV-007, SRS-PRV-008, SRS-PRV-009, SRS-PRV-014, SRS-PRV-015, SRS-PRV-016 |
| URS-BAT-001 | SRS-JOB-013, SRS-UI-042 |
| URS-BAT-002 | SRS-JOB-014 |
| URS-BAT-003 | SRS-X3F-001, SRS-X3F-003, SRS-X3F-005, SRS-X3F-009, SRS-X3F-014, SRS-X3F-016, SRS-X3F-017, SRS-JOB-015 |
| URS-BAT-004 | SRS-X3F-009, SRS-X3F-010, SRS-X3F-014, SRS-PRC-014, SRS-COL-004, SRS-COL-005, SRS-JOB-018, SRS-JOB-019, SRS-JOB-020, SRS-UI-004, SRS-UI-005, SRS-UI-045 |
| URS-BAT-005 | SRS-JOB-012, SRS-JOB-017, SRS-UI-013, SRS-UI-014, SRS-UI-041, SRS-UI-044 |
| URS-BAT-006 | SRS-JOB-012, SRS-JOB-017, SRS-UI-014, SRS-UI-044 |
| URS-BAT-007 | SRS-GEN-018 |
| URS-BAT-008 | SRS-GEN-019 |
| URS-BAT-009 | SRS-JOB-015, SRS-JOB-016 |
| URS-BAT-010 | SRS-JOB-013, SRS-UI-033, SRS-UI-039 |
| URS-BAT-011 | SRS-JOB-013, SRS-UI-034 |
| URS-BAT-012 | SRS-JOB-024 |
| URS-BAT-013 | SRS-JOB-025, SRS-UI-045, SRS-UI-050, SRS-UI-051 |
| URS-UI-001 | SRS-UI-001, SRS-UI-022 |
| URS-UI-002 | SRS-UI-001, SRS-UI-006, SRS-UI-025, SRS-UI-053 |
| URS-UI-003 | SRS-X3F-013, SRS-UI-001, SRS-UI-009, SRS-UI-011, SRS-UI-041 |
| URS-UI-004 | SRS-UI-010 |
| URS-UI-005 | SRS-JOB-021, SRS-JOB-022, SRS-UI-012 |
| URS-UI-006 | SRS-SET-001, SRS-SET-003, SRS-SET-004, SRS-SET-005, SRS-SET-007, SRS-SET-008 |
| URS-UI-007 | SRS-UI-021, SRS-HLP-001, SRS-HLP-003, SRS-HLP-009 |
| URS-UI-008 | SRS-JOB-020, SRS-UI-015, SRS-HLP-001 |
| URS-UI-009 | SRS-UI-016 |
| URS-UI-010 | SRS-UI-017, SRS-SET-001 |
| URS-UI-011 | SRS-UI-018, SRS-UI-052, SRS-UI-054 |
| URS-UI-012 | SRS-UI-019, SRS-UI-052 |
| URS-UI-013 | SRS-UI-020, SRS-UI-024 |
| URS-UI-014 | SRS-SET-001, SRS-SET-002, SRS-SET-008 |
| URS-UI-015 | SRS-HLP-001, SRS-HLP-002, SRS-HLP-008, SRS-INS-011 |
| URS-UI-016 | SRS-X3F-015, SRS-UI-001, SRS-UI-026, SRS-UI-029, SRS-UI-030, SRS-UI-031 |
| URS-UI-017 | SRS-HIS-001, SRS-HIS-002, SRS-HIS-003, SRS-HIS-004, SRS-HIS-005, SRS-UI-001, SRS-UI-027, SRS-UI-028, SRS-UI-029, SRS-UI-030, SRS-UI-031 |
| URS-UI-018 | SRS-UI-032, SRS-UI-048 |
| URS-UI-019 | SRS-JOB-023, SRS-UI-035, SRS-UI-036, SRS-UI-039, SRS-UI-040, SRS-UI-041 |
| URS-UI-020 | SRS-UI-037, SRS-UI-038, SRS-UI-039, SRS-UI-040, SRS-UI-056 |
| URS-UI-021 | SRS-UI-046, SRS-UI-047, SRS-UI-049, SRS-UI-055 |
| URS-INS-001 | SRS-INS-001, SRS-INS-012, SRS-INS-013 |
| URS-INS-002 | SRS-INS-002 |
| URS-INS-003 | SRS-INS-003, SRS-INS-014 |
| URS-INS-004 | SRS-INS-004 |
| URS-INS-005 | SRS-INS-006 |
| URS-INS-006 | SRS-INS-007 |
| URS-INS-007 | SRS-HLP-004 |
| URS-INS-008 | SRS-HLP-007, SRS-INS-008, SRS-INS-009, SRS-INS-014, SRS-GEN-016 |
| URS-INS-009 | SRS-GEN-016 |
| URS-INS-010 | SRS-INS-005 |
| URS-INS-011 | SRS-SET-006, SRS-HLP-005, SRS-INS-012 |
| URS-INS-012 | SRS-INS-015 |
| URS-PLT-001 | SRS-GEN-001 |
| URS-PLT-002 | SRS-INS-010 |
| URS-PLT-003 | SRS-INS-001, SRS-INS-010 |
| URS-PLT-004 | SRS-GEN-002 |
| URS-LIC-001 | SRS-GEN-011 |
| URS-LIC-002 | SRS-GEN-012 |
| URS-LIC-003 | SRS-INS-011, SRS-GEN-013 |
| URS-LIC-004 | SRS-GEN-008 |
| URS-LIC-005 | SRS-HLP-006, SRS-GEN-015, SRS-GEN-017 |
| URS-LIC-006 | SRS-INS-011, SRS-GEN-014 |
| URS-LIC-007 | SRS-GEN-020 |
| URS-CON-001 | SRS-GEN-003 |
| URS-CON-002 | SRS-UI-018 |
| URS-CON-003 | SRS-GEN-004 |
| URS-CON-004 | SRS-GEN-005 |
| URS-CON-005 | SRS-GEN-006 |
| URS-CON-006 | SRS-GEN-008 |
| URS-CON-007 | SRS-GEN-008, SRS-GEN-009 |
| URS-CON-008 | SRS-DNG-005 |
| URS-CON-009 | SRS-PRV-013, SRS-GEN-007 |
| URS-CON-010 | SRS-GEN-010 |
| URS-ART-001 | SRS-ART-001, SRS-ART-007 |
| URS-ART-002 | SRS-ART-002, SRS-ART-003, SRS-ART-006 |
| URS-ART-003 | SRS-ART-001, SRS-ART-002 |
| URS-ART-004 | SRS-ART-013, SRS-ART-014 |
| URS-ART-005 | SRS-ART-004 |
| URS-ART-006 | SRS-ART-005 |
| URS-ART-007 | SRS-ART-008 |
| URS-ART-008 | SRS-ART-009, SRS-ART-010, SRS-ART-011 |
| URS-ART-009 | SRS-ART-016, SRS-ART-017 |
| URS-ART-010 | SRS-ART-015 |
| URS-ART-011 | SRS-ART-007, SRS-ART-012 |

## 6. Details settled in this document

### 6.1 Confirmed by the project owner

These requirements settle a detail that the URS does not state. The project
owner has decided them; the decisions are recorded in section 8 of the
concept.

| Decision | Detail | Requirements |
|----------|--------|--------------|
| OP-90 | A supported camera is recognised by the data format of the file, not by the name of the camera | SRS-X3F-005 |
| OP-91 | When camera data for a single step are missing, the file is converted without the step and the result carries a note; missing basic data make the file fail | SRS-X3F-009, SRS-X3F-010 |
| OP-92 | Format versions below 4.0 other than 2.3 and 3.0 are processed without warranty | SRS-X3F-004 |
| OP-93 | The results of a run are shown in the file list, with a count per result; no log window, no log file | SRS-UI-004, SRS-UI-005 |
| OP-94 | The option to include subdirectories acts when a directory is added | SRS-JOB-001 |
| OP-95 | The progress also shows the progress within a file | SRS-JOB-021, SRS-JOB-022 |
| OP-96 | A change of the language takes effect at the next start | SRS-UI-017 |
| OP-97 | The dialogs of the installer are in English only | SRS-INS-013 |
| OP-98 | An update replaces only an installation of the same scope; for another scope the installed version is uninstalled first | SRS-INS-008, SRS-HLP-007, SRS-GEN-016 |
| OP-99 | Of several files with the same target file, the later one in the file list is "the second" | SRS-JOB-011 |
| OP-100 | Operation: files can be removed and the list emptied, a file is listed once; file list and options are locked during a run, closing the window asks and cancels; files of a drive root go directly into the target directory; "exposure" means exposure time and aperture, a zoom lens is shown as "17-50 mm F2.8", the window shows name and version, the help describes operation and options | SRS-JOB-003, SRS-JOB-007, SRS-UI-003, SRS-UI-009, SRS-UI-010, SRS-UI-013, SRS-UI-014, SRS-UI-022, SRS-HLP-003 |
| OP-101 | Technical details: place of the settings and start values when they cannot be read; missing target directories are created, a DNG appears only when complete and no partly written file remains; causes and notes in the language of the user interface; proposed installation folder, refusal of a downgrade, extent of uninstalling, name and version in the `Software` field | SRS-SET-003, SRS-SET-005, SRS-JOB-008, SRS-JOB-012, SRS-JOB-016, SRS-JOB-020, SRS-INS-003, SRS-INS-009, SRS-INS-012, SRS-DNG-011 |
| OP-109 | The application has a logo, an icon and a splash screen; all images are created with Higgsfield and refer to the technical purpose and to photography | SRS-ART-001, SRS-ART-002, SRS-ART-003, SRS-ART-013 |
| OP-110 | The splash screen shows the image with name and version as text of the application | SRS-ART-004 |
| OP-111 | The splash screen is visible for at least 2 seconds | SRS-ART-005 |
| OP-112 | The logo appears in the title bar of the main window (OP-197), on the help pages and in the dialogs of the installer | SRS-ART-008, SRS-ART-009, SRS-ART-010, SRS-ART-011 |
| OP-114 | The motifs: for logo and icon an aperture with three stacked layers in blue, green and red in its opening; for the splash image a lens whose light passes three layers and becomes a photograph | SRS-ART-001, SRS-ART-002 |
| OP-115 | Logo and icon keep a light tile, so that they are recognisable on a dark background | SRS-ART-012 |
| OP-116 | The images: form of the splash screen (without title bar and frame, centred on the primary monitor, without any control); sizes in the icon file, the motif recognisable in the size of 16 pixels, and a simplified drawing of the motif for the small sizes; permitted changes after the generation; record of model, prompt and date in the repository; no names, logos, trademarks or recognisable products of third parties | SRS-ART-003, SRS-ART-006, SRS-ART-007, SRS-ART-013, SRS-ART-014, SRS-ART-015 |
| OP-117 | The two limits for the number of conversions at the same time | SRS-JOB-014 |
| OP-118 | The settings are stored when they change and read at the start; a message takes the place of shot data that cannot be read | SRS-SET-004, SRS-UI-011 |
| OP-123 | Faulty content of an X3F file: a directory of the sections that cannot be read counts as a file header that cannot be interpreted; a property list that cannot be interpreted counts as empty and does not make the file fail; a file without a raw image gets the cause "raw image missing", a file with a raw image only in another format "camera not supported" | SRS-X3F-005, SRS-X3F-009, SRS-X3F-011 |
| OP-124 | The shot data of a file of the format version 4.0 or higher are not read; the main window shows its message in their place | SRS-X3F-013, SRS-UI-011 |
| OP-126 | A source file that cannot be opened or read fails with a cause of its own, "source file not readable"; the message of Windows is added as for a failure to write | SRS-X3F-014, SRS-JOB-020 |
| OP-128 | The installer preselects the installation for the current user | SRS-INS-002 |
| OP-129 | For the dialog images of the installer, which have a fixed size, the logo may be placed on a plain single-coloured area | SRS-ART-013 |
| OP-131 | An update keeps the installation directory of the installed version; a directory given on the command line or chosen in the dialog takes precedence | SRS-INS-014 |
| OP-132 | Three failures of the user interface give a message and the application goes on: settings that cannot be stored (the change stays in effect, one message per cause), a directory that cannot be read (nothing is added from it), a help page that cannot be opened | SRS-SET-007, SRS-UI-023, SRS-HLP-008 |
| OP-133 | Hidden and system files and directories and subdirectories without the right of access are passed over without notice when a directory is added | SRS-JOB-001 |
| OP-135 | The standard deviation of the black level for the colour noise reduction is measured on the layer values as read from the file, before the defective pixels are replaced | SRS-PRC-006 (appendix B, step 1) |
| OP-136 | `OriginalRawFileName` is written as ASCII when the name has ASCII characters only, otherwise in UTF-8 | SRS-MET-005 |
| OP-138 | A border correction table with fewer than 2 points in one direction counts as incomplete; the file is converted without the border correction | SRS-PRC-014 |
| OP-139 | A shot data value that is not a valid number or does not fit the number format of its field leaves out only this field | SRS-MET-001 |
| OP-140 | The black level is measured in the areas that are present; the file fails only when all three are missing or lie outside the image | SRS-PRC-001 |
| OP-141 | Without border correction tables the result carries only the note "border correction not available" | SRS-PRC-014 |
| OP-142 | The `Software` field holds name and version separated by a space | SRS-DNG-011 |
| OP-143 | With several files selected, the shot data of the first selected file are shown | SRS-UI-009 |
| OP-144 | The language can be changed during a run | SRS-UI-013 |
| OP-146 | The images are published under licence terms of their own, which exclude the training of models of artificial intelligence; Apache-2.0 does not apply to them (replaces OP-113) | SRS-GEN-011, SRS-ART-016 |
| OP-147 | The splash image is delivered as the unchanged file of Higgsfield, so that its marks of origin are kept | SRS-ART-017 |
| OP-150 | The files of the .NET runtime that Microsoft provides under the .NET Library License or the Windows SDK License are delivered as an exception to the compatibility with Apache-2.0 | SRS-GEN-012, SRS-GEN-013 |
| OP-151 | The installer shows the licence terms of these files and asks for agreement | SRS-INS-015 |
| OP-153 | The result of a skipped file names the directory of the existing target file | SRS-UI-004 |
| OP-154 | The main window opens completely inside the work area of the monitor and becomes smaller if necessary | SRS-UI-024 |
| OP-156 | The luminance noise is reduced by an option of its own, which is on in a fresh installation and acts only together with the colour noise reduction; switched off, the layer values are those of version 0.1.0 (replaces OP-43) | SRS-PRC-025, SRS-PRC-027, SRS-UI-006, SRS-UI-007 |
| OP-157 | The shares of the three layers are fixed: 15 % for the first, 30 % for the second and 55 % for the third layer | SRS-PRC-025, SRS-PRC-026 |
| OP-159 | The main window shows the camera image as a preview; preview, shot data and histogram stand side by side below the file list | SRS-X3F-015, SRS-UI-026, SRS-UI-029 |
| OP-160 | The histogram is computed from the raw data and shows brightness, red, green and blue after white balance and colour conversion; in addition the share of the saturated pixels | SRS-HIS-001, SRS-HIS-002, SRS-HIS-005, SRS-UI-027, SRS-UI-028 |
| OP-161 | A row of the file list is 24 device-independent pixels high; since OP-197 that of a skipped file as well | SRS-UI-032 |
| OP-163 | The colour matrix of a shot in Adobe RGB leads to Adobe RGB; the application treated it as a matrix to sRGB. Corrected in version 0.2.0 | SRS-COL-014, SRS-HIS-002 |
| OP-165 | Cyan and blue tones are brought closer to the camera image by an option of its own, which is off in a fresh installation (on from version 0.3.0, OP-171); the shift is a fixed hue table in the colour profile | SRS-COL-015, SRS-COL-016, SRS-COL-017, SRS-UI-006, SRS-UI-007 |
| OP-158 | While the colour noise reduction is switched off, the option for the luminance noise reduction is locked and keeps its value; after an update from version 0.1.0 it is on | SRS-UI-025, SRS-UI-007 |
| OP-162 | Range of the histogram, smallest window size at which everything is visible, display during a run, messages in place of preview and histogram | SRS-HIS-003, SRS-UI-029, SRS-UI-030, SRS-UI-031 |
| OP-166 | Values of the hue table; effect on the preview images; off after an update from version 0.1.0 (for version 0.3.0 see OP-173) | SRS-COL-016, SRS-PRV-015, SRS-UI-007 |
| OP-171 | From version 0.3.0 on the blue tone adjustment is on in a fresh installation | SRS-UI-007 |
| OP-173 | After an update to version 0.3.0 a stored value of the blue tone adjustment stays as it is; without a stored value, as after an update from version 0.1.0, the option is on | SRS-UI-007, SRS-SET-005, SRS-SET-006 |
| OP-174 | Convert only the selected files, repeat failed and cancelled files, open the directory of a DNG file and the target directory, large preview | SRS-JOB-013, SRS-JOB-023, SRS-UI-005, SRS-UI-033 to SRS-UI-040 |
| OP-164 | From version 0.4.0 on the colour mode is the one that the shot data name | SRS-COL-018 |
| OP-175 | From version 0.4.0 on the DNG contains four colour profiles; the two switches choose the main profile; names of the profiles | SRS-COL-004, SRS-COL-013, SRS-COL-015, SRS-COL-017, SRS-COL-019, SRS-COL-020, SRS-COL-021 |
| OP-167 | From version 0.4.0 on the tone curve of the preview images keeps the hue | SRS-PRV-007, SRS-PRV-016 |
| OP-178 | From version 0.4.0 on access to files and directories does not block the main window; no run starts while files are being added | SRS-UI-041, SRS-UI-042 |
| OP-179 | From version 0.4.0 on the headings of the licence page of the installer are numbered from 1 on; the wording of the licences stays | SRS-INS-015 |
| OP-181 | Corrections after the review of version 0.4.0: rule for existing target files up to the end of the conversion, message for a dragged path that is not found, "Cancel" ends the adding of files, unusable matrix of the colour mode | SRS-JOB-010, SRS-UI-042, SRS-UI-043, SRS-COL-004, SRS-COL-019 |
| OP-183 | From version 0.4.0 on the blue tone adjustment acts only on shots in the colour mode Neutral; for the others the main profile is one without it | SRS-COL-017, SRS-COL-019, SRS-COL-022, SRS-PRV-007, SRS-PRV-015 |
| OP-185 | The help describes the Foveon sensor and the use of the DNG files in Lightroom and Photoshop | SRS-HLP-009 |
| OP-187 | The welcome and the closing dialogs of the installer show an image of a packaging of the software, generated with Higgsfield | SRS-ART-011, SRS-ART-013 |
| OP-188 | The licence of the images names the image of the packaging in the installer and its origin | SRS-ART-016 |
| OP-189 | Notice on warranty and liability beside the unchanged Apache License | SRS-GEN-020 |
| OP-191 | Camera data whose entries do not fill them exactly are damaged; the file fails | SRS-X3F-016 |
| OP-192 | Calibration sets whose weights do not add up to 1 give no border correction | SRS-PRC-014 |
| OP-193 | No sleep during a run; at the end of the Windows session a run is cancelled without a question; temporary files that remain after a power failure are explained in the help and not deleted | SRS-JOB-024, SRS-UI-044, SRS-HLP-003 |
| OP-194 | Only the changed setting is stored, and the settings file is replaced as a whole | SRS-SET-004 |
| OP-195 | One message for all paths of an action that cannot be added; links to other directories are not followed | SRS-JOB-001, SRS-UI-023, SRS-UI-043 |
| OP-196 | `AEMODE` `A` is the centre-weighted average metering | SRS-MET-002 |
| OP-197 | The user interface is made after the released draft: states with symbols, remaining time, groups and explanations of the options, keys, message window, large preview with actual size, size and place of the window | SRS-JOB-025, SRS-UI-004, SRS-UI-012, SRS-UI-014, SRS-UI-022, SRS-UI-032, SRS-UI-045 to SRS-UI-056, SRS-SET-001, SRS-SET-008, SRS-ART-009 |

### 6.2 Taken over from the prototype

These details are the behaviour of the feasibility prototype with which the
results in section 11 of the concept were measured. They are not decisions of
the project owner.

| Requirement | Detail |
|-------------|--------|
| SRS-X3F-005 | Besides the Merrill raw format, which all 22 test files use, the format `0x0003001E` is accepted. Which format the Sigma SD1 writes is not known. If older cameras write the same formats, their files cannot be told apart by the format and are processed without warranty |
| SRS-X3F-011 | A missing list of defective or saturated pixels counts as empty, without a note |
| SRS-COL-001 | "Daylight" is read as "Sunlight" |
| SRS-COL-002 | A missing gain factor counts as 1, without a note |
| SRS-PRC-010 | The limit of 90 % for pixels listed as saturated |
| SRS-PRC-012 | The focal length of 30 mm when it is missing and the shortest focus distances per lens |
| SRS-DNG-010 | Orientation 1 for a rotation other than 90, 180 or 270 degrees |
| SRS-MET-001, table 1 | `SHUTTER` and `APERTURE` are used when `SH_DESC` and `AP_DESC` are not present |
| Appendix B | The second pass is left out when width or height of the active area cannot be divided by 4 |

## Appendix A: Tone curve of the camera image

The curve has 50 points. Input is the white-balanced layer value multiplied by
the ISO scaling and divided by the camera white; output is the value of the
camera image, decoded with the sRGB curve. Both are linear and range from 0 to
1. The points are written into `ProfileToneCurve` as pairs of input and
output, in this order.

| Input | Output | Input | Output | Input | Output | Input | Output | Input | Output |
|-------|--------|-------|--------|-------|--------|-------|--------|-------|--------|
| 0.00000 | 0.00000 | 0.00388 | 0.00138 | 0.00434 | 0.00163 | 0.00487 | 0.00187 | 0.00545 | 0.00213 |
| 0.00610 | 0.00241 | 0.00684 | 0.00270 | 0.00766 | 0.00305 | 0.00857 | 0.00346 | 0.00960 | 0.00395 |
| 0.01076 | 0.00454 | 0.01205 | 0.00519 | 0.01349 | 0.00593 | 0.01511 | 0.00686 | 0.01692 | 0.00801 |
| 0.01896 | 0.00947 | 0.02123 | 0.01130 | 0.02378 | 0.01346 | 0.02663 | 0.01603 | 0.02983 | 0.01912 |
| 0.03341 | 0.02311 | 0.03741 | 0.02819 | 0.04190 | 0.03416 | 0.04693 | 0.04134 | 0.05257 | 0.04990 |
| 0.05887 | 0.06013 | 0.06594 | 0.07250 | 0.07385 | 0.08706 | 0.08271 | 0.10421 | 0.09264 | 0.12434 |
| 0.10375 | 0.14748 | 0.11621 | 0.17418 | 0.13015 | 0.20547 | 0.14577 | 0.23983 | 0.16326 | 0.27553 |
| 0.18285 | 0.31524 | 0.20479 | 0.36228 | 0.22937 | 0.41337 | 0.25689 | 0.46335 | 0.28772 | 0.52297 |
| 0.36092 | 0.59500 | 0.40423 | 0.65899 | 0.45273 | 0.72352 | 0.50706 | 0.79694 | 0.56791 | 0.85771 |
| 0.63606 | 0.90024 | 0.71238 | 0.93408 | 0.79787 | 0.96746 | 0.89361 | 0.99138 | 1.00000 | 1.00000 |

The table is read row by row.

## Appendix B: Colour noise reduction

The sequence of steps, the colour differences and the strengths follow the
Kalpanika X3F Tools. The filters are written anew in C#; small differences to
the results of the Kalpanika X3F Tools are accepted. The step works on the
active area.

1. **Scale.** Each layer value `x` of layer `k` becomes
   `(x - black level) * gain_k / gain_max * (16383 - bias) / (white level - black level)`.
   `gain_k` is the white balance gain of the layer and `gain_max` the largest
   of the three. `bias` is the largest of the three values
   `4 * d_k * gain_k / gain_max * 16383 / (white level - black level)`, where
   `d_k` is the standard deviation of the layer values in the areas of
   SRS-PRC-001, measured on the layer values as read from the file, before
   the defective pixels are replaced (SRS-PRC-004, step 3 of section 2).
2. **Planes.** With `b`, `m`, `t` as the scaled values of the first, second
   and third layer: `L = (b + m + t) / 3`, `U = 2*b - 2*t`, `V = b - 2*m + t`.
3. **First pass.** `U` and `V` of each pixel become the weighted mean of the
   pixels in the surrounding 11 x 11 pixels (non-local means). The weight of a
   pixel is `exp(-D^2 / (3 * h^2))`, with `h` = 100 for both planes. `D` is
   the sum of the absolute differences of `L`, `U` and `V` between the 3 x 3
   pixels around the two pixels, divided by 9. A weight below 0.001 counts as
   0. At the edges the planes are continued mirrored.
4. **Median.** `V` of each pixel becomes the median of its 3 x 3 pixels.
5. **Second pass.** `L`, `U` and `V` are reduced to a quarter of width and
   height (mean of 4 x 4 pixels). The reduced `U` and `V` are filtered as in
   step 3, with 21 x 21 pixels and `h` = 12.5 for `U` and 25 for `V`. The
   difference between the reduced and the filtered planes is enlarged to full
   size by cubic interpolation and subtracted from `U` and `V`. The pass is
   left out when width or height of the active area cannot be divided by 4.
6. **Back.** `b = L + U/4 + V/6`, `m = L - V/3`, `t = L - U/4 + V/6`. The
   scale of step 1 is undone, and the values are stored as in SRS-PRC-008.
   With the luminance noise reduction (SRS-PRC-025), `L` is replaced before
   this step by `0.15*b + 0.30*m + 0.55*t + U/10 - V/60`, where `b`, `m`, `t`
   are the scaled values of step 1 and `U`, `V` the smoothed planes. The
   weighted mean of the results is then `0.15*b + 0.30*m + 0.55*t`. The steps 2
   to 5 use `L` of step 2 in both cases.

## Appendix C: Blue tone adjustment

The table gives the shift of the hue in degrees. The hue is the one of the HSV
model, from 0 to 360 degrees, computed from linear ProPhoto RGB values. For
every hue of the 36 divisions (0, 10, 20 to 350 degrees) that is not in the
table the shift is 0.

| Hue | 140 | 150 | 160 | 170 | 180 | 190 | 200 | 210 | 220 | 230 | 240 |
|-----|-----|-----|-----|-----|-----|-----|-----|-----|-----|-----|-----|
| Shift | 1.7 | 5.8 | 13.4 | 18.0 | 16.7 | 15.5 | 14.3 | 12.0 | 8.4 | 4.6 | 1.5 |

In the DNG the program that opens the file applies the table. For the preview
images (SRS-PRV-015) the library does the same with the colour of each pixel:

1. The colour, limited according to SRS-PRV-008, is converted with `M` to XYZ,
   adapted from D65 to D50 by the Bradford method and converted to linear
   ProPhoto RGB. The matrix from linear ProPhoto RGB to XYZ (D50) is 0.79767,
   0.13519, 0.03135; 0.28804, 0.71187, 0.00009; 0, 0, 0.82521 (row by row).
   Negative values become 0. The preview images take this step also while the
   blue tone adjustment does not act on the shot (SRS-COL-022), because the tone
   curve needs the same colour space (SRS-PRV-016).
2. The shift for the hue of the colour is interpolated linearly between the two
   neighbouring divisions, across 360 degrees as well, and added to the hue.
   Saturation and value of the HSV model stay the same. A grey stays unchanged.
3. The steps of SRS-PRV-007 follow from the division by the camera white on. The
   conversion to linear sRGB leads through XYZ and the inverse of the Bradford
   adaptation of step 1.
