# Images of the Merrill Converter

This folder holds the images for logo, icon, splash screen and installer (SRS
section 3.13).

* `original/` contains the images exactly as Higgsfield delivered them. These
  files are not edited.
* The files that the product uses are derived from them by scaling,
  cropping, removal of the background and conversion of the file format only
  (SRS-ART-013).
* `logo.svg` is derived from `original/logo.svg`: the white background is
  cropped to a tile with rounded corners (radius 384 of 2048); the paths of
  the motif are unchanged (OP-115, SRS-ART-012).
* `icon.ico` is derived from `logo.svg`: the same drawing in the sizes 16,
  24, 32, 48 and 256 pixels, without any other change.
* The splash image is used as delivered: the application contains
  `original/splash.png` unchanged and scales it to 1280 x 720 pixels when it
  shows it, so that the marks of origin in the file are kept (OP-147,
  SRS-ART-017).
* `logo-256.png` and the two dialog images of the
  installer are derived as listed in "Derived files" below. For the dialog
  images, which have a fixed size, the logo (banner, OP-129) and a section of
  the image of the packaging (welcome and closing dialogs, OP-187) are placed
  on a plain white area.

All images were generated with Higgsfield (<https://higgsfield.ai>) and
chosen by the project owner from three drafts each (decisions OP-114 and
OP-187 in `Planning/Concept.md`).

## How the derived files are made

The derived files are written by the drawing tool
`tools/MerrillConverter.DrawingTool`. It changes nothing but size and file
format; it never writes into its input files. Run from the repository root:

```
dotnet run --project tools/MerrillConverter.DrawingTool -- icon assets/logo.svg assets/icon.ico
dotnet run --project tools/MerrillConverter.DrawingTool -- logo assets/logo.svg <size> <output.png>
dotnet run --project tools/MerrillConverter.DrawingTool -- place assets/logo.svg <width> <height> <stripe> <size> <x> <y> <output.bmp|.png>
dotnet run --project tools/MerrillConverter.DrawingTool -- panel <image.png> <left> <top> <cropwidth> <cropheight> <width> <height> <panelwidth> <output.bmp|.png>
dotnet run --project tools/MerrillConverter.DrawingTool -- --verify assets/logo.svg assets/icon.ico [<logo.png> ...]
```

`place` renders the logo exactly as `logo` does and blends its pixels, by
their alpha, over a plain white area (`#FFFFFF`) of the given size; a stripe
of the given width at the left edge is light grey (`#F0F0F0`), 0 means none.
The logo must lie wholly on one of the two colours. Nothing else is drawn.

`panel` cuts a rectangle out of the image, scales it with its aspect ratio
kept and places it at the left edge of a plain white area (`#FFFFFF`) of the
given size. Nothing else is drawn.

## Derived files

Made with the commands below, run from the repository root: `icon.ico` in
WP-0.4, `installer-dialog.bmp` on 2026-12-31 (OP-187), the other files on
2026-12-21 (WP-6.7).

| File | Source | Command (arguments after `dotnet run --project tools/MerrillConverter.DrawingTool --`) | Size and format | Used for |
|------|--------|------------------------------------------------------------------------------------------|-----------------|----------|
| `icon.ico` | `logo.svg` | `icon assets/logo.svg assets/icon.ico` | 16, 24, 32, 48 (32-bit BMP frames) and 256 pixels (32-bit PNG frame) | Program file, windows, shortcuts, list of installed apps |
| `logo-256.png` | `logo.svg` | `logo assets/logo.svg 256 assets/logo-256.png` | 256 x 256 pixels, PNG, 8 bit RGBA, transparent outside the tile | Main window up to version 0.4.1, beside name and version; no longer used there (OP-197). The help pages use `logo.svg` itself, copied unchanged beside them |
| `installer-banner.bmp` | `logo.svg` | `place assets/logo.svg 493 58 0 48 439 5 assets/installer-banner.bmp` | 493 x 58 pixels, 24-bit BMP; logo 48 x 48 at (439, 5) on white | Installer: banner at the top of the inner dialogs (`WixUIBannerBmp`) |
| `installer-dialog.bmp` | `original/packaging.png` | `panel assets/original/packaging.png 67 138 1321 2514 493 312 164 assets/installer-dialog.bmp` | 493 x 312 pixels, 24-bit BMP; the packaging with its shadow on the left 164 pixels (the picture area of the dialogs), white to the right; at the seam the image differs from white by at most 5 of 255 levels | Installer: background of the welcome and closing dialogs (`WixUIDialogBmp`) |

`--verify assets/logo.svg assets/icon.ico assets/logo-256.png` passes for the
icon file and for `logo-256.png`. The placement and colours of the banner
were checked by decoding it and comparing every pixel with the output of
`logo` blended over the area. The dialog image was looked at in the dialogs
of the installer.

The icon file holds the frames of 16 to 48 pixels as 32-bit bitmaps with
alpha and the frame of 256 pixels as a 32-bit PNG. `--verify` checks the
sizes and the bit depth of the frames, decodes them and compares them with a
direct rendering of `logo.svg`, and checks that the corners outside the tile
are transparent.

## Record of the generation

### `original/logo.svg` - logo and icon

| | |
|---|---|
| Date | 2026-12-20 |
| Model | Recraft V4.1 (`recraft_v4_1`), variant `vector` |
| Parameters | Aspect ratio 1:1, resolution 1k, background colour `#FFFFFF` |
| Output | SVG, 9,968 bytes, view box 2048 x 2048 |
| Higgsfield job | `49ba4aeb-a399-4c74-8c10-bbd548cd0a56` |

Prompt:

> Minimal flat vector app icon logo. A camera lens aperture iris with six
> blades seen from the front, dark slate grey. In its open centre three thin
> stacked layers in blue, green and red, slightly offset in perspective,
> symbolising a three-layer image sensor. Clean geometric shapes, bold simple
> forms that stay readable at 16 pixels, centred, generous margin. No text, no
> letters, no numbers, no brand marks.

### `original/splash.png` - splash image

| | |
|---|---|
| Date | 2026-12-20 |
| Model | Nano Banana 3 (`nano_banana_3`), chosen by Higgsfield for the model setting `auto` |
| Parameters | Aspect ratio 16:9, resolution 2k |
| Output | PNG, 2720 x 1530 pixels, 5,763,160 bytes |
| Higgsfield job | `b422578b-7e23-4512-8636-07bf8f340ad2` |

Prompt:

> Wide dark splash-screen key visual for a photo raw-file converter
> application. On the left a generic unbranded camera lens at a three-quarter
> angle; a beam of light passes through it and falls onto three stacked
> translucent glass-like sensor layers glowing blue, green and red. From the
> layers a stream of fine luminous data particles flows to the right and
> assembles into a framed landscape photograph. Deep charcoal to midnight-blue
> background, elegant, technical, cinematic lighting, high detail. Calm empty
> dark area in the lower left for a title. No text, no letters, no numbers, no
> logos, no brand names, no watermark.

### `original/packaging.png` - packaging, image of the installer

| | |
|---|---|
| Date | 2026-12-31 |
| Model | Nano Banana 3 (`nano_banana_3`), chosen by Higgsfield for the model setting `auto` |
| Parameters | Aspect ratio 9:16, resolution 2k |
| Output | PNG, 1530 x 2720 pixels, 4,415,075 bytes |
| Higgsfield jobs | `f9a2a93c-5e0b-43e2-9759-eba0b4acc35f` (draft on a dark background), `0a2d2648-7630-4425-a8db-a9307679851b` (this file) |

The image was made in two steps. The first gave the chosen draft on a dark
background; it is not kept here. Its reference image was `logo.svg`, rendered
by the drawing tool with 1024 x 1024 pixels. Prompt:

> Photorealistic studio product shot of one premium software box for
> photographers, a tall slim rigid package standing upright, three-quarter
> view showing the front and a narrow left spine. The upper two thirds of the
> front show a breathtaking mountain lake landscape at golden hour; at its
> top the picture separates into three offset translucent film layers, tinted
> blue, green and red, that merge downwards into the finished full-colour
> photograph. The lower third is a solid deep midnight-blue panel with a
> large clean white sans-serif title on two lines: "Merrill" / "Converter",
> spelled exactly so, a small line "X3F to DNG", and beside the title the
> small aperture emblem from the reference image on a white rounded tile,
> unchanged. The spine is midnight blue with the title and three thin stripes
> in blue, green and red. Glossy photo print, matte panel, crisp edges.
> Seamless dark charcoal to midnight-blue background, soft rim light, subtle
> reflection below, box centred and filling most of the frame width, empty
> space above and below. No other text, no other logos, no brand names, no
> badges, no barcode, no watermark.

The second replaced the background by white and gave the box a shadow. Its
reference images were the chosen draft and, for the shadow, another draft
(`d24513ff-6e1f-4926-b56a-88addc9fb9c4`). Prompt:

> Edit the first image. Keep the software box exactly as it is: same
> position, size, perspective, landscape picture with the blue, green and red
> layers, title "Merrill Converter", line "X3F to DNG", emblem tile and
> spine, unchanged. Replace only the dark background and the dark floor with
> a seamless pure white studio background, exactly #FFFFFF, without gradient,
> vignette or horizon line, so that all edges of the picture are pure white.
> Light the box as in a bright white studio, like the box in the second
> image, and give it the same kind of realistic shadow as there: a thin dark
> contact shadow directly under the bottom edges and a soft, light grey
> shadow falling on the white floor to the left and behind, fading out
> completely to pure white well before the edges of the picture. No mirror
> reflection on the floor, no dark halo around the box. Clean crisp box
> edges. Add no text, no logos, no watermark. Take only the lighting and the
> shadow from the second image, not its box design.

The software is not sold in such a box; the image is an illustration for the
installer.

## Findings of the first inspection (2026-12-20)

* **Logo, background:** The image contains a white square as background.
  With the background removed, the dark aperture blades (colour
  `rgb(33,9,15)`) would not be visible on a dark background. Decided on
  2026-12-20 (OP-115): logo and icon keep the light background as a tile with
  rounded corners. Rendered in the sizes from 16 to 256 pixels on a light and
  on a dark background, the tile and the aperture are recognisable in all of
  them.
* **Logo, small sizes:** At 16 and 24 pixels the aperture is recognisable,
  the three coloured layers in its centre are not. From 48 pixels on they
  are. Whether a simplified drawing is generated for the small sizes
  (SRS-ART-007) is open.
* **Logo, metadata:** The SVG carries a C2PA manifest that marks it as
  generated by a trained algorithm.
* **Splash image, lens:** The lens shows no name and no logo. Its barrel
  carries numerals of a scale ("2.6", "8" and smaller marks), although the
  prompt excluded numbers, and a blue and a gold ring. Whether it resembles
  an existing product has to be judged by the project owner (SRS-ART-015).
* **Splash image, content:** The light passes the blue layer first, then the
  green and the red one, as in the sensor. The lower left is dark and free
  for name and version.

## Licence

The Apache License does not apply to the images. Their licence terms are in
[LICENSE-IMAGES.txt](../LICENSE-IMAGES.txt) (OP-146, SRS-ART-016): use and
distribution as part of the Merrill Converter are permitted, the training of
models of artificial intelligence is not.

### Check of the terms of use of Higgsfield (SRS-ART-016)

Checked on 2026-12-29 against the
[terms of use](https://higgsfield.ai/terms-of-use-agreement) in the version of
2026-12-16, which was in force when the images were generated (2026-12-20). The
German version was read completely; the English one could not be opened. The
check is a reading of the text by the developer, not legal advice.

| Section | Content | Consequence |
|---------|---------|-------------|
| 4.4 | Higgsfield claims no ownership of the generated images and does not restrict their commercial use; the rights can be transferred or sublicensed to third parties and remain after the end of the subscription. No distinction by subscription is made | The images may be published with a licence of the project owner |
| 5.1 (iii), 5.2 (iv) | The generated images must not be used to train models of artificial intelligence, and third parties must not be permitted to do so | Apache-2.0 allows every use and does not fit; the licence terms of the images exclude the training (section 4 a) |
| 5.2 (xi), 5.5 | It must not be claimed that an image was made by a human; marks of origin that Higgsfield embeds must not be removed | Section 4 b of the licence terms; the splash image is delivered unchanged, see below |
| 4.4, 13.2 | No warranty that an image is unique or free of rights of third parties | The inspection of the images by the project owner stays necessary (SRS-ART-015) |

The [developer terms](https://www.recraft.ai/legal/developer-terms) of Recraft,
whose model generated the logo, exclude the training as well (section 6.2).
Whether they apply directly to images generated through Higgsfield is not
clear; the licence terms of the images satisfy them in this point either way.

**Marks of origin.** `original/splash.png` contains C2PA data signed by Google
and Higgsfield. The application contains this file unchanged (OP-147); a
scaled copy made with the drawing tool would lose the data, because the tool
writes only the pixels. `original/logo.svg` contains C2PA data of Recraft, but
none of Higgsfield. `logo.svg` still holds them; the PNG, ICO and BMP files
derived from it do not. `original/packaging.png` contains C2PA data signed by
Google and Higgsfield. The dialogs of the installer show only bitmaps of a
fixed size, so `installer-dialog.bmp` cannot hold them; the unchanged file
stays in this folder. `LICENSE-IMAGES.txt`, which the installer copies to the
installation directory, states the origin and names that file (OP-188).
