# Changelog

The changes of the Merrill Converter that matter to its users, newest version
first. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

Every change that a user can notice is entered here together with the change
itself, under the version that is in work. When the version is released, its
heading gets the date of the release.

## [0.5.0] - 2027-01-01

### Added

* A notice on warranty and liability, in the file `DISCLAIMER.txt`, on the licence page of
  the installer and in the help.
* The metering mode "centre-weighted average" is transferred into the DNG file. Until now
  the DNG file of such a shot contained no metering mode.
* The file list shows during a run which files wait and which are being converted. Every
  state and every result has a symbol of its own.
* During a run the main window shows how many files are done and about how long the run will
  still take. The symbol in the taskbar shows the progress and draws your attention to the end.
* "Defaults" sets all options back to the values of a new installation. Every option has a
  short explanation as tooltip.
* The large preview has arrows to the previous and the next file, shows the place in the list,
  and can show the image with every pixel (100 %).
* Keys: Ctrl+O, Ctrl+Shift+O, Del, Esc and F1, and letters for the named commands and all
  options together with Alt.
* The empty file list says how to add files, and a frame shows where dragged files can be
  dropped.
* The main window opens with the size and at the place it had when it was closed.

### Changed

* The main window is arranged anew: the commands for the list stand in one line above it, the
  options are in groups with shorter names, and version, language and help are at the bottom.
  "Start conversion" is now "Convert all".
* Nothing in the main window moves any more when a run begins or ends.
* Messages and questions appear in a window of the application, which follows the dark mode.
  The question on closing during a run names both answers.
* Screen readers find every control and every file with its name and its result. Secondary
  text has more contrast.
* Windows no longer goes to sleep on its own during a run.
* When you sign out of Windows or shut it down during a run, the run is cancelled without
  a question.
* When nothing can be added from several files or folders, there is one message for all of
  them instead of one for each.
* Links to other folders (junctions and symbolic links) are not followed when a folder is
  added. A link that leads back to the folder could keep the search from ending.
* A file with damaged camera data fails with the cause "Camera data missing or unreadable".
  Until now it could be converted without a part of the camera data, for example without
  the list of the defective pixels, and without a word about it.
* When the calibration data for the border correction are incomplete for the aperture and
  the focus distance of a shot, the border correction is omitted with a note. Until now
  the whole image could become too bright or too dark.
* Removing many files from a long list and the desaturation steps of the conversion are
  faster.

### Fixed

* Several open windows of the application no longer undo each other's settings.
* A power failure while the settings are being saved no longer damages the settings file.
* A damaged text in the settings file no longer keeps the application from starting.
* A damaged X3F file can no longer use up the memory of the computer.
* A DNG file whose name is almost as long as Windows allows can be written.

## [0.4.1] - 2026-12-31

### Changed

* The welcome and the closing pages of the installer show an image of a packaging of the
  Merrill Converter.
* The licence of the images names this image too and states its origin.

## [0.4.0] - 2026-12-31

### Added

* Every DNG contains four colour profiles, between which you can change in Lightroom
  and Camera Raw without converting the file again: "Merrill Converter", "Merrill
  Converter Blue Off", "Merrill Converter Color Mode" and "Merrill Converter Color
  Mode Blue Off". They are with and without the blue tone adjustment, and with and
  without the colour matrix of the colour mode. The two options decide which profile
  applies when the DNG is opened.
* The help describes with illustrations how the Foveon sensor of the Merrill cameras works
  and how it differs from a sensor with a Bayer filter.

### Fixed

* The colour mode of a shot is taken from its shot data. In some files the file header
  names another mode; with the option "Colour matrix of the colour mode" switched on,
  such files got the wrong matrix.
* The window no longer freezes when a network drive does not answer: when files or
  folders are added, when a file is selected, when a conversion starts, and with "Show
  DNG" and "Open". Until Windows gives up, after about 20 seconds, you can go on
  working.
* With the rules "Skip" and "Add a number to the name", an existing DNG file is no
  longer replaced when it appears only during the conversion or when a network drive
  did not report it at the start.
* A file or folder that is dragged into the window and is not found, for example on a
  network drive that is not connected, is no longer ignored silently; a message names
  it.
* "Cancel" takes effect sooner while a DNG file is being written to a slow disk.

### Changed

* While files are being added, the mouse pointer shows it, and no conversion can be
  started, so that none leaves out files that are still to come. "Cancel" stops
  the adding and keeps the files found until then; "Clear list" stops it as well.
* The preview images in the DNG, which Explorer shows for example, keep the hue of
  strong colours and come closer to the camera image. The raw data are the same.
* The headings of the licence page of the installer are numbered from 1 on.
* The option "Blue tone adjustment" acts only on shots in the colour mode Neutral. In
  the other colour modes, for example Standard, it made strong cyan too blue. DNG files
  of such shots now open with a colour profile without the adjustment, "Merrill Converter
  Blue Off" or "Merrill Converter Color Mode Blue Off"; the other profiles can still be
  chosen.

