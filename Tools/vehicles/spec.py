"""
Vehicle dimensions and body profiles shared by the Blender builder (build_vehicles.py) and the texture maker
(make_textures.py, which draws panel seams and the bus livery in the same UV projection the builder uses).

Frame: metres; f runs along the body from the front bumper (f = 0) to the rear (f = L); z is up from the ground; the
Blender mesh is centred (y = f - L/2, the front at -Y, which Unity's FBX import turns into +Z).

A body is a lattice cage (see vlib.lattice_body): per station the side profile has 7 rows k = 0..6
(rocker, sill, door middle, shoulder, window bottom, window top, roof edge); `cab` 1 means a cabin (rows 4/5 frame the
side window), 0 a hood or deck (rows 4/5 round the shoulder into the top).
Station tuple: (f, zb, belt, top, crown, hw, hwt, cab) - zb bottom of the side, belt the shoulder line, top the roof
edge (row 6), crown how much the top bulges at the centre line, hw the half width of the body, hwt of the top.
"""

# Real-world references (no brand): Korean mid-size sedan ~4.8 x 1.83 x 1.45 m, wheelbase 2.84; compact SUV ~4.6 x 1.86 x
# 1.66, wb 2.75; compact hatchback ~4.05 x 1.78 x 1.45, wb 2.65; 1-ton cab-over truck ~5.1 x 1.74 x 1.97, wb 2.64; city
# low-floor bus ~11.0 x 2.49 x 3.15 (3.3 with the roof pods), wb 5.85.

SEDAN = dict(
    name="Sedan", L=4.75, W=1.83, H=1.45,
    axles=(0.93, 3.77), tyre_r=0.335, tyre_w=0.225, rim_r=0.229, track=0.795, arch_r=0.385,
    nx=4,
    stations=[
        # f     zb    belt  top   crown hw     hwt   cab
        (0.00, 0.36, 0.70, 0.76, 0.02, 0.770, 0.700, 0),
        (0.08, 0.30, 0.76, 0.83, 0.03, 0.845, 0.750, 0),
        (0.30, 0.27, 0.79, 0.875, 0.05, 0.895, 0.790, 0),
        (0.62, 0.25, 0.81, 0.90, 0.06, 0.912, 0.810, 0),
        (0.93, 0.25, 0.83, 0.93, 0.06, 0.915, 0.825, 0),
        (1.27, 0.23, 0.86, 0.965, 0.06, 0.915, 0.835, 0),
        (1.62, 0.21, 0.89, 1.00, 0.06, 0.915, 0.845, 0),
        (2.02, 0.21, 0.92, 1.24, 0.05, 0.915, 0.770, 0.6),
        (2.42, 0.21, 0.93, 1.41, 0.04, 0.915, 0.700, 1),
        (2.72, 0.21, 0.94, 1.445, 0.035, 0.915, 0.695, 1),
        (3.00, 0.21, 0.95, 1.45, 0.035, 0.915, 0.695, 1),
        (3.10, 0.21, 0.955, 1.45, 0.035, 0.915, 0.695, 1),
        (3.50, 0.22, 0.965, 1.415, 0.035, 0.912, 0.705, 1),
        (3.82, 0.24, 0.975, 1.25, 0.04, 0.905, 0.760, 0.5),
        (4.12, 0.27, 0.985, 1.08, 0.05, 0.895, 0.830, 0),
        (4.40, 0.29, 0.975, 1.065, 0.05, 0.885, 0.830, 0),
        (4.64, 0.32, 0.93, 1.03, 0.04, 0.850, 0.790, 0),
        (4.75, 0.37, 0.85, 0.95, 0.02, 0.770, 0.700, 0),
    ],
    # stations (indices) that bound the glass: windshield cowl->Atop, side windows cowl->B0 and B1->C, rear glass C->deck
    cowl=6, atop=8, b0=10, b1=11, ctop=12, deck=14, rear_glass="top", tail_slant=0.0,
    nose_bulge=0.10, tail_bulge=0.06,
    # seams drawn on the panel texture: door cut lines (f at the belt, f at the sill), hood/trunk lines (f)
    doors=[(1.66, 1.71), (3.04, 3.04), (3.96, None)], hood_f=1.58, hood_front=0.30, trunk_f=4.10, trunk_rear=4.62,
    handles=(2.62, 3.66), mirror_f=1.83, cladding=False,
    lamp_rows=(2, 3), tail_rows=(2, 3),
    # slim wrap-around lamps over a wide grille that runs down into a full-width lower intake
    head={2: "outer"}, head_wrap=2, wrap_rows=(2,), grille={1: "all", 2: "inner"},
)

