# handson-models: assets and licences

The hands-on bench models are the **project's own work**. This workstream downloaded **no third-party assets**: no
meshes, no textures, no HDRIs, no sounds. Every vertex is generated from numbers by the scripts in `Tools/handson/`
(Blender 5.2, headless). The materials are flat Principled BSDF colours; the only images are the small print textures
(`HO_Tex*`, embedded PNGs inside each .glb) that the build script rasterises itself from the font outlines below, so
no image was downloaded or drawn by anyone else.

| Path | What | Source | Licence |
|---|---|---|---|
| `Assets/_AiOn/Resources/HandsOn/Radio.glb` | fictional portable emergency radio (no maker, no logo): shell with real pockets, speaker grille, FM/AM scale with a sliding needle, tuning dial, power wheel, band switch, telescopic antenna, fold-out crank, battery door and bay, two AA cells, strap | made by `Tools/handson/build_models.py` (`ho_radio.py`, `ho_cell.py`, `ho_kit.py`) | project's own |
| `Assets/_AiOn/Resources/HandsOn/GasValve.glb` | kitchen wall slice: tiled wall and counter, gas meter with its shut-off valve, yellow pipe with clips, middle valve (ball valve with lever), fuse cock, hose, two-burner range | same script (`ho_gas.py`) | project's own |
| `Assets/_AiOn/Resources/HandsOn/Breaker.glb` | home distribution board: enclosure, hinged door with a smoked window, dead-front panel, main breaker, earth-leakage breaker with a test button, four branch breakers, label strip | same script (`ho_breaker.py`) | project's own |
| `Assets/_AiOn/Resources/HandsOn/Flashlight.glb` | two-cell torch: hollow body, knurled head with reflector, bulb and lens, slide switch, screw tail cap with spring, two AA cells | same script (`ho_flashlight.py`, `ho_cell.py`) | project's own |
| `Tools/handson/previews/*.png` | review sheets rendered from the same scenes (Eevee) | `Tools/handson/preview.py` | project's own |

## Font used for the lettering

The labels on the devices (for example 전원, 주파수, 켜짐, 꺼짐, 시험, 세대 분전반, 가스 계량기) are outlines of the
project's existing **Pretendard SemiBold** font (`Assets/_AiOn/Resources/Fonts/Pretendard-SemiBold.ttf`): legends under
about 6 mm are rasterised by the build script into the embedded print textures, taller ones are converted to raised
geometry. Pretendard is licensed under the SIL Open Font License 1.1 and is already listed in
`Assets/_AiOn/ThirdParty/THIRD_PARTY.md`; the licence text ships at
`Assets/_AiOn/Resources/Fonts/Pretendard-LICENSE.txt`. Glyph outlines or rendered glyphs embedded in a model are a use of the font
that the OFL permits; no further attribution line is needed in the in-game credits for this workstream.

## Brands and real products

No real brand name, logo, model number or trade dress appears on any model. The devices are generic: the meter reading,
the ratings (50A, 30A, 220V 60Hz) and the frequency ranges printed on the radio are ordinary labelling, not copies of a
particular product's plate.

## Tools

Blender 5.2 (GPL; the licence of the tool does not extend to files made with it). The quality gate is the
`blender-asset-qa` skill's `qa_check.py`, run through `Tools/handson/qa.py`; it is not shipped.
