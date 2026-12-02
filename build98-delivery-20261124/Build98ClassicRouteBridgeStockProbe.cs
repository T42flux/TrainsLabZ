using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Text.Json;
using TrainzLab.Assets;

string stage = Path.GetFullPath(Environment.GetEnvironmentVariable("BUILD93_PAYLOAD") ?? args[0]);
string assets = Path.Combine(stage, "TrainzResources");
string output = Path.GetFullPath(args[1]);
int Count(string folder, string name, ReadOnlySpan<byte> magic)
{
    byte[] source = File.ReadAllBytes(Path.Combine(folder, name));
    if (!source.AsSpan(0, 4).SequenceEqual(magic))
        throw new InvalidDataException("Unexpected stock bridge format for " + name);
    return BinaryPrimitives.ReadInt32LittleEndian(source.AsSpan(8, 4));
}
var controls = new[] { "usa-city-and-country", "british-midlands", "new-route" }.Select(map =>
{
    string folder = Path.Combine(assets, "maps", map);
    var scene = AssetLoader.Load(assets, map);
    int expected = Count(folder, "bridges2.bin", "TLB2"u8);
    int fallback = Count(folder, "bridges.bin", "TLBR"u8);
    if (scene.Structures is null || scene.Bridges2.Count != expected || scene.LegacyBridges.Count != fallback ||
        (map == "new-route" ? expected != 0 : expected <= 0))
        throw new InvalidDataException("Stock bridge ownership differs for " + map);
    return new { map, expected, fallback, portals = scene.Portals.Count, scene.Structures,
        scene.Bridges2, scene.LegacyBridges, scene.TrackStyles, scene.RoadStyles,
        materialCount = scene.Materials.Count, meshCount = scene.Meshes.Count };
}).ToArray();
File.WriteAllBytes(Path.Combine(output, "bridge-stock.json"), JsonSerializer.SerializeToUtf8Bytes(controls));
Console.WriteLine("Passed all three stock bridge controls");
