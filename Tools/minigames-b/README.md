# minigames-b art tools

Offline Blender 5.2 (Cycles) renders for the minigame screens: every bag item as a photograph at its bag-grid aspect,
and the "plates" the screens draw their live parts on (the bag's lining and lid with the zipper, the backpack at five
fill levels, the phone, the radio body and knob). Output goes to `Assets/_AiOn/Resources/Minigames/B/`, read by
`Scripts/UI/Polish/MinigameArt.cs`.

```
python -I labels.py ../../Assets/_AiOn/Resources/Fonts/Pretendard-Bold.ttf <scratch>/labels
blender -b --factory-startup -P blender/items.py -- <scratch>/labels <polyhaven dir> <scratch>/items [ids...] [--tex <cloth scans>] [--blend <file>]
blender -b --factory-startup -P blender/plates.py -- <scratch>/plates tex=<cloth scans> [save=<blend dir>] [bag lid zipper backpack phone radio knob]
python -I install.py <scratch>/items <scratch>/plates ../..
python -I sheet.py <scratch>/items <scratch>/review.png 100      # contact sheet for review
python -I cards.py <item png dir>                                # lift the shadow catcher's faint card off item photos (install.py does it too)
```

`<cloth scans>` holds the Poly Haven CC0 cloth scans `stretch_poplin`, `bi_stretch` and `cotton_jersey`
(`<id>_diff_1k.jpg`, `<id>_rough_1k.jpg`, from `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/<id>/`). Without
them the bag falls back to a procedural weave, which reads as flat colour at these sizes. `save=` keeps each plate's
.blend so it can go through the asset QA (`qa_check.py --profile render --no-uv --eps 0.0003`: these scenes are built at
1 unit = 1000 px, so the z-fight distance is scaled down).

`<polyhaven dir>` holds the CC0 models the items script appends (`medical_box`, `round_spectacles`, `office_notepads`,
`plastic_bottle_gallon`, `medical_tape`, each `<id>/<id>_1k.blend` with its `textures/`), fetched from
`https://api.polyhaven.com/files/<id>` (see `Docs/licences/minigames-b.md`). `install.py` writes a `.meta` only for a new
picture, so re-running keeps the GUIDs. The phone picture's geometry (900 x 1540 px, body 868 x 1500, screen cut-out
813 x 1445, all centred) is mirrored in `MinigameArt.PhonePixels`/`PhoneBodyPixels`/`PhoneScreenPixels`; change both
together.
