# Renders a quick look at each downloaded Poly Haven model (to choose which items use them).
import sys, os, bpy
sys.path.insert(0, os.path.dirname(__file__))
import mgb

args = sys.argv[sys.argv.index('--') + 1:]
src, out = args[0], args[1]
for d in sorted(os.listdir(src)):
    blend = [f for f in os.listdir(os.path.join(src, d)) if f.endswith('.blend')]
    if not blend:
        continue
    mgb.reset(32)
    obs = mgb.append_blend(os.path.join(src, d, blend[0]))
    meshes = [o for o in obs if o.type == 'MESH']
    lo, hi = mgb.bounds(meshes)
    s = max(hi - lo)
    mgb.studio(scale=max(0.3, s * 2), center=(lo + hi) / 2)
    mgb.shadow_catcher(size=s * 10, z=lo.z)
    mgb.ortho_frame(meshes, (2, 2), tilt_deg=40, res=128)
    mgb.render(os.path.join(out, d + '.png'))
    print('dims', d, [round(x, 3) for x in (hi - lo)], len(meshes), [o.name for o in meshes][:4])
