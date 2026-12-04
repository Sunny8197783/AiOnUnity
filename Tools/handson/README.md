# Hands-on bench models

Four device models for the hands-on benches, built from numbers by a Blender 5.2 script. No downloads, no third-party
meshes or textures, no brand names or logos. The lettering is the game's own Pretendard font: small legends are printed
into small images inside each file (they filter cleanly while the player orbits), large ones are raised geometry.

| File (in `Assets/_AiOn/Resources/HandsOn/`) | What |
|---|---|
| `Radio.glb` | portable emergency radio, 170 x 100 x 50 mm, with two loose AA cells |
| `GasValve.glb` | kitchen wall slice: gas meter and its shut-off, yellow pipe, middle valve, fuse cock, hose, two-burner range |
| `Breaker.glb` | home distribution board (세대 분전반): door, main breaker, earth-leakage breaker with test button, four branch breakers |
| `Flashlight.glb` | two-cell torch with a screw tail cap, with two loose AA cells |

Load with `Resources.Load<GameObject>("HandsOn/Radio")` and find parts by node name (names are unique in each file).
The load returns null until Unity has imported the file, and in any build where it is missing: a bench must then skip
itself and fall back to the screen or talk line that was there before, the way `PropKit.Load` callers do.

## Commands (run from the repository root)

```
BLENDER="C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
WORK=<any scratch folder outside the repository>

# 1 build all four (or --only Radio GasValve Breaker Flashlight); also rewrites nodes.json and the tables below
"$BLENDER" -b --factory-startup --python-exit-code 1 -P Tools/handson/build_models.py -- --out Assets/_AiOn/Resources/HandsOn --work "$WORK"

# 2 QA gate (blender-asset-qa qa_check.py, profile game, eps 0.3 mm, declared print layers) on the built scene of one model
"$BLENDER" -b "$WORK/Radio.blend" --python-exit-code 1 -P Tools/handson/qa.py -- --name Radio --skill <skills>/blender-asset-qa/scripts

# 3 review sheet into Tools/handson/previews/<Name>.png: rest views, close-ups, then every POSES entry applied
"$BLENDER" -b "$WORK/Radio.blend" --python-exit-code 1 -P Tools/handson/preview.py -- --name Radio

# 4 re-import the exported file in a fresh Blender: node names, parents, rest rotations, materials, images, winding (add --tree to print the tree)
"$BLENDER" -b --factory-startup --python-exit-code 1 -P Tools/handson/verify_glb.py -- --glb Assets/_AiOn/Resources/HandsOn/Radio.glb --name Radio
```

Files: `build_models.py` (driver and export), `ho_kit.py` (materials, mesh builders, pockets, raised text, bake),
`ho_print.py` (printed lettering: rasterises the font into one image per print and maps it on a plate or on stickers),
`ho_cell.py` (the AA cell shared by radio and torch), `ho_radio.py`, `ho_gas.py`, `ho_breaker.py`, `ho_flashlight.py`
(one model each, with its `API`, `POSES`, `LOOSE`, `LAYERS` and `FOCUS` tables), `qa.py`, `preview.py`,
`verify_glb.py`, `nodes.json` (the tables below as data: every node with its parent and material, the palette, the
lamps). `$WORK/tex/*.png` are the print images of the last build, for review. The Unity side is pinned by
`Assets/_AiOn/Tests/EditMode/HandsOnModelsTests.cs` (node names, parents, rest poses, lamps off, images, budget).

## Conventions the bench code can rely on

- **Units and axes.** Metres, scale 1 on every node. The models are authored in Blender with the front toward -Y and
  up +Z; glTFast imports Blender (x, y, z) as Unity (-x, z, -y). So in Unity the front of a device faces **+Z**, up is
  **+Y**, and the viewer's right (when looking at the front) is **-X**.
- **Rest pose.** Every node the bench moves has identity `localRotation` at rest and its origin on its mechanical axis
  (hinge pin, stem, axle, hub). Write `localRotation = Quaternion.Euler(...)` and `localPosition` directly: there is no
  rest offset to preserve. Two nodes carry a frame on purpose and must not be rotated: `AntennaMount` (radio) and the
  marker `SlotB` (radio, turned end for end).
- **Rotations** in the tables are Unity local Euler angles in degrees about one axis. `preview.py` applies the `POSES`
  table through exactly this convention, so the posed tiles of each sheet are the proof of every axis and sign.