SUV = dict(
    name="Suv", L=4.62, W=1.87, H=1.67,
    axles=(0.92, 3.67), tyre_r=0.366, tyre_w=0.235, rim_r=0.229, track=0.81, arch_r=0.425,
    nx=4,
    stations=[
        (0.00, 0.42, 0.80, 0.88, 0.02, 0.800, 0.730, 0),
        (0.08, 0.36, 0.88, 0.97, 0.03, 0.870, 0.780, 0),
        (0.30, 0.33, 0.94, 1.04, 0.04, 0.915, 0.820, 0),
        (0.62, 0.31, 0.97, 1.075, 0.05, 0.930, 0.840, 0),
        (0.92, 0.31, 0.99, 1.10, 0.05, 0.935, 0.850, 0),
        (1.25, 0.29, 1.01, 1.125, 0.05, 0.935, 0.858, 0),
        (1.52, 0.28, 1.03, 1.15, 0.05, 0.935, 0.862, 0),
        (1.90, 0.27, 1.04, 1.42, 0.05, 0.935, 0.790, 0.6),
        (2.24, 0.27, 1.03, 1.62, 0.04, 0.935, 0.760, 1),
        (2.60, 0.27, 1.04, 1.665, 0.035, 0.935, 0.755, 1),
        (2.92, 0.27, 1.05, 1.67, 0.035, 0.935, 0.755, 1),
        (3.02, 0.27, 1.055, 1.67, 0.035, 0.935, 0.755, 1),
        (3.70, 0.28, 1.07, 1.655, 0.035, 0.930, 0.755, 1),
        (4.18, 0.30, 1.08, 1.635, 0.035, 0.925, 0.750, 1),
        (4.46, 0.33, 1.07, 1.60, 0.03, 0.905, 0.735, 1),
        (4.62, 0.42, 1.05, 1.50, 0.02, 0.815, 0.680, 1),
    ],
    # SUV: a hatch; side glass runs to the D-pillar (ctop), the tailgate glass is the rear cap's window row
    cowl=6, atop=8, b0=10, b1=11, ctop=13, deck=None, rear_glass="cap", tail_slant=0.28,
    nose_bulge=0.08, tail_bulge=0.05,
    doors=[(1.56, 1.60), (2.95, 2.95), (3.86, None)], hood_f=1.48, hood_front=0.30, trunk_f=None, trunk_rear=None,
    handles=(2.50, 3.55), mirror_f=1.72, cladding=True, roof_rails=True,
    lamp_rows=(2, 3), tail_rows=(2, 3),
    # split lighting: a full-width LED strip on the hood line, the main lamps low in the bumper corners, a tall grille
    head={3: "all", 2: "outer", 1: "outer"}, head_wrap=0, wrap_rows=(), grille={1: "inner", 2: "inner"},
)

HATCH = dict(
    name="Hatch", L=4.05, W=1.78, H=1.45,
    axles=(0.86, 3.51), tyre_r=0.316, tyre_w=0.205, rim_r=0.203, track=0.775, arch_r=0.365,
    nx=4,
    stations=[
        (0.00, 0.34, 0.62, 0.68, 0.02, 0.750, 0.680, 0),
        (0.08, 0.29, 0.69, 0.76, 0.03, 0.820, 0.730, 0),
        (0.28, 0.26, 0.76, 0.84, 0.05, 0.870, 0.775, 0),
        (0.58, 0.25, 0.80, 0.89, 0.06, 0.885, 0.795, 0),
        (0.86, 0.25, 0.83, 0.93, 0.06, 0.890, 0.805, 0),
        (1.18, 0.23, 0.86, 0.97, 0.06, 0.890, 0.815, 0),
        (1.45, 0.22, 0.88, 1.00, 0.06, 0.890, 0.820, 0),
        (1.84, 0.22, 0.91, 1.25, 0.05, 0.890, 0.750, 0.6),
        (2.20, 0.22, 0.92, 1.42, 0.04, 0.890, 0.690, 1),
        (2.48, 0.22, 0.93, 1.45, 0.035, 0.890, 0.685, 1),
        (2.78, 0.22, 0.94, 1.45, 0.035, 0.890, 0.685, 1),
        (2.88, 0.22, 0.945, 1.45, 0.035, 0.890, 0.685, 1),
        (3.42, 0.23, 0.96, 1.425, 0.035, 0.885, 0.690, 1),
        (3.86, 0.26, 0.97, 1.39, 0.03, 0.870, 0.690, 1),
        (4.05, 0.37, 0.95, 1.32, 0.02, 0.780, 0.650, 1),
    ],
    cowl=6, atop=8, b0=10, b1=11, ctop=12, deck=None, rear_glass="cap", tail_slant=0.35,
    nose_bulge=0.09, tail_bulge=0.04,
    doors=[(1.50, 1.54), (2.82, 2.82), (3.62, None)], hood_f=1.42, hood_front=0.28, trunk_f=None, trunk_rear=None,
    handles=(2.40, 3.30), mirror_f=1.66, cladding=False,
    lamp_rows=(2, 3), tail_rows=(2, 3),
    # a clean body-coloured nose between swept lamps, the grille a wide low mouth
    head={2: "outer"}, head_wrap=2, wrap_rows=(2,), grille={0: "inner", 1: "all"},
)

