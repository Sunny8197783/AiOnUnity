# minigames-a: assets and licences

Workstream minigames-a (CPR, 현관 판단, 압력계, 신고 카드) downloaded **no third-party assets**.

| Path | What | Source | Licence |
|---|---|---|---|
| `Assets/_AiOn/Resources/Minigames/A/Aed.glb` | fictional AED (자동심장충격기, no maker or logo): case with parting-line seam, clamshell lid with a printed inner card, buttons, status light, grille, plug | made in Blender 5.2 by `Tools/minigames-a/build_models.py` | project's own |
| `Assets/_AiOn/Resources/Minigames/A/AedPad.glb` | one AED electrode pad with its lead tab | same script | project's own |
| `Assets/_AiOn/Resources/Minigames/A/DoorHardware.glb` | apartment door lever, inner digital-lock body, door viewer | same script | project's own |
| `Assets/_AiOn/Resources/Minigames/A/Backpack.glb` | dark daypack lying on its back (the traces' bag): piped seams, padded shoulder straps, ladder-lock buckles, webbing tails | same script | project's own |
| `Assets/_AiOn/Scripts/UI/Studio/Polish/Pictograms.cs` | heart-and-bolt mark, bolt, power symbol, pad placement print, glass streak | drawn in code (signed distances) | project's own |
| `Assets/_AiOn/Scripts/UI/Studio/Polish/PolishAudio.cs` | chest press, counting syllable, AED prompt/power/hum/charge/ready/shock, glass tap, kick/break, resolve | synthesised in code | project's own |

The AED label text on and inside the lid ("자동심장충격기", "AED") and the word "전원" are drawn at run time with the project's
existing Pretendard font (already listed in `Assets/_AiOn/ThirdParty/THIRD_PARTY.md`, SIL OFL 1.1). No attribution
lines need adding to the in-game credits for this workstream.
