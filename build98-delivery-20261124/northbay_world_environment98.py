"""Install the seven exact Northbay GND light keys and CHUMP world origin."""

from hashlib import sha256
import json

payload = patch_path.with_name("northbay-world-environment-original-r529.json").read_bytes()
if sha256(payload).hexdigest() != "b6ffd6711897d791edf7ef7dde3cb6eedb9de20eaffe49fa8ae19f97adaea4fa":
    raise ValueError("Northbay's original environment proof has changed")
author = json.loads(payload)
northbay_key_rows = []
for row in author["words"]:
    northbay_key_rows.append("                new uint[] {" + ", ".join(f"0x{word:08x}u" for word in row) + "},")
keys = "\n".join(northbay_key_rows)
anchor = '''    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Exact compatible Rosworth GND11diurnal bytes at2252'''
edit("NativeWorldEnvironment111.cs", anchor,
    '''    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Original Northbay TS10 GND13, 728 exact diurnal bytes at 628.
''' + f'''        [NorthbayFreeDrive98.MapId] = new({author["latitude"]!r}, new uint[][]
        {{
{keys}
        }}.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray()),
''' + '''        // Exact compatible Rosworth GND11diurnal bytes at2252''')
