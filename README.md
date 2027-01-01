# Merrill Converter

The Merrill Converter is a Windows desktop application that converts the raw
files (X3F) of the Sigma cameras DP1 Merrill, DP2 Merrill, DP3 Merrill and SD1
Merrill into Adobe DNG files for Adobe Lightroom and Photoshop (Camera Raw).

> **Straight on to Lightroom and Photoshop.** Lightroom and Camera Raw, the raw
> converter of Photoshop, cannot open the X3F files of the Merrill cameras. The DNG
> files of the Merrill Converter solve this: you open them directly in Lightroom and
> Photoshop and edit them there like any other raw file, with white balance,
> exposure, highlights, shadows and colour profiles, without a detour through
> finished TIFF or JPEG pictures.

**[Download the latest version](https://github.com/reiniscw/MerrillConverter/releases/latest)**
for Windows 11, free and open source. The [installation](#installation) is described below.

![The main window during a run: the file list with the results, the options, and below the list the camera image, the shot data and the histogram of the selected file](Documentation/images/main-window.png)

* **Many files at once:** add files or whole folders, or drag them into the window. The
  list shows the result of every file.
* **See what you convert:** camera image, shot data and histogram of the selected file, and
  a large preview up to 100 %.
* **Prepared for editing:** noise reduction, correction of the border shading, and options
  for dark tones, highlights and blue tones.
* **In English and German,** in the light or the dark mode of Windows, with a help that
  works without the internet.

| Large preview | Dark mode |
|---|---|
| ![The large preview with a sunflower](Documentation/images/large-preview.jpg) | ![The main window in the dark mode](Documentation/images/main-window-dark.png) |

The current version is 0.5.0. Its tests and its acceptance are recorded in the
[test report](Documentation/TestReport.md); there are also the reports of version
[0.4.1](Documentation/TestReport-0.4.1.md), which was released without tests of its own,
[0.4.0](Documentation/TestReport-0.4.0.md), [0.3.0](Documentation/TestReport-0.3.0.md),
[0.2.0](Documentation/TestReport-0.2.0.md) and
[0.1.0](Documentation/TestReport-0.1.0.md). The documents that define the
application are in `Documentation/`; how it is built is described
in the design documentation, [Documentation/SDD.md](Documentation/SDD.md). The
changes of each version are listed in [CHANGELOG.md](CHANGELOG.md).

The Merrill Converter is developed in a private repository. The public repository on
GitHub gets the larger releases, each with one commit and with its installer, and
between them only changes of the documents. The planning documents (concept and implementation plan, in `Planning/`) and the build
pipeline are not part of it. Where the documents refer to the concept, or to a decision
`OP-nn`, a work package `WP-nn` or an action `A-nn`, these are entries of the planning
documents.

## The Foveon sensor of the Merrill cameras

Almost all digital cameras measure only one colour at each pixel. The Foveon X3
sensor of the Merrill cameras measures all three, in three layers on top of each
other.

![Left, a Bayer sensor with a mosaic of colour filters above one light-sensitive layer; right, the Foveon X3 sensor with three light-sensitive layers on top of each other](help/en/sensor-comparison.svg)

**A sensor with a Bayer filter** has one light-sensitive layer, which does not tell
colours apart. A mosaic of red, green and blue filters lies above it, so that every
pixel measures one colour; the raw converter estimates the other two from the
neighbouring pixels (demosaicing). At fine patterns and hard edges this can give
false colours. Many cameras have a low-pass filter against it, which softens the
picture slightly.

**The Foveon sensor** uses the silicon itself as colour filter: the longer the
wavelength of the light, the deeper it goes. Blue light is absorbed just below the
surface, green light deeper, red light deepest. Photodiodes at three depths measure
it.

![The colours of visible light over the depth in silicon; the penetration depth is 0.4 micrometres for blue, 1.6 for green and 3.6 for red](help/en/light-in-silicon.svg)

What is special about it:

* **Every pixel measures the whole colour.** Nothing is estimated from neighbouring
  pixels; there is no demosaicing.
* **Fine detail without false colours.** Fringes from estimated colours do not occur.
  The sensor needs no low-pass filter, and details stay sharp down to the pixel.
* **All three layers in full resolution:** 4800 x 3200 places in each of the three
  layers, that is 46 million measured values for a picture with about 15 million
  pixels. In its successor, the Quattro, only the top layer has the full resolution.

![The same enlarged part of a shot three times: as a Bayer mosaic, with simply estimated colours and coloured fringes, and as the Merrill camera measured it](help/images/pixels-enlarged.jpg)

*66 x 60 pixels of a shot of the DP1 Merrill. Left: what a Bayer sensor would measure
of it. Middle: the missing colours, simply estimated from the neighbouring pixels.
Right: the picture of the Merrill. Left and middle are computed from the picture on
the right; raw converters mostly suppress the fringes better.*

The price for it: silicon does not separate the colours sharply, and the pictures of
the three layers look very much alike. The colours are in their small differences,
which have to be amplified strongly; that amplifies the noise as well. The Merrill
cameras therefore show their strength at low ISO values, and the Merrill Converter
reduces the colour noise.

![A sunflower four times: the pictures of the top, the middle and the bottom layer in shades of grey, and the finished colour picture](help/images/layers-of-a-shot.jpg)

*The measured values of the top, middle and bottom layer of a shot of the DP3 Merrill,
and the colour picture made of them.*

The Merrill Converter takes the values of all three layers into the DNG for every
pixel; nothing is converted into a Bayer pattern. The help of the application has the
same description in German and in English, with the sources.

## Origin

The source code of the [Kalpanika X3F Tools](https://github.com/Kalpanika/x3f)
served as a template for the Merrill Converter. No code of the Kalpanika X3F
Tools is included; the corresponding parts are written anew in C#. Their
copyright notice and licence text are in
[THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

## Installation

The application is delivered as one MSI package for x64,
`MerrillConverter-<version>-x64.msi`; the current one is on the page of the
[latest release](https://github.com/reiniscw/MerrillConverter/releases/latest). It contains the .NET runtime that the
application needs; no .NET installation is required. The installer shows the
licence terms of some Microsoft files of the .NET runtime, which you have to
accept, and lets you choose the scope (the current user, preselected, which
needs no administrator rights, or all users, which requests administrator
rights), the installation folder and an optional desktop icon. The help of
the application describes the installation in detail.

### The SmartScreen warning

The MSI package is not signed: it carries no digital signature that confirms
its publisher. When you start a package that Windows knows as downloaded from
the internet, Microsoft Defender SmartScreen can therefore show the warning
"Windows protected your PC": it has prevented an unrecognised app from
starting. The warning means that Windows cannot check the publisher; it does
not mean that the package is harmful.

To install nevertheless:

1. In the warning, click "More info". The name of the package file and the
   publisher "Unknown publisher" are shown.
2. Check that it is the package of the Merrill Converter that you wanted to
   start.
3. Click "Run anyway". The installer starts.

Do this only for a package that you got from a source you trust.

### Update, change of the scope and uninstalling

* A package of a newer version replaces the installed version of the same
  scope (current user or all users). It is installed into the directory of
  the installed version, also when another directory than the proposed one
  was chosen for it. An older version cannot be installed over a newer one.
* **Before you install the application for a different scope** (for all
  users instead of the current user, or the other way round), **uninstall the
  installed version**: a package replaces only the installation of the same
  scope.
* Uninstall the application with the uninstall function of Windows
  (Settings > Apps > Installed apps). Uninstalling removes the installed
  files, the start menu entry and the desktop icon. The settings file
  `%AppData%\Merrill Converter\settings.json` is kept.

## Build

Requires the .NET 10 SDK on Windows. All commands are run from the
repository root; the build output goes to the folder `artifacts/`.

Build and test:

```
dotnet build MerrillConverter.slnx
dotnet test --solution MerrillConverter.slnx
```

The tests that convert real X3F files use the acceptance test set, 7 files in
the folder `TestData/` of the repository. The environment variable
`MERRILLCONVERTER_TESTDATA` can name another folder with test data. The
comparisons with the reference DNGs are skipped when these are missing;
`tools/New-ReferenceDngs.ps1` writes them.

Publish the application for `win-x64` together with the .NET runtime
(self-contained):

```
dotnet publish src/MerrillConverter.App/MerrillConverter.App.csproj -c Release -r win-x64 --self-contained
```

The published application is written to
`artifacts/publish/MerrillConverter.App/release_win-x64/`; it contains the
help pages beside `MerrillConverter.exe`.

Build the MSI package (WiX Toolset 5.0.2, restored from nuget.org):

```
dotnet build installer/MerrillConverter.Installer.wixproj -c Release
```

This command publishes the application first, with the command above, and
then writes `artifacts/installer/MerrillConverter-<version>-x64.msi`. The
version is the one in `Directory.Build.props`. The installer project is not
part of the solution, because it needs the published application.

A package with another version number, for example for the tests of the
update, is built with the property `Version`; it contains the application
published with the same version:

```
dotnet build installer/MerrillConverter.Installer.wixproj -c Release -p:Version=0.6.0
```

Test the package on the development computer: the script installs both
packages silently for the current user only (no administrator rights), checks
the installation, the start of the application, the update, the refusal of
the older version, the uninstalling and the update of an installation in a
chosen directory, and removes everything again. It
needs the two packages built above:

```
pwsh tools/Test-Installer.ps1
```

The configuration files of the Windows Sandbox for the installer tests of the
test concept are in `installer/sandbox/`: `MerrillConverter.wsb` maps the
folder of the packages (`artifacts/installer`) and the test data
(`TestData`) read-only to the desktop of the Sandbox;
`MerrillConverter-NoNetwork.wsb` does the same with the networking of the
Sandbox switched off. Both expect the repository in `C:\Prj\MerrillConverter`
and the packages built with the commands above.

The build pipeline of the private repository, for GitLab, is described in
`.gitlab-ci.yml`. It runs on a
Windows runner with the tag `windows`: the job `test` builds the solution and
runs the tests except the file tests, the job `installer` builds the MSI package
and keeps it as an artifact of the job.

The file tests, which convert real X3F files, take about 11 minutes on the
runner and have a job of their own, `file-tests`. It runs by itself on `master`
and for a tag; on any other branch it is started by hand in GitLab, and the
pipeline does not wait for it. The comparisons with the reference DNGs are
skipped there unless the CI/CD variable `MERRILLCONVERTER_TESTDATA` names a
folder with the complete test data on the runner.

Every change that a user can notice is entered in `CHANGELOG.md`, in the same
commit as the change.

A release is made with a tag: set the version in `Directory.Build.props`,
enter the date of the release at this version in `CHANGELOG.md`, commit, and
push a tag of the form `v<version>` on that commit, for example
`v0.2.0`. For such a tag the pipeline also runs the job `release`
(`tools/Publish-Release.ps1`): it uploads the MSI package to the package
registry of the project and creates the release with a link to the package
and its SHA-256 checksum. The job fails if the tag does not name the version
of `Directory.Build.props`.

When the version of the .NET runtime in the published application changes
(a new .NET SDK), the licence texts and third-party notices of the .NET
runtime in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) have to be
taken over again from the runtime packages of the new version. The files
under other licences than MIT (section 5 there) have to be compared again
with the [licence information of Microsoft](https://github.com/dotnet/core/blob/main/license-information-windows.md).

## Licence

Copyright 2026 Wolfgang Reinisch

Licensed under the Apache License, Version 2.0; see [LICENSE](LICENSE).
Third-party notices are in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

The Merrill Converter was developed, checked and tested to the best of the author's
knowledge and belief. Nevertheless, errors cannot be excluded. To the extent permitted by
applicable law, it is provided without warranty and without liability for damages; use it
at your own risk and keep a backup of your X3F files. The full notice, with the cases in
which liability is mandatory by law, is in [DISCLAIMER.txt](DISCLAIMER.txt).

The Apache License does not apply to the images in `assets/` (logo, icon, splash
image and the packaging in the installer) and to the copies of them in the
application and the installer. They were
generated with artificial intelligence, using Higgsfield, and have a licence
of their own: they may be used and distributed as part of the Merrill
Converter, but not used to train models of artificial intelligence; see
[LICENSE-IMAGES.txt](LICENSE-IMAGES.txt). Their origin is recorded in
[assets/README.md](assets/README.md).

The illustrations of the sensor in `help/` were made for this project and are under
the Apache License. The two pictures in `help/images/` are computed from the files
`SDIM0555.X3F` and `_P3M9383.X3F` in `TestData/`. The screenshots in
`Documentation/images/` show these files as well.

The X3F files in `TestData/` are not covered by the Apache License either: they
come from [raw.pixls.us](https://raw.pixls.us) and are in the public domain
(CC0). `tools/acceptance-test-set.json` names the origin of each file.
