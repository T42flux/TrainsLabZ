"""Apply saved bridge lane ownership to the existing Classic mesh exporter."""

from pathlib import Path
from types import ModuleType


BASE = Path(__file__).resolve().parents[1] / "TrainsLabZ/tools/content/struct22_build.py"


def load():
    source = BASE.read_text(encoding="utf-8")
    # Each guarded change applies only to the carried-lane selection loop.
    edits = [
        ("        if (r['kc'],r['ku']) not in BRIDGE_TRACK_KUIDS: continue",
         "        if r['ser'] not in explicit_bridge_lanes: continue"),
        ("            for reverse in (False,True):\n                a,b=(br['Y'],br['X']) if reverse else (br['X'],br['Y'])",
         "            for reverse in (False,True):\n"
         "                if explicit_bridge_lanes[r['ser']] != (br['ser'], reverse): continue\n"
         "                a,b=(br['Y'],br['X']) if reverse else (br['X'],br['Y'])"),
        ("                if max(distances) <= config['maxOffset']:\n"
         "                    choices.append((max(distances),br,reverse))\n"
         "        if not choices:continue  # this rail is not carried by a bridge",
         "                choices.append((max(distances),br,reverse))"),
    ]
    for before, after in edits:
        if source.count(before) != 1:
            raise ValueError("The Classic bridge projection source changed")
        source = source.replace(before, after)
    module = ModuleType("struct22_with_explicit_bridge_lanes")
    module.__file__ = str(BASE)
    exec(compile(source, str(BASE), "exec"), module.__dict__)
    return module
