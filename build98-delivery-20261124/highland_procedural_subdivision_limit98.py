"""Accept the original variable child count beneath a configured Highland split."""

from hashlib import sha256
import json

evidence = patch_path.with_name("highland-trs22-track-part-branches-r532-r2.json").read_bytes()
trace = json.loads(evidence)
if (trace["originalTrs22Sha256"] != "69f02efb9465fac055b5d84415ca622ef0bed295fe2ae0a5674c179ef35e4f41" or
        trace["graphSha256"] != "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50" or
        sha256(evidence).hexdigest() != "6105bfd68da6397e47f4eaad70613215af2a47c866f6a9d86810a746136a787d"):
    raise ValueError("Missing exact Highland native chord-based subdivision evidence")

edit("HighlandProceduralTrackPlan98.cs",
    """                int count = child.Name is "2" ? 2 : child.Name is "4" ? 4 : 0;
                if (count == 0 || child.Value.GetArrayLength() != count) throw new InvalidDataException("Invalid Highland native subdivision count.");
                var parts = child.Value.EnumerateArray().Select(part => ReadSeat(part, sourceLength, depth + 1)).ToArray();""",
    """                // TRS22 0x1650800 rounds a chord-based count and clamps it
                // to the configured subdivision limit at 0x16508be.
                int maximum = child.Name is "2" ? 2 : child.Name is "4" ? 4 : 0;
                int count = child.Value.GetArrayLength();
                if (count < 1 || count > maximum) throw new InvalidDataException("Invalid Highland native subdivision count.");
                var parts = child.Value.EnumerateArray().Select(part => ReadSeat(part, sourceLength, depth + 1)).ToArray();""")
edit("HighlandProceduralTrackPlan98.cs", "                splits.Add(count, parts);",
     "                splits.Add(maximum, parts);")
