// Generated from CRC-checked JA configs by import_surveyor_splines98.py.
#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine;

internal static partial class BridgeGuideGeometry97f11
{
    private static Dictionary<string, T> AppendOriginalBridgePlans98<T>(
        Func<(string key, string carried, float[] offsets, uint flags), T> field, Dictionary<string, T> original)
    {
        (string key, string carried, float[] offsets, uint flags)[] plans =
        [
            ("-12:304", "-1:100834", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:305", "-1:100834", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:306", "-12:220", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:307", "-12:220", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:308", "-1:100834", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:309", "-12:220", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-12:311", "-1:100834", [BitConverter.UInt32BitsToSingle(0x4000a3d7u)], 0u),
            ("-12:312", "-12:220", [BitConverter.UInt32BitsToSingle(0x4000a3d7u)], 0u),
            ("-12:320", "-1:100834", [BitConverter.UInt32BitsToSingle(0x3f8147aeu)], 0u),
            ("-12:321", "-12:220", [BitConverter.UInt32BitsToSingle(0x3f8147aeu)], 0u),
            ("-12:325", "-1:15", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 8u),
            ("-12:367", "-1:100608", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 8u),
            ("-12:368", "-1:100608", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 8u),
            ("-12:369", "-1:15", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 8u),
            ("-1:100397", "-1:100395", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:100589", "-1:100614", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 0u),
            ("-1:101115", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 0u),
            ("-1:101159", "-1:100395", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101160", "-1:100395", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101161", "-1:100395", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101162", "-1:100395", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101165", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101166", "-1:15", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101179", "-1:100673", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101213", "-1:100609", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101214", "-1:100608", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101218", "-1:100609", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:101299", "", [], 0u),
            ("-1:1013", "-1:15", [BitConverter.UInt32BitsToSingle(0x40000000u)], 0u),
            ("-1:1014", "-1:15", [BitConverter.UInt32BitsToSingle(0x40133333u)], 0u),
            ("-1:1023", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:1024", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:1028", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:1029", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 8u),
            ("-1:110000", "-1:15", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("-1:110004", "-1:100834", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 0u),
            ("-1:110005", "-1:110001", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 0u),
            ("-1:13228", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("44482:22010", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 8u),
            ("44482:22011", "-1:15", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 0u),
            ("44482:22012", "-1:15", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 8u),
            ("44482:22014", "-1:15", [BitConverter.UInt32BitsToSingle(0x3c23d70au)], 0u),
            ("44482:22015", "44482:22013", [BitConverter.UInt32BitsToSingle(0xc0200000u), BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("47092:32001", "-1:100395", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("47092:32003", "-1:100395", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("50435:34001", "", [], 0u),
            ("50435:34002", "", [], 0u),
            ("50435:34003", "", [], 0u),
            ("9:50002", "9:50001", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 0u),
            ("9:50004", "9:50003", [BitConverter.UInt32BitsToSingle(0xc0000000u), BitConverter.UInt32BitsToSingle(0x40000000u)], 0u),
        ];
        foreach (var plan in plans)
            original.TryAdd(plan.key, field(plan));
        (string key, string carried, float[] offsets, uint flags)[] rosworth =
        [
            ("5562:38016", "36713:38810", [BitConverter.UInt32BitsToSingle(0xbfe00000u), BitConverter.UInt32BitsToSingle(0x3fe00000u)], 0u),
            ("5562:38018", "36713:38810", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("5562:38020", "36713:38810", [BitConverter.UInt32BitsToSingle(0xbfe00000u), BitConverter.UInt32BitsToSingle(0x3fe00000u)], 0u),
            ("5562:38022", "36713:38810", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("5562:38023", "36713:38814", [BitConverter.UInt32BitsToSingle(0x40200000u)], 0u),
            ("5562:38024", "36713:38810", [BitConverter.UInt32BitsToSingle(0xbfe00000u), BitConverter.UInt32BitsToSingle(0x3fe00000u)], 0u),
        ];
        foreach (var plan in rosworth)
            original.TryAdd(plan.key, field(plan));
        return original;
    }
}
#endif
