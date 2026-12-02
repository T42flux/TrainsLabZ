"""Bind the exact Classic Highland lighting bank to the stock world sampler."""

from hashlib import sha256
import json
import struct

payload = patch_path.with_name("older-highland-world-environment-r625.json").read_bytes()
if sha256(payload).hexdigest() != "429b1ef1a55518a1c04ebefa094bceec6d2eb000f66af326be01d83626993867":
    raise ValueError("Expected the verified Classic Highland environment receipt")
source = json.loads(payload)
packed = b"".join(struct.pack("<26I", *row) for row in source["words"])
if len(packed) != 728 or sha256(packed).hexdigest() != source["keysSha256"]:
    raise ValueError("Original Classic Highland lighting words differ")

keys = "\n".join(
    "            new uint[] {" + ", ".join(f"0x{word:08x}u" for word in row) + "},"
    for row in source["words"]
)
anchor = """    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Original Highland TRS22 GND28 keys at 1272, 112 bytes per row."""
entry = f"""        // Older Highland 946830:100004:0 GND14 lighting bank at byte 396.
        ["highland-valley-industries-legacy"] = new({source['latitude']!r}, new uint[][]
        {{
{keys}
        }}.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray()),
"""
edit("NativeWorldEnvironment111.cs", anchor, anchor.replace("        // Original", entry + "        // Original", 1))