### Note on pictures that are already edited

* Lightroom remembers the name of the colour profile of an edited picture. When you
  convert such a file again, a picture from version 0.3.0 with the standard options
  keeps its colours. A picture that was converted with the blue tone adjustment
  switched off, as was standard in version 0.2.0, or with the colour matrix of the
  colour mode switched on, changes to the profile "Merrill Converter"; choose the
  matching profile once.

## [0.3.0] - 2026-12-30

### Added

* "Convert selected" converts only the files that are selected in the list.
  "Start conversion" still converts the whole list.
* "Try again" converts all files again that failed or were cancelled, with the
  options as they are set now. It appears below the progress display when there
  is such a file.
* "Show DNG" opens Explorer with the DNG file of the selected file marked; "Open"
  below the target folder opens the target folder. Both also work during a run.
* A click on the preview shows the camera image large in a window of its own. The
  arrow keys left and right go through the list, Esc closes the window.
* The file list has a context menu with the commands for the selected files.

### Changed

* The option "Blue tone adjustment" is now on in a fresh installation, because
  it brings sky and water closer to the camera image in most shots. Light blue
  sky can become too violet; the option can still be switched off. An update
  does not change saved settings: if version 0.2.0 has saved the option as off,
  it stays off until you switch it on.

### Fixed

* When the run ended while the question "Cancel it and close the application?"
  was open, the window stayed open after a yes, and the application closed at the
  end of the next run without asking.

## [0.2.0] - 2026-12-30

### Added

* Option "Luminance noise reduction", on after an update and in a fresh
  installation: less brightness noise in dark parts of the picture, 11 to 27 %
  in the shots that were measured, without smoothing and without loss of
  resolution. It works together with the colour noise reduction. Switched off,
  the raw data are the same as in version 0.1.0.
* Option "Blue tone adjustment", off by default: shifts cyan and blue tones,
  for example sky and water, towards the camera image. It changes only the
  colour profile and the preview images of the DNG, not the raw data.
* The main window shows a preview of the selected file, the camera image that
  the X3F file contains, and a histogram of its raw data for brightness, red,
  green and blue with the share of the saturated pixels.

### Changed

* The rows of the file list are lower, so that more files can be seen at once.

### Fixed

* Shots taken with the camera set to the colour space Adobe RGB: the colours of
  the DNG were too pale, above all red. Greys and shots taken in sRGB are not
  affected. To get the right colours, convert such X3F files again.

## [0.1.0] - 2026-12-30

The first version.

### Added

* Conversion of the X3F files of the Sigma DP1 Merrill, DP2 Merrill, DP3
  Merrill and SD1 Merrill into DNG files for Adobe Lightroom and Photoshop
  (Camera Raw): lossless compressed raw image, border correction of the camera
  as a correction table, colour profile with the white balance of the shot and
  the tone curve of the camera image, shot data and two preview images.
* Options for the picture: colour noise reduction, desaturation of dark tones,
  highlight desaturation, additional border correction, colour matrix of the
  colour mode.
* Conversion of many files in one run, several at the same time, with progress
  display, cancelling and a result for each file. Files and folders are added
  with dialogs or by dragging them into the main window.
* Target folder that rebuilds the structure of added folders, and a rule for
  target files that already exist: skip, overwrite or add a number.
* User interface and help in German and English, in the light and the dark mode
  of Windows. The options are kept for the next start.
* MSI package for x64 with the .NET runtime included, for the current user or
  for all users. It is not signed. It shows the licence terms of some Microsoft
  files of the .NET runtime, which have to be accepted. A newer version replaces
  the installed one and keeps the installation directory and the settings.

### Changed since the build of 2026-12-22

An earlier package, built on 2026-12-22, has the same version number (SHA-256
beginning with `5acba6bf`). Uninstall it before you install this version.

* Fixed: the two preview images in the DNG were marked as grey with gamma 2.2
  instead of sRGB. The images themselves and the raw data were correct.
* Added: the result of a skipped file names the folder of the existing target
  file; the tooltip shows the complete path.
* Fixed: at a high display scaling the main window was larger than the screen and
  its title bar lay outside. It now opens completely on the screen.
* Added: the licence page of the installer.
* Added: licence terms of their own for the logo, the icon and the splash image
  (`LICENSE-IMAGES.txt`); the Apache License does not apply to them.
* Added: the Microsoft files of the .NET runtime that are not under the MIT
  licence are named in `THIRD-PARTY-NOTICES.txt`, with their licence texts.
* Changed: the splash image is delivered as the unchanged original file, which
  keeps its marks of origin. The package grows from about 55.5 MB to 60.1 MB.
