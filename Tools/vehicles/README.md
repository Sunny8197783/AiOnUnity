# Vehicle generator

Builds the game's realistic vehicles (no brand anywhere) and exports them for Unity.

    python -I Tools/vehicles/make_textures.py Assets/_AiOn/Art/Vehicles/Textures
    "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b --factory-startup --python-exit-code 1 ^
        -P Tools/vehicles/build_vehicles.py -- --out Assets/_AiOn/Art/Vehicles [--review <folder>] [--only Sedan Bus]

Then in Unity: **AiOn → Vehicles → Build Vehicle Prefabs** (`Editor/VehicleBuilder.cs`) makes `Resources/Vehicles/*.prefab`.

| File | What |
|---|---|
| `spec.py` | dimensions, body station profiles, shared UV projection of the panel textures |
| `vlib.py` | lattice-cage bodies (subdivision + creases), arch booleans, inset glass and lamps, wheels, mesh helpers |
| `build_vehicles.py` | sedan, hatchback, SUV; review renders (EEVEE, city HDRI), QA (`blender-asset-qa`), FBX export |
| `build_more.py` | 1-ton cab-over truck, city bus (doors, LED signs, roof pods), bicycles, delivery scooter |
| `make_textures.py` | panel seams, lamps, grille, Korean-format fictional plates, bus livery and LED sign |

Per vehicle the FBX holds `Body_LOD0..2` (bicycles and the scooter `Body_LOD0..1`), `Interior_LOD0`, wheel pivots
`Wheel_FL/FR/RL/RR` with a `_LOD0` mesh under each (they spin and steer), and on the bus door pivots `Door_F0/F1/M0/M1`.
The wheels' LOD1/LOD2 meshes are joined into `Body_LOD1/2` and the materials folded (`vlib.LOD_MERGE`), so a car past
15 m is one renderer with 6-8 submeshes: about 140 cars share the town.

Head lamps and grilles are per-model cells of one atlas (`spec.cell`, `make_textures.head_lamp` / `grille`): one
material for every car, each model with its own modern LED lamp signature (sedan: wrap-around lamps with a hooked DRL
over a wide grille; SUV: full-width LED strip with the main lamps low in the bumper; hatchback: boomerang DRL over a low
mouth; 1-ton truck: corner lamps over a tall black bumper under a raked windscreen).

LOD distances are set in metres in `VehicleBuilder.Models` (converted with `VehicleLook.LodHeight`, which accounts for
the PC quality level's lodBias 2): cars LOD0 to 15 m, LOD1 to 45 m (inside the 50 m shadow distance), LOD2 to 220 m. Material names
(`M_Paint`, `M_Glass`, `M_HeadLamp`, ...) are what the Unity builder maps to its URP materials.

The FBX keeps Blender's axis conversion (`bake_space_transform` off: with it the wheel meshes left their pivots in a
round-trip check); Unity bakes it on import (`ModelImporter.bakeAxisConversion`, set by `VehicleAssetImport`).
