# Third-party assets: crowd workstream (crowd wave 2)

For the integrator to merge into `Assets/_AiOn/ThirdParty/THIRD_PARTY.md` (the Rocketbox avatar row).

| Path | Source | Version | Licence | Attribution / modifications |
|---|---|---|---|---|
| `Art/People/Rocketbox/<Avatar>/` for 14 more avatars: Male_Adult_02, Male_Adult_07, Male_Adult_08, Male_Adult_14, Business_Male_01, Business_Male_06, Business_Male_07, Female_Adult_05, Female_Adult_07, Female_Adult_09, Female_Adult_11, Female_Adult_14, Business_Female_02, Business_Female_04 (the crowd presets crowd7..crowd20; about 43 MB together with their colourways) | Microsoft Rocketbox Avatar Library, https://github.com/microsoft/Microsoft-Rocketbox (`Assets/Avatars/{Adults,Professions}/<Avatar>/Export/<Avatar>_facial.fbx` and `Textures/*.tga`, fetched from raw.githubusercontent.com on 2026-12-01) | master @ `0943055db6ec570bcef9f2c8b41c9e5467c808f9` (2022-10-02) | MIT (`Art/People/Rocketbox/LICENSE.md` already in the repository covers them) | Copyright (c) 2020 Microsoft. Avatars by the Rocketbox team (Markus Wojcik) and Microsoft Research. Modified exactly like the existing crowd avatars (`Tools/people-anim/fix_model.py --no-shapes`, `prep_textures.py`): models rebuilt from the facial FBX (turned to face +Z, transforms applied, thighs and clavicles re-parented for Humanoid, hair cards double-sided with bent normals, no blendshapes), textures converted (colour/normal JPG 1024, metallic/smoothness PNG 512, hair cards PNG 1024, glasses 512), every iris recoloured dark brown. Same citation as the existing row (Gonzalez-Franco et al. 2020, doi:10.3389/frvir.2020.561558). |
| `Art/People/Rocketbox/<Avatar>/Textures/<prefix>_body_o1_color.jpg`, `_o2_color.jpg` for all 20 crowd avatars (the 6 existing and the 14 above; 40 files, about 7 MB) and `<prefix>_head_hd_color.jpg` for Female_Adult_08, Male_Adult_01, Male_Adult_02, Male_Adult_08, Female_Adult_09, Female_Adult_14, Business_Female_04 | Derived from the Rocketbox body and head colour maps above (same licence) | — | MIT (derivative) | Modified: clothing recoloured into two colourways per avatar (skin, hair and the UV fill untouched; `Tools/people-anim/outfits.py`), light-brown hair painted on the scalp darkened (`outfits.py --hair-dark`). |

No other downloads. Raw files (FBX, TGA, preview PNGs) stayed in the session scratchpad and are not in the repository.
Previews of the whole library (`Assets/Avatars/*/<Avatar>.png`) were downloaded only to choose the avatars.

Suggested replacement text for the THIRD_PARTY.md Rocketbox row's first cell: "Microsoft Rocketbox Avatar Library: 28
avatars (heroes Male_Adult_03/09/10, Female_Adult_12, Business_Male_02, Business_Female_03, Medical_Female_01,
Security_Male_01; crowd Male_Adult_01/02/07/08/14/20, Female_Adult_03/05/07/08/09/11/14, Business_Male_01/04/06/07,
Business_Female_02/04, Sports_Female_02)", and add to its modifications: "crowd avatars recoloured into two extra
colourways each and light-brown hair darkened in a variant (`Tools/people-anim/outfits.py`)".
