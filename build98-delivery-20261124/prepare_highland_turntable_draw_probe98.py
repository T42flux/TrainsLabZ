"""Add the two-pit draw check to the guarded Highland Driver and cold Resume fixture."""
import argparse
from pathlib import Path

from prepare_r710_classic_drive_checks98 import highland, replace


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("output", type=Path)
args = parser.parse_args()
source = highland()
right = '        if (Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "right") left += half;'
source = replace(source, right, right + '\n        if (Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "center") left += half / 2;')
body = Path(__file__).with_name("ClassicTurntableDrawProbeBody98.cs.txt").read_text(encoding="utf-8-sig")
source = replace(source, "    private static string Hash(string path)", body + "    private static string Hash(string path)")
for owner in ("                if (singleVehicle is null) Drive(restored);", "                if (definition is null) Drive(placed);"):
    source = replace(source, owner, owner + '\n                CheckTurntableDraws(window, scene, output, () =>\n'
                     '                    Call(window, "OnRenderFrame", frame));\n'
                     '                Pass("Both authored turntable pits draw their mounted parts and move only the spinner", new { pits = 2 });')
with args.output.open("x", encoding="utf-8") as stream:
    stream.write(source)
