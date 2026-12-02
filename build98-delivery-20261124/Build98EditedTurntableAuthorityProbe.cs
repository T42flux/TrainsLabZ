using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

string originalPath = args[0], editedPath = args[1], output = args[2];
byte[] originalBytes = File.ReadAllBytes(originalPath), editedBytes = File.ReadAllBytes(editedPath);
var original = Read(originalBytes);
var edited = Read(editedBytes);
uint[] outlets = [990, 991, 992, 996, 997, 998];
var compare = typeof(TurntableRecord).GetMethod("SameAuthoredTableTrack98", BindingFlags.NonPublic | BindingFlags.Static)!;
bool Same(AuthoredRouteData graph, uint[] sections) => (bool)compare.Invoke(null, [original, graph, sections])!;

var editAt = original.Links[outlets[^1]].Start;
int offset = Enumerable.Range(16, editedBytes.Length - 73).Single(i =>
    editedBytes.AsSpan(i, 4).SequenceEqual("xVkt"u8) &&
    BinaryPrimitives.ReadUInt32LittleEndian(editedBytes.AsSpan(i - 4, 4)) == editAt);
byte[] movedDeck = (byte[])editedBytes.Clone();
// Change one stored bit of an actual deck endpoint. Other data stays exact.
movedDeck[offset + 24] ^= 1;
byte[] changedOutlet = (byte[])editedBytes.Clone();
var leg = edited.Links[outlets[0]];
changedOutlet[leg.RecordOffset + 36] ^= 1;
var checks = new (string Name, bool Passed)[]
{
    ("Original turntable validates", Same(original, outlets)),
    ("Actual edited Northbay save retains its turntable independent of new splines",
        original.Sha256 != edited.Sha256 && Same(edited, outlets)),
    ("A moved deck endpoint refuses the original stop binding", !Same(Read(movedDeck), outlets)),
    ("A changed outlet record refuses the original stop binding", !Same(Read(changedOutlet), outlets)),
    ("A missing outlet refuses the original stop binding", !Same(edited, [..outlets, uint.MaxValue])),
};
bool passed = checks.All(check => check.Passed);
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed, original = original.Sha256, edited = edited.Sha256, changedKnot = editAt,
    assembly = Hash(File.ReadAllBytes(typeof(TurntableRecord).Assembly.Location)),
    checks = checks.Select(check => new { check.Name, check.Passed }),
}, new JsonSerializerOptions { WriteIndented = true }));
foreach (var check in checks) Console.WriteLine((check.Passed ? "PASS " : "FAIL ") + check.Name);
return passed ? 0 : 1;

static AuthoredRouteData Read(byte[] bytes) => AuthoredRouteData.Read(bytes, Hash(bytes));
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
