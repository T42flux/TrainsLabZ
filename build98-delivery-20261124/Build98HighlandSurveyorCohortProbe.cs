using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

const string Map = "maps/highland-valley-industries-trs22";
const string Bundle = Map + "/surveyor/bundles/852338-100185";
string root = Environment.GetEnvironmentVariable("B98_HIGHLAND_SURVEYOR_COHORT")
    ?? throw new InvalidOperationException("Supply the private Highland editor descriptor review directory.");
using var descriptor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "surveyor-content.review.json")));
var pins = descriptor.RootElement.GetProperty("files").EnumerateArray().ToDictionary(
    row => row.GetProperty("path").GetString()!, row => row.GetProperty("sha256").GetString()!);
foreach (var (name, sha) in pins)
    Require(Hash(File.ReadAllBytes(Path.Combine(root, name))) == sha, "Changed descriptor member " + name);
Require(pins.Count == 82 && !File.Exists(Path.Combine(root, Map, "surveyor-content.json")),
    "The private cohort must retain its complete pins and review-only state.");
var (source, catalog) = SurveyorEditorContent.LoadBundle(Path.Combine(root, Bundle));
Require(source.RouteId == new SurveyorNativeKuid(100184, 852338) && source.SessionId == new SurveyorNativeKuid(100185, 852338),
    "Surveyor bundle changed the two authored KUIDs.");
var route = source.RouteLayers.Layers.Single();
var profile = source.SessionLayers.Layers.Single();
Require(source.RouteLayers.Version == 4 && source.SessionLayers.Version == 4 &&
    route.Slot == 0 && route.Flags == 1 &&
    route.NameBytes.SequenceEqual(Encoding.UTF8.GetBytes("маршрутный слой\0")) &&
    profile.Slot == 128 && profile.Flags == 1 &&
    profile.NameBytes.SequenceEqual(Encoding.UTF8.GetBytes("сессионный слой\0")) &&
    source.SessionLayers.Overrides.Single() is { Slot: 0, Flags: 0 },
    "An original LYR4 row or explicit visibility member differs.");
Require(source.Trains.Records.Count == 0 && source.Trains.EndOffset == 32 && source.Trains.ContainerMember == 12 &&
    source.RouteObjects.Records.Count == 89 && source.SessionObjects.Records.Count == 0 &&
    source.Ground.Sections.Count == 4 && source.Track.RawLinks.Count == 1067 && source.Track.RawKnots.Count == 1149 &&
    source.SessionTrack.RawLinks.Count == 0 && source.SessionTrack.RawKnots.Count == 0,
    "Private Highland input ownership or population changed.");
var files = source.EncodeFiles();
Require(!files.Any(row => Hash(row.Value) != pins[Bundle + "/" + row.Key]),
    "Ordinary native bundle encode changed a pinned raw member.");
Require(files["route/mapfile.obs"].SequenceEqual(File.ReadAllBytes(Path.Combine(root, Map, "surveyor-obs98", "mapfile.obs"))) &&
    files["route/mapfile.bmk"].SequenceEqual(files["source/route/mapfile.bmk"]) &&
    files["session/profile.dat"].SequenceEqual(files["source/session/profile.dat"]),
    "A native bundle member no longer matches its source authority.");
Reject<NotSupportedException>(() => source.RouteLayers.SetFlags(0, 4, true));
Reject<NotSupportedException>(() => source.SessionLayers.Rename(128, Encoding.UTF8.GetBytes("Foreign\0")));
foreach (string name in new[] { "route/mapfile.lyr", "session/profile.lyr", "route/mapfile.trc" })
{
    var changed = files.ToDictionary(row => row.Key, row => (byte[])row.Value.Clone());
    changed[name][^1] ^= 1;
    if (name.EndsWith(".lyr", StringComparison.Ordinal))
        Reject<InvalidDataException>(() => new SurveyorNativeRoute(changed, catalog));
    else Reject<NotSupportedException>(() => new SurveyorNativeRoute(changed, catalog));
}
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, route = source.RouteId.ToString(), profile = source.SessionId.ToString(),
    pins = pins.Count, routeActors = source.RouteObjects.Records.Count, retainedMembers = files.Count,
    assembly = Hash(File.ReadAllBytes(typeof(SurveyorNativeRoute).Assembly.Location)),
}));

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Require(bool valid, string problem)
{
    if (!valid) throw new InvalidDataException(problem);
}
static void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidDataException("Foreign or changed Highland member was accepted.");
}
