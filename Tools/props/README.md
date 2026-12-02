# Props realism pass (소품 사실화) — offline tools

The town's primitive street props (outdoor AC condensers on the ground and on the villa walls, hydrants, park benches
and bins) are swapped at run time for CC0 Poly Haven scans, and the flat roofs get water tanks, TV aerials, vent pipes,
condenser rows, 장독대 jar clusters and drying racks. Runtime: `Assets/_AiOn/Scripts/Levels/Realism/` (`LevelRealism`, attached by `LevelDecals`).
Editor: **AiOn → Props → Build Realism Pass** (`RealismPropsBuilder` in `Scripts/Editor/LevelBuilder.cs`) turns the
models below into `Resources/Props/Realism/<kind>.prefab` with a LODGroup.

## Rebuild everything

```bash
# 1. fetch the Poly Haven 1k glTF sets (CC0) into a fresh, empty folder outside the repo
python -I -X utf8 Tools/props/fetch_polyhaven.py <raw_dir> 1k exterior_aircon_unit fire_hydrant modular_street_seating metal_trash_can
# 2. prepare (decimate, assemble, LOD nodes, origin bottom centre, front -Y)
blender -b --factory-startup --python-exit-code 1 -P Tools/props/prep_polyhaven.py -- <raw_dir> <out_dir>
blender -b --factory-startup --python-exit-code 1 -P Tools/props/make_rooftop.py -- <out_dir>
# 3. alpha-test the AC grille (RGBA base colour: 02_diff + opacity), prefix the material names, copy into the project
python -I Tools/props/finalize_glb.py <out_dir>/ac_unit.glb Assets/_AiOn/Art/Props/Realism/ac_unit.glb <raw_dir>/exterior_aircon_unit/textures
python -I Tools/props/finalize_glb.py <out_dir>/hydrant.glb Assets/_AiOn/Art/Props/Realism/hydrant.glb   # same for the others
# 4. placement table from the level model and layout
python -I Tools/props/extract_realism.py town
# 5. review: one sheet per model, and the town with the swaps (both headless)
blender -b --factory-startup -P Tools/props/review_glb.py -- Assets/_AiOn/Art/Props/Realism/ac_unit.glb review_ac.png
blender -b --factory-startup -P Tools/props/preview_realism.py -- Assets/_AiOn/Art/Levels/town.glb   Assets/_AiOn/Resources/Props/Realism/realism_town.json Assets/_AiOn/Art/Props/Realism <out_dir>   '{"park":{"eye":[-8,1.7,12],"look":[-12,0.5,20],"lens":28}}'
```

## Files

| File | What |
| --- | --- |
| `fetch_polyhaven.py` | Poly Haven API download (glTF set + its textures, author info) |
| `preview_realism.py` | Blender render of a level with the table applied (hidden primitives, placed models) |
| `glbtri.py` | numpy glTF-binary reader: world-space triangles per mesh node, node path, material |
| `prep_polyhaven.py` | Poly Haven model → game prop (recipes per prop) |
| `make_rooftop.py` | the project's own rooftop models (water tank, aerial, vent, onggi jar cluster, drying rack) |
| `finalize_glb.py` | MASK grille with an RGBA base colour (glTF takes MASK alpha from base colour A), `realism_` material names |
| `extract_realism.py` | finds the primitives in `town.glb` and writes `realism_town.json` (hide rules + placements) |
| `rooftop.py` | roof detection, occupancy grid and seeded scatter (called by `extract_realism.py`) |
| `review_glb.py` | QA contact sheet (EEVEE + wireframe, four angles per LOD) |

## Rules the table keeps (EditMode `PropsRealismTests`)

- A primitive mesh is hidden only if its replacement prefab exists and the mesh matches material, triangle count and
  bounds exactly, so a missing or rebaked asset leaves the original visible instead of a hole.
- No prop gets a collider. Every swapped ground prop stands inside the layout's own solid box for that prop
  (`hydrant`, `bench`, `bin`, `ac`); the rooftop clutter is above any walk zone. The one bin the original stood inside
  a bench is left out rather than moved outside every collision box.
- Coordinates are Unity's (x, y, -z of the original), yaw in degrees with the model's front on +z. An optional sixth
  element names the level node the prop is parented under (the strike villa's two units hide with the villa).
- A condenser against a building wall turns its back (coil) to the wall, whichever way the original's feet pointed.
- Cost: the pass follows the quality tier (none on ultralow, rooftop clutter from medium) and static-batches the props
  at run time, except the condensers' near LOD (see `RealismKinds`).
