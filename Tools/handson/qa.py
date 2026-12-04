# Runs the blender-asset-qa gate (qa_check.py of that skill) on one built model:
#
#   blender -b <work>/Radio.blend --python-exit-code 1 -P Tools/handson/qa.py -- --name Radio --skill <.../blender-asset-qa/scripts> [--eps 0.0003]
#
# The fixed part of the model is checked as one asset (profile "game"); each loose part (the AA cells that rest beside
# the device) is checked on its own, because a part that is meant to lie apart is otherwise reported as floating.
#
# Two things differ from the skill's defaults, and both are reported in the output instead of being hidden:
#   eps     the z-fight distance is 0.3 mm, not 1 mm. These are hand-held devices: bezels, door rebates and label
#           plates are 0.4 to 0.9 mm thick, so at 1 mm every model fails on surfaces that are meant to be that close
#           (the skill itself says to lower eps for small objects). Run with --eps 0.001 to see that list.
#   layers  the module's LAYERS table names the print stickers that lie 0.15 to 0.2 mm above their ground on purpose
#           (ho_print.py). A z-fight report for exactly such a pair is moved from the errors to "accepted_layers";
#           any other pair is still an error.
import argparse
import importlib
import json
import os
import sys
from collections import Counter

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
MODELS = {"Radio": "ho_radio", "GasValve": "ho_gas", "Breaker": "ho_breaker", "Flashlight": "ho_flashlight"}


class _All(Counter):
    """qa_check lists only the 20 largest groups of pairs; the gate must see every one."""

    def most_common(self, n=None):
        return super().most_common(None)


def family(ob):
    out = [ob]
    for c in ob.children:
        out += family(c)
    return out


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--skill", required=True)
    ap.add_argument("--eps", type=float, default=0.0003)
    a = ap.parse_args(argv)
    sys.path.insert(0, a.skill)
    import qa_check
    qa_check.Counter = _All
    mod = importlib.import_module(MODELS[a.name])
    layers = {frozenset(pair.split("<->")): why for pair, why in getattr(mod, "LAYERS", [])}
    loose = {}
    for n in mod.LOOSE:
        loose[n] = [o.name for o in family(bpy.data.objects[n]) if o.type == "MESH"]
    apart = {n for names in loose.values() for n in names}
    fixed = [o.name for o in bpy.data.objects if o.type == "MESH" and o.name not in apart]
    groups = [("fixed", fixed)] + list(loose.items())
    ok = True
    out = {}
    seen = set()
    for label, names in groups:
        r = qa_check.run(objects=names, profile="game", eps=a.eps)
        accepted, errors = [], list(r["errors"])
        for z in r["zfighting"]:
            key = frozenset(z["where"].split("<->"))
            if key in layers:
                seen.add(key)
                accepted.append("%s (%d tri pairs): %s" % (z["where"], z["tri_pairs"], layers[key]))
                errors = [e for e in errors if not e.startswith("z-fighting: %s (" % z["where"])]
        ok = ok and not errors
        out[label] = {"pass": not errors, "errors": errors, "accepted_layers": accepted, "warnings": r["warnings"],
                      "ground_z": r["ground_z"], "tris": sum(m["tris"] for m in r["objects"].values()),
                      "objects": len(r["objects"])}
    stale = ["<->".join(sorted(k)) for k in layers if k not in seen]
    print("@@JSON@@", json.dumps({"name": a.name, "eps": a.eps, "pass": ok, "groups": out, "layers_not_found": stale}, ensure_ascii=False))
    if not ok:
        sys.exit(1)


main()
