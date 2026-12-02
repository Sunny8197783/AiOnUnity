# minigames-b: third-party material

All pictures under `Assets/_AiOn/Resources/Minigames/B/` are offline Cycles renders made for this project in Blender 5.2
by `Tools/minigames-b/blender/items.py` and `plates.py` (labels by `Tools/minigames-b/labels.py`, installed by
`Tools/minigames-b/install.py`). Most models are built in code by those scripts (project-original). Five items use CC0
models from Poly Haven as their geometry and textures; only the rendered pictures ship in the game, not the models.

| Used for (rendered picture) | Source asset | Source URL | Licence | Attribution |
|---|---|---|---|---|
| `Items/first_aid.png` (구급함) | Poly Haven "Medical Box" (`medical_box`, 1k) | https://polyhaven.com/a/medical_box | CC0 1.0 | not required (credit: Poly Haven) |
| `Items/aid_glasses.png` (여분 안경, the glasses) | Poly Haven "Round Spectacles" (`round_spectacles`, 1k) | https://polyhaven.com/a/round_spectacles | CC0 1.0 | not required (credit: Poly Haven) |
| `Items/aid_memo.png` (필담 메모장, the pad) | Poly Haven "Office Notepads" (`office_notepads`, yellow pad only, 1k) | https://polyhaven.com/a/office_notepads | CC0 1.0 | not required (credit: Poly Haven) |
| `Items/water_jug.png` (물통) | Poly Haven "Plastic Bottle Gallon" (`plastic_bottle_gallon`, 1k) | https://polyhaven.com/a/plastic_bottle_gallon | CC0 1.0 | not required (credit: Poly Haven) |
| `Items/tape.png` (청테이프, shape only, re-materialled) | Poly Haven "Medical Tape" (`medical_tape`, 1k) | https://polyhaven.com/a/medical_tape | CC0 1.0 | not required (credit: Poly Haven) |

| `Plates/bag_interior.png` (the bag's lining) | Poly Haven "Stretch Poplin" (`stretch_poplin`, 1k diffuse and roughness; used as weave variation and bump) | https://polyhaven.com/a/stretch_poplin | CC0 1.0 | not required (credit: Poly Haven; photography colormass, processing Rico Cilliers) |
| `Plates/bag_interior.png`, `bag_lid.png`, `backpack_0..4.png` (the bag's navy shell, piping, webbing, straps), `Items/clothes.png` (the trousers) | Poly Haven "Bi Stretch" (`bi_stretch`, 1k diffuse and roughness) | https://polyhaven.com/a/bi_stretch | CC0 1.0 | not required (credit: Poly Haven; photography colormass, processing Rico Cilliers) |
| `Items/clothes.png` (the T-shirt, its rib collar, the socks) | Poly Haven "Cotton Jersey" (`cotton_jersey`, 1k diffuse and roughness) | https://polyhaven.com/a/cotton_jersey | CC0 1.0 | not required (credit: Poly Haven; photography colormass, processing Rico Cilliers) |

The three cloth scans are used only inside the offline renders (their colour is replaced by the bag's own tint; only the
thread-to-thread variation, the roughness and a bump from the weave are kept). The scans themselves do not ship.

Downloaded from `https://api.polyhaven.com/files/<id>` -> `https://dl.polyhaven.org/file/ph-assets/Models/blend/1k/...`
(no login); the cloth scans from `https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/<id>/<id>_<map>_1k.jpg`.
Raw downloads stayed in the session scratchpad and are not in the repository.

Printed labels on the rendered items (생수 "연무샘", 참치, 즉석밥, 라면, 건빵, 물티슈, 부탄가스, 비상금 envelope,
비상연락처 card, the fictional 신분증 marked "게임 속 가상", 주민등록표 사본, 대용량 봉투, the radio face, 보청기 전지)
are drawn by `labels.py` with Pretendard Bold (SIL OFL 1.1, already in the project: `Resources/Fonts/Pretendard-LICENSE.txt`;
the OFL allows text set in the font to be used in images). Every brand-like name is fictional (연무 is the game's town);
no real brand, logo, banknote design or ID-card design is reproduced.

The sounds added by this workstream (`Scripts/UI/Polish/TactileAudio.cs`, `RadioStatic.cs`, `BreathSound.cs`) are
synthesized in code; no recordings.
