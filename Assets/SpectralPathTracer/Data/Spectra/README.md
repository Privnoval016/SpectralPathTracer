# Spectral data sources

This table lists every measured or tabulated spectrum in this folder, where it came from, and on what terms. Raw files
sit next to the assets made from them. To rebuild the assets from the raw files, select the CSV first and run Tools >
Spectral Path Tracer > Import Spectra From CSV.

| Files | What they are | Source | License | Fetched |
|---|---|---|---|---|
| `CornellBox/CornellBoxWalls.csv`, `CornellBoxWalls{White,Green,Red}.asset` | Reflectance of the Cornell box's three wall paints, 400 to 700 nm every 4 nm | Cornell University Program of Computer Graphics, Cornell Box Data, https://bowers.cornell.edu/computer-graphics/data (formerly graphics.cornell.edu/online/box/data.html) | none stated, credited | 2026-11-12 |
| `CornellBox/CornellBoxLight.csv`, `CornellBoxLightEmission.asset` | Relative emission of the Cornell box's lamp at 400, 500, 600 and 700 nm, no units | same as above | none stated, credited | 2026-11-12 |
| `Lines/Sodium.asset` | The sodium D lines at 588.995 and 589.592 nm, strengths 2 to 1, 0.3 nm wide | wavelengths from the NIST Atomic Spectra Database, https://physics.nist.gov/asd; widths chosen for a low-pressure lamp | US government data, public domain | 2026-11-13 |
| `Lines/Mercury.asset` | Mercury's visible lines at 404.66, 435.83, 546.07, 576.96 and 579.07 nm | wavelengths from the NIST Atomic Spectra Database; the strengths are approximate visual weights, not a measurement | US government data, public domain | 2026-11-13 |
| `Lines/Laser532.asset` | A 532 nm laser line, 0.1 nm wide | the common frequency-doubled Nd:YAG wavelength; the width is chosen because a real laser line is far narrower | ours | 2026-11-13 |
| `ColorChecker/ColorChecker.csv`, `ColorChecker/ColorChecker01DarkSkin.asset` to `ColorChecker24Black.asset` | Reflectance of the 24 X-Rite ColorChecker Classic patches, averaged over many charts, 380 to 730 nm every 10 nm | BabelColor's averages (Danny Pascale, "ColorChecker RGB and spectra", www.babelcolor.com), as published in the colour-science library at `colour/characterisation/datasets/colour_checkers/sds.py` (`DATA_BABELCOLOR_AVERAGE`), https://github.com/colour-science/colour | BabelColor data Copyright (C) 2004-2012 Danny Pascale, used by permission as stated in colour-science; colour-science is BSD-3-Clause | 2026-11-30 |
| `Lamps/FSeries.csv`, `Lamps/FSeriesF1.asset` to `FSeriesF12.asset` | Relative emission of the CIE fluorescent illuminants F1 to F12, 380 to 780 nm every 5 nm | CIE 015:2018 "Colorimetry", as published in the colour-science library at `colour/colorimetry/datasets/illuminants/sds.py` (`DATA_ILLUMINANTS_CIE`), https://github.com/colour-science/colour | CIE standard data; colour-science is BSD-3-Clause | 2026-11-30 |
| `Lamps/Led.csv`, `Lamps/LedB1.asset` to `LedV2.asset` | Relative emission of the CIE LED illuminants B1 to B5, BH1, RGB1, V1 and V2, 380 to 780 nm every 5 nm | same as above | same as above | 2026-11-30 |
| `Filters/Filters.csv`, `Filters/Filters{Blue,Yellow}.asset` | Box filter transmittances, blue 0.9 from 400 to 510 nm and yellow 0.9 from 490 to 700 nm, 0.02 elsewhere, every 5 nm | made in this project for the cp-48 filter demo | ours | 2026-12-01 |
| `Metals/Metals.csv`, `Metals/Metals{Gold,Silver,Copper,Aluminium}{N,K}.asset` | Complex index of refraction n + ik of gold, silver, copper and aluminium, 299 to 886 nm at 56 uneven points | pbrt-v4 `src/pbrt/util/spectrum.cpp` (`Au_eta`, `Au_k`, `Ag_eta`, `Ag_k`, `Cu_eta`, `Cu_k`, `Al_eta`, `Al_k`), https://github.com/mmp/pbrt-v4 | Apache 2.0 | 2026-12-01 |
| `Metamers/Metamers.csv`, `Metamers/Metamers*.asset` | Metamers of the ColorChecker's Neutral 6.5, Light Skin and Blue Sky, each matching its original under D65 and differing as much as possible under F11, 380 to 780 nm every 5 nm | generated in this project from the ColorChecker and F11 data above by `Metamers/Metamers.asset`'s Build Metamers button | ours | 2026-11-30 |

Smits' seven reflectance basis spectra (cp-33) are compiled into `Runtime/Spectra/SmitsSpectra.cs`, taken from pbrt-v3's
`src/core/spectrum.cpp` (`RGBRefl2Spect*`, 32 samples from 380 to 720 nm; Copyright 1998-2016 Matt Pharr, Greg Humphreys
and Wenzel Jakob, BSD license, https://github.com/mmp/pbrt-v3, fetched 2026-11-30), after Smits, "An RGB-to-Spectrum
Conversion for Reflectances", Journal of Graphics Tools 4(4), 1999.

The CIE 1931 matching functions and the D65 illuminant are not in this folder. They are compiled into
`Runtime/Spectra/CieTables.cs` from CVRL's `ciexyz31_1.csv` (http://cvrl.ioo.ucl.ac.uk) and pbrt-v4's `CIE_Illum_D6500`
(https://github.com/mmp/pbrt-v4, Apache 2.0).
