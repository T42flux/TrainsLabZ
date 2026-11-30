"""Bind Highland's complete GND28 diurnal rows to the port environment."""

from hashlib import sha256
import json
import struct

payload = patch_path.with_name("highland-world-environment-original-r532.json").read_bytes()
sampler_payload = patch_path.with_name("highland-trs22-environment-sampler-r532.json").read_bytes()
if (sha256(payload).hexdigest(), sha256(sampler_payload).hexdigest()) != (
        "bdab060d7a1ea5f20ea9fe33a1e62f4693d68f414591f14361dfc5e205ff14d3",
        "e46c83dbac0b80d7ad8d90865a7c8185c47fa87cc0e467e4d3c29e4b2c59e274"):
    raise ValueError("Expected the exact Highland GND28 input and original TRS22 sampler evidence")
saved = json.loads(payload)
sampler = json.loads(sampler_payload)
bank = saved["diurnal"]
packed = b"".join(struct.pack("<28I", *row) for row in bank["words"])
if (sha256(packed).hexdigest() != bank["sha256"] or
        sampler["savedReceiptSha256"] != sha256(payload).hexdigest() or
        len(sampler["cases"]) != 24):
    raise ValueError("The original TRS22 sampler receipt does not match the saved environment")
start_phase, = struct.unpack("<f", struct.pack("<I", bank["headerWords"][-1]))
latitude = saved["worldOrigin"]["latitude"]
rows = "\n".join("            new uint[] {" + ", ".join(f"0x{word:08x}u" for word in row) + "},"
                 for row in bank["words"])

edit("NativeWorldEnvironment111.cs",
    "    private sealed record Route(double Latitude, float[][] Keys);",
    """    private sealed record Route(double Latitude, float[][] Keys, double? SavedStartHours = null);

    internal static double? SavedRouteStartHours98(string mapId)
        => Routes.TryGetValue(mapId, out var route) ? route.SavedStartHours : null;""")
anchor = """    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Original Northbay TS10 GND13, 728 exact diurnal bytes at 628."""
edit("NativeWorldEnvironment111.cs", anchor,
    """    private static readonly Dictionary<string, Route> Routes = new(StringComparer.Ordinal)
    {
        // Original Highland TRS22 GND28 keys at 1272, 112 bytes per row.
""" + f"""        [HighlandProfile4Placement98.Map] = new({latitude!r}, new uint[][]
        {{
{rows}
        }}.Select(row => row.Select(BitConverter.UInt32BitsToSingle).ToArray()).ToArray(),
            {(start_phase * 24 + 12) % 24!r}),
""" + """        // Original Northbay TS10 GND13, 728 exact diurnal bytes at 628.""")
edit("NativeWorldEnvironment111.cs",
    "        Vector3 sampledFog = Color(22) * (1f - night);",
    "        Vector3 sampledFog = Color(SurveyorLighting97f11.Channel(3, a.Length)) * (1f - night);")
edit("NativeWorldEnvironment111.cs",
    "        { CloudColor113 = Color(14), SkyColor113 = Color(18) };",
    """        {
            CloudColor113 = Color(SurveyorLighting97f11.Channel(1, a.Length)),
            SkyColor113 = Color(SurveyorLighting97f11.Channel(2, a.Length)),
        };""")

edit("SurveyorLighting97f11.cs",
    "    internal const int RowSize = 26;",
    """    internal const int RowSize = 26;
    internal const int Trs22RowSize = 28;""")
edit("SurveyorLighting97f11.cs",
    """    // Native IColors (ELF 0x7037b0) binds RGB directly to these row offsets.
    internal static int Channel(int selection) => selection switch { 1 => 14, 2 => 18, 3 => 22, 4 => 5, 5 => 1, _ => -1 };""",
    """    // ANG1 IColors at 0x7037b0 and the TRS22 sampler at 0xf27430 read
    // the same first two RGB packets and three final RGBA groups.
    internal static int Channel(int selection, int rowSize) => selection switch
    {
        1 => rowSize - 12, 2 => rowSize - 8, 3 => rowSize - 4,
        4 => 5, 5 => 1, _ => -1,
    };""")
edit("SurveyorLighting97f11.cs",
    """        if (rows.Length is < 1 or > MaxKeys) return false;
        var phases = new HashSet<float>();""",
    """        if (rows.Length is < 1 or > MaxKeys || rows[0] is null) return false;
        int rowSize = rows[0].Length;
        if (rowSize is not (RowSize or Trs22RowSize)) return false;
        var phases = new HashSet<float>();""")
edit("SurveyorLighting97f11.cs",
    "row is not { Length: RowSize } || row.Any(value => !float.IsFinite(value))",
    "row is null || row.Length != rowSize || row.Any(value => !float.IsFinite(value))")
edit("SurveyorLighting97f11.cs", "        var row = new float[RowSize];", "        var row = new float[a.Length];")
edit("SurveyorLighting97f11.cs",
    "        internal bool DialsEnabled => Swatch == 6 || Selected >= 0 && SurveyorLighting97f11.Channel(Swatch) >= 0;",
    """        private int ColorChannel => SurveyorLighting97f11.Channel(Swatch, Keys[0].Length);
        internal bool DialsEnabled => Swatch == 6 || Selected >= 0 && ColorChannel >= 0;""")
edit("SurveyorLighting97f11.cs",
    "            int channel = SurveyorLighting97f11.Channel(Swatch);",
    "            int channel = ColorChannel;")
edit("SurveyorLighting97f11.cs",
    "            row[SurveyorLighting97f11.Channel(Swatch) + component] = value;",
    "            row[ColorChannel + component] = value;")

edit("TrainzLabWindow.Environment.cs",
    """        _environment.SetTimeOfDay(hours, source);
        _environment.SetAuthoredRateIndex(authored ? rateIndex : null);""",
    """        if (!authored && assets.AuthoredSession is null &&
            NativeWorldEnvironment111.SavedRouteStartHours98(assets.MapId) is double savedHours)
        {
            hours = savedHours;
            source = "original route environment clock";
        }
        _environment.SetTimeOfDay(hours, source);
        _environment.SetAuthoredRateIndex(authored ? rateIndex : null);""")
