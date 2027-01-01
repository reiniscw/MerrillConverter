# Merrill Converter - Test Report, Version 0.4.1

| | |
|---|---|
| Status | Version 0.4.1 is released on 2026-12-31 without tests, by order of the project owner (OP-188) |
| Date | 2026-12-31 |
| Basis | `Documentation/TestConcept.md`, section 7 |

The reports of the earlier versions are [TestReport-0.4.0.md](TestReport-0.4.0.md),
[TestReport-0.3.0.md](TestReport-0.3.0.md), [TestReport-0.2.0.md](TestReport-0.2.0.md)
and [TestReport-0.1.0.md](TestReport-0.1.0.md).

## 1. Released version

| Item | Value |
|------|-------|
| Version | 0.4.1 |
| Released commit | `ed8bc97ec57ff8cfe76ef1c0e374e24a309d0adf` |
| Released package | `MerrillConverter-0.4.1-x64.msi`, 60,355,036 bytes, SHA-256 `f3697ff7e1ed7cd6c566afc67c9a90702e2ded9250c46e1c77501c30bd4524e3` |

## 2. Changes since version 0.4.0

* The welcome and the closing dialogs of the installer show an image of a packaging
  (OP-187).
* `LICENSE-IMAGES.txt` names this image and its origin (OP-188).

The source code of the application and of the library and the help pages are unchanged,
except for the version number.

## 3. Tests

No test of the test concept was carried out for this version, neither automated nor
manual, and the pipeline of the build server was skipped. The results of version 0.4.0
([TestReport-0.4.0.md](TestReport-0.4.0.md)) were obtained with the same source code of
application and library.

During the work on the image, with builds made before the released commit and with the
same dialog image, these points were looked at:

| Point | Result |
|-------|--------|
| Checks of the package without installation (`tools/Test-Installer.ps1`) | 15 of 15 passed |
| Welcome dialog and dialog after a cancel, in the running installer | The image is shown as intended; the installer was cancelled before it installed anything |

Not looked at are an installation, an update from version 0.4.0 and the closing dialog
after a successful installation, with this package or with the builds before it.