# 1-ton cab-over truck: cab body (lattice) plus a cargo deck with drop sides (built separately)
TRUCK = dict(
    name="Truck", L=5.10, W=1.74, H=1.97,
    axles=(0.98, 3.62), tyre_r=0.33, tyre_w=0.195, rim_r=0.19, track=0.735, arch_r=0.37,
    rear_tyre_r=0.29, rear_tyre_w=0.165, rear_dual=True, wheel_style="steel",
    cab_len=1.66, deck_f=1.74, deck_z=0.80, gate_h=0.40,
    nx=4,
    stations=[
        # f     zb    belt  top   crown hw     hwt    cab
        (0.00, 0.36, 0.96, 1.13, 0.02, 0.835, 0.760, 0),
        (0.09, 0.31, 0.99, 1.21, 0.03, 0.862, 0.790, 0),
        (0.52, 0.29, 1.04, 1.92, 0.04, 0.870, 0.790, 1),
        (0.70, 0.29, 1.04, 1.97, 0.05, 0.870, 0.800, 1),
        (0.98, 0.29, 1.04, 1.98, 0.05, 0.870, 0.800, 1),
        (1.30, 0.32, 1.04, 1.975, 0.05, 0.870, 0.800, 1),
        (1.56, 0.34, 1.04, 1.96, 0.05, 0.865, 0.795, 1),
        (1.66, 0.38, 1.03, 1.92, 0.03, 0.845, 0.770, 1),
    ],
    nose_bulge=0.035, tail_bulge=0.0, windscreen=1,
)

BUS = dict(
    name="Bus", L=11.0, W=2.49, H=3.12,
    axles=(2.45, 8.30), tyre_r=0.48, tyre_w=0.275, rim_r=0.286, track=1.03, arch_r=0.56, rear_dual=True,
    doors=((0.32, 1.32), (5.05, 6.30)),  # f ranges of the front and middle door on the right (curb) side
    floor_z=0.36, window=(1.12, 2.62), roof=2.98,
    sign_text="임시 대피 수송", operator="연무운수", route="임시",
)

BIKE = dict(name="Bicycle", wheel_r=0.34, wheelbase=1.06, saddle_z=0.98, bar_z=1.02)
SCOOTER = dict(name="Scooter", L=1.93, W=0.74, H=1.15, wheel_r=0.28, wheelbase=1.31)


def uv_side(f, z, L, H):
    """Panel-texture UV of a point on a side face: u along the body, v up (v 0..0.5)."""
    return f / L, 0.5 * z / H


def uv_top(f, x, L, W):
    return f / L, 0.5 + 0.3 * (x + W / 2) / W


def uv_front(x, z, W, H):
    return 0.5 * (x + W / 2) / W, 0.8 + 0.2 * z / H


def uv_rear(x, z, W, H):
    return 0.5 + 0.5 * (x + W / 2) / W, 0.8 + 0.2 * z / H


# Lamp and grille atlases (make_textures: T_HeadLamp / T_HeadLamp_E / T_Grille, 1024 x 1024 = 2 x 4 cells of 512 x 256):
# one material serves every vehicle while each model keeps its own lamp and grille graphics.
CELL_INDEX = {"Sedan": 0, "Hatch": 1, "Suv": 2, "Truck": 3, "Bus": 4}


def cell(model):
    """(u0, v0, u1, v1) of a model's cell; cell 0 is the top-left."""
    i = CELL_INDEX[model]
    col, row = i % 2, i // 2
    v1 = 1.0 - row * 0.25
    return (col * 0.5, v1 - 0.25, col * 0.5 + 0.5, v1)
