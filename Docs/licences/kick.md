# Workstream kick — ending epilogues: assets and licences

No third-party asset was downloaded or added by this workstream.

| Path | What | Source | Licence |
|---|---|---|---|
| `Assets/_AiOn/Audio/Music/Resources/EpilogueMusic/epi_bus.ogg` (1.8 MB) | Epilogue score, 「남쪽에서 온 편지」 | Synthesised by `Tools/music/epilogue_score.py` (numpy additive piano + string pads + synthetic hall reverb; no samples) | Project's own work (same licence as the project) |
| `…/epi_stay.ogg` (1.9 MB) | Epilogue score, 「지킨 사람」 | same | Project's own work |
| `…/epi_seoyeon.ogg` (1.9 MB) | Epilogue score, 「같은 속도로」 | same | Project's own work |
| `…/epi_volunteer.ogg` (1.9 MB) | Epilogue score, 「남은 손」 | same | Project's own work |
| `…/epi_walk.ogg` (1.9 MB) | Epilogue score, 「국도의 끝」 | same | Project's own work |
| `…/epi_missed.ogg` (2.1 MB) | Epilogue score, 「두 번째 버스」 | same | Project's own work |

Rendering: `python -I Tools/music/epilogue_score.py Assets/_AiOn/Audio/Music/Resources/EpilogueMusic` (about 70 s per cue;
ffmpeg's libvorbis encodes the 48 kHz stereo WAV at quality 5). Credit line for the in-game credits, if wanted:
"엔딩 음악: 경보 이전 팀(직접 합성)".