- **Slides** go between two marker empties that share the moving node's parent: `node.localPosition =
  Vector3.Lerp(a.localPosition, b.localPosition, t)`.
- **Seating a loose part** (the AA cells): `cell.SetPositionAndRotation(slot.position, slot.rotation)`. A cell put in
  the wrong way round is `slot.rotation * Quaternion.Euler(0, 180, 0)`. The + nub of a cell points to its local +X.
- **Materials: keep the imported ones.** One material per node. `HO_*` are flat colours (the palette table under each
  node table gives sRGB, roughness, metallic and alpha); `HO_Tex*` carry a print image and exist only in the file. Do
  not run these models through `PropKit.Place` with a dress map: it replaces every material by node name and paints
  the rest one grey, which erases all lettering. The glTFast shader these materials use is already in player builds
  (the levels and the people ship glTFast materials), so nothing here needs `Shader.Find`. `HO_Glass` (alpha 0.08) and
  `HO_Smoke` (alpha 0.42) are alpha blended.
- **Lamps are exported off.** `PowerLed`, `ChargeLed` (radio) and `Bulb` (torch) carry dark, non-emissive materials,
  like the rest of the rest pose (power wheel off, switch off, cells outside). Nothing in any file is emissive. To
  light one: keep its imported material in a field, then `renderer.sharedMaterial = studio.Glow(colour, intensity)`
  (`MiniStudio.Glow`, a URP Lit material with emission; colours: PowerLed sRGB #2FD05A, ChargeLed #F0A020, Bulb
  #FFF2C8; intensity about 2.5, 3 for the bulb); to switch it off, put the imported material back. Never the URP Unlit
  shader and never a shader found by name that no built material uses (hard rule 1 of this codebase).
- **Printed nodes.** A plate that carries its print is one node with one `HO_Tex*` material (`ScalePlate`,
  `BackLabel`, `Labels`, `RatingPlate`, `MeterLabel`). Legends on a shell are stickers: one node of flat quads 0.15 mm
  (0.2 mm on the range) above the surface, in the colour of that surface (`BodyPrint` and `BatteryDoorPrint` on the
  radio, `BreakerPrint`, `RangePrint`, `BodyPrint` on the torch). They need no collider and no shadow casting.
- **No text is a safety statement.** The lettering is device labelling only: 전원, 충전, 주파수, 음량, FM, AM, MHz,
  kHz, the scale numbers (88 to 108, 600 to 1600), 비상용 라디오, FM 88-108 MHz, AM 526.5-1606.5 kHz, 건전지 AA 2개,
  손잡이 충전 (radio); 켜짐, 꺼짐 (torch and breakers); 시험, 50A, 30A, 주차단기, 누전차단기, 전등, 전열, 주방, 에어컨,
  세대 분전반, 단상 220V 60Hz (board); 꺼짐, 강, 약, 가스 계량기, 도시가스, m³ and the meter digits (gas wall). Rules
  and advice belong to the Facts system. The valve handles are modelled the way a ball valve works (in line with the
  pipe = open, across = closed); the verified sources only say "잠근다", so the bench must not print the handle
  direction as an official rule. The radio has a hand crank and its label says 손잡이 충전: that is a feature of this
  fictional device, not official advice to buy a crank radio.

## For bench authors: reading and reaching the parts

- **The print is 3 to 6 mm tall and does not follow the text-scale or easy-Korean settings.** At a framing that shows a
  whole device it is a few pixels high. Every label a task depends on (켜짐 / 꺼짐, FM / AM, 주파수, 음량, 시험, 강 /
  약, the branch names) must also be shown as a screen callout through `UiKit.Label` and spoken for the lowvision
  profile (`HostSettings.Speak`, as `ExtGaugeScreen` does). The print is dressing, never the only carrier of meaning.
- **Small parts need enlarged pick colliders** (their real sizes): `BandSwitch` 5 x 3.4 mm; `TestButton` 8.4 x 6.4 mm;
  torch `Switch` 7.6 x 4.8 mm; `PowerLed` / `ChargeLed` 3.8 mm; `FuseCockHandle` 10 x 40 mm; `PowerWheel` shows only
  about 2.5 mm of its rim from the front (it sits in the right side). Give each a collider of at least a fingertip
  (about 15 mm on the hand-held devices), a keyboard path, and a click or toggle path that needs no drag (mobility,
  wheelchair and guardian profiles).
- **Frame the side and back parts with a cut, not an orbit, under reduceMotion**: `PowerWheel` (right side), `Crank`,
  `BatteryDoor` and the bay (back), `TailCap` (tail end).
- **The lamp is the cue a deaf player has** that the device came on: switch `PowerLed` / `Bulb` with the state, at
  the same moment as any sound.
- **Judge the lettering while orbiting at the home distance**, not in a still. The images are mip-mapped (the `.meta`
  files ask glTFast for mip maps and anisotropic level 4); the remaining raised legends are 7.5 mm and taller.

## Node tables (generated by build_models.py from the API tables: do not edit by hand)

<!-- nodes:begin -->
### Radio (`HandsOn/Radio`): 17384 tris, 0.279 x 0.109 x 0.075 m (Unity x, y, z), 795 KB

| Node | Parent | Material | What it is, where its origin is | How the bench moves it (Unity local axes) | Rest localPosition (m) |
|---|---|---|---|---|---|
| `Radio` |  | (empty) | root, bottom centre of the radio (it stands on Unity XZ, front toward +Z) | static | 0, 0, 0 |
| `Body` | `Radio` | HO_PlasticRed | shell with real pockets (grille, scale, bay, wheel slot) | static | 0, 0, 0 |
| `Grille` | `Body` | HO_MetalBrushed | speaker slats (GrilleBack behind them) | static | 0.0405, 0.0512, 0.025 |
| `ScaleWindow` | `Body` | HO_PlasticDark | bezel of the tuning scale; parent of ScalePlate (the printed scale: FM 88..108 MHz above, AM 600..1600 kHz below), ScaleGlass, Needle, NeedleMin, NeedleMax | static | -0.04, 0.0772, 0.025 |
| `Needle` | `ScaleWindow` | HO_PrintRed | red pointer, origin at its centre | slide: localPosition = Lerp(NeedleMin.localPosition, NeedleMax.localPosition, t); t linear over FM 88..108 MHz and AM 526.5..1606.5 kHz; rest at NeedleMin | 0.028, 0, -0.0011 |
| `NeedleMin` | `ScaleWindow` | (empty) | empty: needle at 88 MHz | marker | 0.028, 0, -0.0011 |
| `NeedleMax` | `ScaleWindow` | (empty) | empty: needle at 108 MHz (0.056 m from NeedleMin along local X) | marker | -0.028, 0, -0.0011 |
| `Dial` | `Body` | HO_PlasticDark | tuning knob, origin on its axis at the front face | rotate about local Z, free: positive = clockwise seen from the front (white DialMark shows the angle); rest mark up | -0.05, 0.0332, 0.025 |
| `PowerWheel` | `Body` | HO_PlasticDark | thumb wheel in the right side, origin on its axle | rotate about local Z: 0 = off (white mark level, pointing out), negative = on / louder (mark climbs), use 0..-120 | -0.0765, 0.0412, 0 |
| `BandSlot` | `Body` | (empty) | group of the band switch; parent of BandSwitch, BandFM, BandAM | static | -0.016, 0.0482, 0.025 |
| `BandSwitch` | `BandSlot` | HO_PlasticLight | slider knob | slide: localPosition = BandFM.localPosition or BandAM.localPosition (0.0076 m apart on local X); rest at FM | 0.0038, 0, 0 |
| `BandFM` | `BandSlot` | (empty) | empty: knob position for FM (viewer's left) | marker | 0.0038, 0, 0 |
| `BandAM` | `BandSlot` | (empty) | empty: knob position for AM | marker | -0.0038, 0, 0 |
| `AntennaMount` | `Body` | (empty) | empty on the hinge pin, carries the tilted frame | static (never write its rotation) | 0.07, 0.1057, -0.014 |
| `Antenna` | `AntennaMount` | HO_Chrome | hinge knuckle and outer sleeve; local +Y runs along the antenna toward the tip | rotate about local Z: 0 = folded along the top, -90 = upright, down to -150 leaning outward | 0, 0, 0 |
| `Ant1` | `Antenna` | HO_Chrome | telescoping section 1 (Ant2 is its child, Ant3 child of Ant2, Ant4 child of Ant3) | each slides along its local +Y by 0..0.095 m from its rest localPosition | 0, 0.0037, 0 |
| `Ant2` | `Ant1` | HO_Chrome | section 2 | local +Y 0..0.095 | 0, 0.0007, 0 |
| `Ant3` | `Ant2` | HO_Chrome | section 3 | local +Y 0..0.095 | 0, 0.0007, 0 |
| `Ant4` | `Ant3` | HO_Chrome | section 4 with the tip cap | local +Y 0..0.095 | 0, 0.0007, 0 |
| `AntennaTip` | `Ant4` | (empty) | empty at the very tip | marker | 0, 0.1197, 0 |
| `Crank` | `Body` | HO_PlasticDark | charging crank arm on the back, origin on the hub axis | rotate about local Z, free (seen from the back, positive turns it anticlockwise); rest = arm level | 0.058, 0.0572, -0.025 |
| `CrankHandle` | `Crank` | HO_PlasticLight | fold-flat grip, origin on its hinge at the end of the arm | rotate about local Y: 0 = folded on the arm, +90 = standing out of the back, ready to turn | -0.0505, 0, -0.0062 |
| `BatteryDoor` | `Body` | HO_PlasticRed | battery door on the back, origin on its bottom hinge edge | rotate about local X: 0 = shut, -100 = fully open (top swings out and down) | -0.04, 0.0117, -0.0244 |
| `BatteryBay` | `Body` | HO_PlasticDark | liner of the bay; parent of BayContacts, BayMarks, SlotA, SlotB | static | -0.04, 0.0302, -0.0075 |
| `SlotA` | `BatteryBay` | (empty) | empty: seated pose of the upper cell (+ toward the viewer's right when looking at the back) | marker: battery.SetPositionAndRotation(slot.position, slot.rotation) | 0, 0.0085, -0.0085 |
| `SlotB` | `BatteryBay` | (empty) | empty: seated pose of the lower cell (turned end for end: + the other way) | marker | 0, -0.0085, -0.0085 |
| `BatteryA` | `Radio` | HO_PlasticBlue | AA cell lying beside the radio, origin at its middle, + nub toward its local +X | free; seat it on a slot marker; the wrong way round is the slot rotation times Euler(0,180,0) | -0.128, 0.008, 0.01 |
| `BatteryB` | `Radio` | HO_PlasticBlue | second AA cell | free | -0.128, 0.008, -0.008 |
| `PowerLed` | `Body` | HO_LedGreenOff | power lamp, exported OFF (dark green lens, no emission) | lamp: on = set the renderer's material to studio.Glow(sRGB #2FD05A (green), about 2.5); off = put the imported material back. Never URP Unlit, never Shader.Find | -0.0115, 0.0312, 0.025 |
| `ChargeLed` | `Body` | HO_LedAmberOff | charging lamp, exported OFF (dark amber lens, no emission) | lamp: on = set the renderer's material to studio.Glow(sRGB #F0A020 (amber), about 2.5); off = put the imported material back. Never URP Unlit, never Shader.Find | -0.0215, 0.0312, 0.025 |
| `Strap` | `Body` | HO_Rubber | wrist strap | static | 0, 0, 0 |

Other nodes (dressing, never animated on their own), as `name` in `parent`: material. `BackLabel` in `Body`: HO_TexRadioBack; `BatteryAMark` in `BatteryA`: HO_PrintWhite; `BatteryAMinus` in `BatteryA`: HO_Chrome; `BatteryAPlus` in `BatteryA`: HO_Chrome; `BatteryBMark` in `BatteryB`: HO_PrintWhite; `BatteryBMinus` in `BatteryB`: HO_Chrome; `BatteryBPlus` in `BatteryB`: HO_Chrome; `BatteryDoorPrint` in `BatteryDoor`: HO_TexRadioDoor; `BayContacts` in `BatteryBay`: HO_Chrome; `BayMarks` in `BatteryBay`: HO_PlasticLight; `BodyDark` in `Body`: HO_PlasticDark; `BodyMetal` in `Body`: HO_MetalBrushed; `BodyPrint` in `Body`: HO_TexRadioFront; `CrankPin` in `Crank`: HO_MetalBrushed; `DialMark` in `Dial`: HO_PrintWhite; `Feet` in `Body`: HO_Rubber; `GrilleBack` in `Grille`: HO_PlasticDark; `PowerWheelMark` in `PowerWheel`: HO_PrintWhite; `ScaleGlass` in `ScaleWindow`: HO_Glass; `ScalePlate` in `ScaleWindow`: HO_TexRadioScale; `Solar` in `Body`: HO_Solar; `VolumeMark` in `Body`: HO_PrintWhite.

Lamps (exported off, nothing glows in the file): `PowerLed` is HO_LedGreenOff at rest, glows sRGB #2FD05A when on; `ChargeLed` is HO_LedAmberOff at rest, glows sRGB #F0A020 when on.

| Material | sRGB | Roughness | Metallic | Alpha | Image |
|---|---|---|---|---|---|
| HO_Chrome | #E6E7E8 | 0.12 | 1 | 1 |  |
| HO_Glass | #E6F0F2 | 0.05 | 0 | 0.08 |  |
| HO_LedAmberOff | #5C4318 | 0.22 | 0 | 1 |  |
| HO_LedGreenOff | #1E4A2C | 0.22 | 0 | 1 |  |
| HO_MetalBrushed | #C4C6C8 | 0.36 | 1 | 1 |  |
| HO_PlasticBlue | #1F4E86 | 0.38 | 0 | 1 |  |
| HO_PlasticDark | #26282B | 0.48 | 0 | 1 |  |
| HO_PlasticLight | #D9D5C8 | 0.46 | 0 | 1 |  |
| HO_PlasticRed | #B4301F | 0.42 | 0 | 1 |  |
| HO_PrintRed | #C02A1C | 0.5 | 0 | 1 |  |
| HO_PrintWhite | #EDEDE8 | 0.55 | 0 | 1 |  |
| HO_Rubber | #1E1F21 | 0.85 | 0 | 1 |  |
| HO_Solar | #1B2540 | 0.14 | 0 | 1 |  |
| HO_TexRadioBack | #C9CCCC | 0.5 | 0 | 1 | 1208 x 572 px, 20.0 px/mm, ground HO_Label; prints: 비상용 라디오, FM 88-108 MHz, AM 526.5-1606.5 kHz, 건전지 AA 2개 · 손잡이 충전 |
| HO_TexRadioDoor | #B4301F | 0.42 | 0 | 1 | 396 x 88 px, 24.0 px/mm, ground HO_PlasticRed; prints: 건전지 AA 2개 |
| HO_TexRadioFront | #B4301F | 0.42 | 0 | 1 | 308 x 228 px, 24.0 px/mm, ground HO_PlasticRed; prints: FM, AM, 전원, 충전, 주파수, 음량 |
| HO_TexRadioScale | #D9D5C8 | 0.46 | 0 | 1 | 1508 x 588 px, 20.0 px/mm, ground HO_PlasticLight; prints: 88, 92, 96, 100, 104, 108, 600, 800, 1000, 1200, 1400, 1600, FM, AM, MHz, kHz |

### GasValve (`HandsOn/GasValve`): 23612 tris, 1.104 x 0.920 x 0.530 m (Unity x, y, z), 940 KB

| Node | Parent | Material | What it is, where its origin is | How the bench moves it (Unity local axes) | Rest localPosition (m) |
|---|---|---|---|---|---|
| `GasValve` |  | (empty) | root at the foot of the wall, middle (the wall is Unity XY, the room is toward +Z) | static | 0, 0, 0 |
| `Wall` | `GasValve` | HO_Wall | wall slab; parent of Grout, Tiles, Counter, Pipe, Meter, MainValve, MidValve, FuseCock, Hose, Range | static | 0, 0, 0 |
| `Pipe` | `Wall` | HO_PaintYellow | yellow gas pipe with its elbows; parent of PipeClips | static | 0.11, 0.84, 0.055 |
| `Meter` | `Wall` | HO_PaintGrey | gas meter case; parent of MeterBand, MeterUnions, MeterIndex, MeterLabel (printed: 가스 계량기, 도시가스, a flow arrow) | static | 0.38, 0.53, 0.065 |
| `MainValve` | `Wall` | HO_Brass | body of the meter shut-off on the supply pipe above the meter (계량기 밸브), origin on the pipe axis | static | 0.445, 0.78, 0.055 |
| `MainValveHandle` | `MainValve` | HO_PlasticRed | its red lever, origin on the stem axis at the top of the stem | turn: rotate about local Z: 0 = open (in line with the pipe, pointing up), -90 or +90 = closed (across the pipe; -90 swings it to the viewer's left, +90 to the right) | 0, 0, 0.0318 |
| `MidValve` | `Wall` | HO_Brass | body of the middle valve (중간밸브) on the drop to the range, origin on the pipe axis | static | 0.11, 0.56, 0.055 |
| `MidValveHandle` | `MidValve` | HO_PlasticRed | its red lever, origin on the stem axis | turn: rotate about local Z: 0 = open (in line with the pipe, pointing up), -90 or +90 = closed (across the pipe; -90 swings it to the viewer's left, +90 to the right) | 0, 0, 0.0318 |
| `FuseCock` | `Wall` | HO_MetalBrushed | fuse cock body with the hose barb, under the middle valve | static | 0.11, 0.432, 0.055 |
| `FuseCockHandle` | `FuseCock` | HO_PlasticRed | its small wing handle, origin on the stem axis | turn: rotate about local Z: 0 = open (in line with the pipe, pointing up), -90 or +90 = closed (across the pipe; -90 swings it to the viewer's left, +90 to the right) | 0, 0, 0.0235 |
| `Hose` | `Wall` | HO_Hose | flexible hose from the fuse cock to the range; parent of HoseClamps | static | 0.11, 0.402, 0.055 |
| `Range` | `Wall` | HO_Enamel | two-burner gas range on the counter; parent of RangeTop, RangePans, RangeBurners, RangeCaps, RangeGrates, RangeFeet, RangeInlet, RangeTrim, RangePrint, RangeKnob, RangeKnob2 | static | -0.24, 0.04, 0.26 |
| `RangeKnob` | `Range` | HO_PlasticDark | left burner knob, origin on its axis at the front panel | turn: rotate about local Z: 0 = off (white mark up), negative = anticlockwise seen from the front: -90 = full flame (강), -150 = low (약) | 0.14, 0.05, 0.2 |
| `RangeKnob2` | `Range` | HO_PlasticDark | right burner knob | same as RangeKnob | -0.14, 0.05, 0.2 |

Other nodes (dressing, never animated on their own), as `name` in `parent`: material. `Counter` in `Wall`: HO_Counter; `Grout` in `Wall`: HO_Grout; `HoseClamps` in `Hose`: HO_MetalBrushed; `MainValveHandleNut` in `MainValveHandle`: HO_Chrome; `MeterBand` in `Meter`: HO_MetalBrushed; `MeterDigits` in `MeterIndex`: HO_PrintWhite; `MeterGlass` in `MeterIndex`: HO_Glass; `MeterIndex` in `Meter`: HO_PlasticDark; `MeterLabel` in `Meter`: HO_TexGasMeter; `MeterRed` in `MeterIndex`: HO_PrintRed; `MeterUnions` in `Meter`: HO_Brass; `MidValveHandleNut` in `MidValveHandle`: HO_Chrome; `PipeClips` in `Pipe`: HO_MetalBrushed; `RangeBurners` in `Range`: HO_MetalBrushed; `RangeCaps` in `Range`: HO_Iron; `RangeFeet` in `Range`: HO_Rubber; `RangeGrates` in `Range`: HO_Iron; `RangeInlet` in `Range`: HO_Brass; `RangeKnob2Mark` in `RangeKnob2`: HO_PrintWhite; `RangeKnobMark` in `RangeKnob`: HO_PrintWhite; `RangePans` in `Range`: HO_Enamel; `RangePrint` in `Range`: HO_TexGasRange; `RangeTop` in `Range`: HO_MetalBrushed; `RangeTrim` in `Range`: HO_Chrome; `Tiles` in `Wall`: HO_Tile.

| Material | sRGB | Roughness | Metallic | Alpha | Image |
|---|---|---|---|---|---|
| HO_Brass | #D8B66A | 0.32 | 1 | 1 |  |
| HO_Chrome | #E6E7E8 | 0.12 | 1 | 1 |  |
| HO_Counter | #8C8478 | 0.55 | 0 | 1 |  |
| HO_Enamel | #1C1D1F | 0.3 | 0 | 1 |  |
| HO_Glass | #E6F0F2 | 0.05 | 0 | 0.08 |  |
| HO_Grout | #A6A59E | 0.9 | 0 | 1 |  |
| HO_Hose | #8A8C8A | 0.62 | 0 | 1 |  |
| HO_Iron | #3A3B3D | 0.62 | 0 | 1 |  |
| HO_MetalBrushed | #C4C6C8 | 0.36 | 1 | 1 |  |
| HO_PaintGrey | #B4B8B6 | 0.5 | 0 | 1 |  |
| HO_PaintYellow | #D9A520 | 0.55 | 0 | 1 |  |
| HO_PlasticDark | #26282B | 0.48 | 0 | 1 |  |
| HO_PlasticRed | #B4301F | 0.42 | 0 | 1 |  |
| HO_PrintRed | #C02A1C | 0.5 | 0 | 1 |  |
| HO_PrintWhite | #EDEDE8 | 0.55 | 0 | 1 |  |
| HO_Rubber | #1E1F21 | 0.85 | 0 | 1 |  |
| HO_TexGasMeter | #C9CCCC | 0.5 | 0 | 1 | 1212 x 688 px, 10.0 px/mm, ground HO_Label; prints: 가스 계량기, 도시가스 |
| HO_TexGasRange | #1C1D1F | 0.3 | 0 | 1 | 288 x 216 px, 12.0 px/mm, ground HO_Enamel; prints: 꺼짐, 강, 약, 꺼짐, 강, 약 |
| HO_Tile | #ECEAE4 | 0.22 | 0 | 1 |  |
| HO_Wall | #DAD8D0 | 0.75 | 0 | 1 |  |

### Breaker (`HandsOn/Breaker`): 9299 tris, 0.306 x 0.268 x 0.091 m (Unity x, y, z), 407 KB

| Node | Parent | Material | What it is, where its origin is | How the bench moves it (Unity local axes) | Rest localPosition (m) |
|---|---|---|---|---|---|
| `Breaker` |  | (empty) | root on the wall plane under the middle of the box (the box hangs on Unity XY, front toward +Z) | static | 0, 0, 0 |
| `Box` | `Breaker` | HO_PlasticLight | the enclosure; parent of Conduits, Hinges, DeadFront, the six breaker bodies, BreakerRivets and BreakerPrint (the legends on the breaker faces: 켜짐, 꺼짐, 50A, 30A, 시험) | static | 0, 0, 0 |
| `DeadFront` | `Box` | HO_PlasticWhite | white inner panel with the window for the breaker row; parent of WindowFrame, DeadFrontScrews, Labels (printed strip: 주차단기, 누전차단기, 전등, 전열, 주방, 에어컨) and RatingPlate (printed) | static | 0, 0.116, 0.053 |
| `Cover` | `Breaker` | HO_PlasticLight | door, origin on the hinge pin (left edge, mid height); parent of CoverWindow, CoverPrint, CoverSign, CoverSignBolt, CoverLatch | swing: rotate about local Y: 0 = shut, +115 = open toward the viewer (use 0..+120) | 0.152, 0.116, 0.0835 |
| `MainBreaker` | `Box` | HO_PlasticDark | body of the main breaker (주차단기); parent of MainLever | static | 0.0775, 0.138, 0.06 |
| `MainLever` | `MainBreaker` | HO_PlasticLight | lever of the main breaker, origin on its axis | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0, 0, -0.006 |
| `RcdBreaker` | `Box` | HO_PlasticLight | body of the earth-leakage breaker (누전차단기); parent of RcdLever, TestButton | static | 0.0265, 0.138, 0.06 |
| `RcdLever` | `RcdBreaker` | HO_PlasticDark | lever of the earth-leakage breaker | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0.006, 0, -0.006 |
| `TestButton` | `RcdBreaker` | HO_PlasticYellow | yellow test button (시험), origin on the face | press: localPosition.z -0.0015 m from rest, then back | -0.015, 0.005, 0 |
| `BranchBreaker1` | `Box` | HO_PlasticLight | branch breaker body 1 (label 전등); 2 = 전열, 3 = 주방, 4 = 에어컨; each is the parent of its lever | static | -0.012, 0.138, 0.06 |
| `Branch1` | `BranchBreaker1` | HO_PlasticDark | lever of branch 1 | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0, 0, -0.006 |
| `Branch2` | `BranchBreaker2` | HO_PlasticDark | lever of branch 2 | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0, 0, -0.006 |
| `Branch3` | `BranchBreaker3` | HO_PlasticDark | lever of branch 3 | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0, 0, -0.006 |
| `Branch4` | `BranchBreaker4` | HO_PlasticDark | lever of branch 4 | flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down) | 0, 0, -0.006 |

Other nodes (dressing, never animated on their own), as `name` in `parent`: material. `BranchBreaker2` in `Box`: HO_PlasticLight; `BranchBreaker3` in `Box`: HO_PlasticLight; `BranchBreaker4` in `Box`: HO_PlasticLight; `BreakerPrint` in `Box`: HO_TexBreakerFaces; `BreakerRivets` in `Box`: HO_Chrome; `Conduits` in `Box`: HO_PlasticGrey; `CoverLatch` in `Cover`: HO_PlasticGrey; `CoverPrint` in `Cover`: HO_PrintDark; `CoverSign` in `Cover`: HO_PlasticYellow; `CoverSignBolt` in `CoverSign`: HO_PrintDark; `CoverWindow` in `Cover`: HO_Smoke; `DeadFrontScrews` in `DeadFront`: HO_Chrome; `Hinges` in `Box`: HO_PlasticGrey; `Labels` in `DeadFront`: HO_TexBreakerLabels; `RatingPlate` in `DeadFront`: HO_TexBreakerRating; `WindowFrame` in `DeadFront`: HO_PlasticWhite.

| Material | sRGB | Roughness | Metallic | Alpha | Image |
|---|---|---|---|---|---|
| HO_Chrome | #E6E7E8 | 0.12 | 1 | 1 |  |
| HO_PlasticDark | #26282B | 0.48 | 0 | 1 |  |
| HO_PlasticGrey | #6E7276 | 0.5 | 0 | 1 |  |
| HO_PlasticLight | #D9D5C8 | 0.46 | 0 | 1 |  |
| HO_PlasticWhite | #E8E8E4 | 0.4 | 0 | 1 |  |
| HO_PlasticYellow | #E0A814 | 0.4 | 0 | 1 |  |
| HO_PrintDark | #222426 | 0.55 | 0 | 1 |  |
| HO_Smoke | #3A4046 | 0.08 | 0 | 0.42 |  |
| HO_TexBreakerFaces | #D9D5C8 | 0.46 | 0 | 1 | 512 x 340 px, 24.0 px/mm, ground HO_PlasticLight; prints: 켜짐, 꺼짐, 50A, 켜짐, 꺼짐, 30A, 시험, 켜짐, 꺼짐, 켜짐, 꺼짐, 켜짐, 꺼짐, 켜짐, 꺼짐 |
| HO_TexBreakerLabels | #C9CCCC | 0.5 | 0 | 1 | 2032 x 224 px, 9.7 px/mm, ground HO_Label; prints: 주차단기, 누전차단기, 전등, 전열, 주방, 에어컨 |
| HO_TexBreakerRating | #C9CCCC | 0.5 | 0 | 1 | 1496 x 416 px, 12.0 px/mm, ground HO_Label; prints: 세대 분전반, 단상 220V 60Hz |

### Flashlight (`HandsOn/Flashlight`): 9744 tris, 0.165 x 0.038 x 0.085 m (Unity x, y, z), 405 KB

| Node | Parent | Material | What it is, where its origin is | How the bench moves it (Unity local axes) | Rest localPosition (m) |
|---|---|---|---|---|---|
| `Flashlight` |  | (empty) | root on the table under the middle of the torch; the torch lies along Unity X, head toward +X | static | 0, 0, 0 |
| `Body` | `Flashlight` | HO_PlasticYellow | hollow tube (yellow), origin on the body axis; parent of Grip, BodyPrint (printed: 켜짐 / 꺼짐 beside the switch, a cell diagram with + toward the head on the front side), SwitchBezel, Switch, SwitchOff, SwitchOn, Head, SlotA, SlotB | static | 0, 0.019, 0 |
| `Head` | `Body` | HO_PlasticDark | head shell with the knurled ring, origin on the axis; parent of Reflector, BulbBase, Bulb, Lens | static | 0.0402, 0, 0 |
| `Lens` | `Head` | HO_Glass | front glass | static | 0.0494, 0, 0 |
| `Bulb` | `Head` | HO_BulbOff | the lamp, exported OFF (pale frosted glass, no emission) | lamp: on = set the renderer's material to studio.Glow(sRGB #FFF2C8 (warm white), about 3); off = put the imported material back. Never URP Unlit, never Shader.Find | 0.0248, 0, 0 |
| `Switch` | `Body` | HO_PlasticRed | slide switch on top, origin at its centre | slide: localPosition = SwitchOff.localPosition (rest) or SwitchOn.localPosition (0.007 m toward the head, local +X) | 0.015, 0.014, 0 |
| `SwitchOff` | `Body` | (empty) | empty: slider position, off | marker | 0.015, 0.014, 0 |
| `SwitchOn` | `Body` | (empty) | empty: slider position, on | marker | 0.022, 0.014, 0 |
| `TailCap` | `Flashlight` | HO_PlasticDark | screw cap, origin on the axis at its open rim; parent of Spring | unscrew: rotate about local X (any number of turns), then slide along local -X: free of the thread after 0.016 m; TailCapOff marks a pose clear of the tube | -0.044, 0.019, 0 |
| `TailCapOff` | `Flashlight` | (empty) | empty: the cap held 0.055 m behind the tube, same rotation | marker | -0.099, 0.019, 0 |
| `Spring` | `TailCap` | HO_Chrome | contact spring and its seat inside the cap | static | -0.016, 0, 0 |
| `SlotA` | `Body` | (empty) | empty: seated pose of the cell next to the head (+ toward the head) | marker: battery.SetPositionAndRotation(slot.position, slot.rotation) | 0.0247, 0, 0 |
| `SlotB` | `Body` | (empty) | empty: seated pose of the cell next to the tail (+ toward the head) | marker; seat SlotA first: both cells enter from the tail end | -0.0258, 0, 0 |
| `BatteryA` | `Flashlight` | HO_PlasticBlue | AA cell lying in front of the torch, origin at its middle, + nub toward its local +X | free; the wrong way round is the slot rotation times Euler(0,180,0) | 0.004, 0.008, 0.04 |
| `BatteryB` | `Flashlight` | HO_PlasticBlue | second AA cell | free | -0.008, 0.008, 0.058 |

Other nodes (dressing, never animated on their own), as `name` in `parent`: material. `BatteryAMark` in `BatteryA`: HO_PrintWhite; `BatteryAMinus` in `BatteryA`: HO_Chrome; `BatteryAPlus` in `BatteryA`: HO_Chrome; `BatteryBMark` in `BatteryB`: HO_PrintWhite; `BatteryBMinus` in `BatteryB`: HO_Chrome; `BatteryBPlus` in `BatteryB`: HO_Chrome; `BodyPrint` in `Body`: HO_TexTorchBody; `BulbBase` in `Head`: HO_Brass; `Grip` in `Body`: HO_Rubber; `Reflector` in `Head`: HO_Chrome; `SwitchBezel` in `Body`: HO_PlasticDark.

Lamps (exported off, nothing glows in the file): `Bulb` is HO_BulbOff at rest, glows sRGB #FFF2C8 when on.

| Material | sRGB | Roughness | Metallic | Alpha | Image |
|---|---|---|---|---|---|
| HO_Brass | #D8B66A | 0.32 | 1 | 1 |  |
| HO_BulbOff | #C9C5B4 | 0.15 | 0 | 1 |  |
| HO_Chrome | #E6E7E8 | 0.12 | 1 | 1 |  |
| HO_Glass | #E6F0F2 | 0.05 | 0 | 0.08 |  |
| HO_PlasticBlue | #1F4E86 | 0.38 | 0 | 1 |  |
| HO_PlasticDark | #26282B | 0.48 | 0 | 1 |  |
| HO_PlasticRed | #B4301F | 0.42 | 0 | 1 |  |
| HO_PlasticYellow | #E0A814 | 0.4 | 0 | 1 |  |
| HO_PrintWhite | #EDEDE8 | 0.55 | 0 | 1 |  |
| HO_Rubber | #1E1F21 | 0.85 | 0 | 1 |  |
| HO_TexTorchBody | #E0A814 | 0.4 | 0 | 1 | 780 x 284 px, 24.0 px/mm, ground HO_PlasticYellow; prints: 켜짐, 꺼짐 |
<!-- nodes:end -->

## Quality gate results (last build)

What was run on every model after the last build: `qa.py` (the blender-asset-qa gate), `verify_glb.py` (fresh-Blender
re-import) and `preview.py` (the sheets in `previews/`, looked at tile by tile, with the print images in `$WORK/tex`).

- **The gate passes at eps 0.3 mm, not at the skill's default of 1 mm.** At 0.3 mm all four pass with no error other
  than the declared print layers (each model's `LAYERS` table: the stickers that lie 0.15 to 0.2 mm above their ground
  on purpose; `qa.py` moves exactly those pairs to `accepted_layers` and keeps every other pair an error).
- **At the default 1 mm every model fails**, on surfaces that are meant to be closer than 1 mm in a hand-held device
  (run `qa.py ... --eps 0.001` to reproduce). Pair groups reported there, with triangle-pair counts:
  - Radio (27 groups): Grille / GrilleBack 364, Body / BodyMetal 90, Body / ScaleWindow 82, Dial 80, Body / BodyDark
    68, Body / Solar 61, Ant1 / Ant2 60, Ant2 / Ant3 60, Ant3 / Ant4 44, BodyMetal / Solar 44, Body / GrilleBack 38,
    Body / ScalePlate 30, BatteryBay / Body 24, BackLabel / Body 22, PowerWheel / PowerWheelMark 19, BatteryDoor 19,
    BodyDark / BodyMetal 18, BodyDark 18, Crank / CrankPin 12, BatteryBay / BayMarks 12, Ant2 / Ant4 8, BayContacts /
    Body 8, BatteryBay 4, BandSwitch / BodyDark 3, Dial / DialMark 3, Body / VolumeMark 2, Needle / ScaleGlass 2.
  - GasValve (12): MeterDigits / MeterIndex 656 and MeterDigits / MeterRed 126 (raised digits 0.4 mm proud), Grout /
    Tiles 115, Pipe 86, PipeClips 53, Meter / MeterLabel 17, MeterDigits 9, HoseClamps 8, Hose / HoseClamps 6,
    MeterIndex / MeterRed 4, RangeKnob / RangeKnobMark 2, RangeKnob2 / RangeKnob2Mark 2.
  - Breaker (14): Cover / CoverPrint 163 (raised 세대 분전반 0.4 mm proud), Hinges 62, DeadFront / RatingPlate 17,
    DeadFront / Labels 15, CoverLatch 14, each of the six levers 11, CoverSign / CoverSignBolt 8, Cover / CoverSign 6,
    DeadFront / WindowFrame 4.
  - Flashlight (7): Spring / TailCap 124, TailCap 66, Body / Grip 60, Bulb / BulbBase 36, Head 32, Reflector 14,
    Switch 10.
  - Each AA cell (2): jacket / Mark 72, jacket / Minus 24.
  These are wall thicknesses, seats and marks between 0.3 and 1 mm apart, not coincident faces. By depth arithmetic
  they do not fight in the bench camera (near 0.03 m, far 40 m, 24 bit depth: about 0.0005 mm of depth resolution at
  0.5 m and 0.02 mm at 3 m, against separations of 0.15 mm and more), but that is **unproven until seen in Unity**.
- Other results: no floating parts, no inverted or inconsistent normals, no degenerate faces, no zero-area UV faces,
  scale applied, resting on z = 0. After re-import no triangle is wound against its stored normals, no material is
  emissive, every `HO_Tex*` image is an embedded PNG, no glTF extension is required.
- Accepted warnings: "hidden back-to-back faces" where a part is seated in another (rivets, screws, the meter band,
  hose clamps); "UV overlap" on the flat-colour meshes (box projection, nothing is baked into them). The loose AA
  cells are checked on their own because they are meant to lie apart.

## What to check in Unity on the first import

Nothing here has been opened in Unity yet. The `.glb.meta` files beside the models were written by hand from the
settings of `Resources/Minigames/A/Aed.glb.meta` (same importer, node names kept as written, mip maps on) with
anisotropic level 4; Unity may rewrite them on import, which is fine: commit what it leaves.

1. Each prefab has one root named after the file and the node names of the tables below, unchanged.
2. Dropped at the origin: front toward +Z, real size (radio 0.17 m wide, board 0.30 m, wall 1.10 m, torch 0.16 m),
   resting on y = 0.
3. The print: read the radio scale (FM 88 to 108 above, AM 600 to 1600 below), the back label, the breaker strip and
   the meter label while orbiting at the home distance. The stickers must not show as rectangles on the shells (their
   colour is the palette colour of the shell, byte for byte; a visible patch would mean the image got compressed).
4. From the farthest orbit distance look for flicker at: the radio back label, scale, grille and stickers; the tiles
   and the meter digits of the gas wall; the breaker faces and the cover legend; the torch tail cap and stickers.
5. `HO_Glass` (radio scale, meter index, torch lens) and `HO_Smoke` (board door) are transparent and sort acceptably;
   check a player build too, not only the editor.
6. Signs of a few poses: `Cover` rotY +115 opens toward the viewer, `MainLever` rotX +56 points down,
   `MidValveHandle` rotZ -90 swings to the viewer's left, `Antenna` rotZ -90 stands upright, `BatteryDoor` rotX -100
   opens.
7. Lamps: dark at rest; with `studio.Glow` they read as lit against the studio light.

## Changing a model

Edit the `ho_*.py` module, keep its `API` table true (the build asserts names, parents and rest rotations), add a
`POSES` entry for any new moving node, then run commands 1 to 4 and look at the sheet and at `$WORK/tex`. Lettering
under about 6 mm goes through `ho_print.Print` (a plate that carries it with `wrap`, or stickers with `patch` and
`build`, each sticker node declared in `LAYERS`); taller legends may be raised with `ho_kit.text`, which refuses a
string whose fill lost area. Never leave two same-facing surfaces closer than 0.3 mm unless one is a declared print
layer. When a node name or parent of the API changes, change `HandsOnModelsTests.cs` in the same commit.
