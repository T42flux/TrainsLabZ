using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class Build98PreparedAuthoredSessionProbe
{
    private const string Map = "miniature-import-yard";
    private const string Route = "971234:200001:0";
    private const string Profile = "971234:200002:0";
    private const string Session = "971234-200002";

    public static int Main(string[] args)
    {
        string stock = Required("B98_AUTHORED_MINIATURE_STOCK");
        string root = Required("B98_AUTHORED_MINIATURE_SOURCE");
        string state = Path.Combine(root, "authored-state");
        string output = args[1];
        bool expectMissing = Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_UNDECLARED") == "1";
        bool expectForeign = Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_FOREIGN_INVENTORY") == "1";
        var checks = new List<object>();
        string? error = null;
        string? view = null;
        void Pass(string name, object facts)
        {
            checks.Add(new { name, facts });
            Console.WriteLine("PASS " + name);
        }

        try
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "authored-source.json")));
            string dat = source.RootElement.GetProperty("datSha256").GetString()!;
            string package = source.RootElement.GetProperty("packaged").GetProperty("hash").GetString()!;
            bool powered = source.RootElement.TryGetProperty("vehicleKuid", out var vehicleKey) &&
                vehicleKey.GetString() == "8123456:193175:2";
            string inventory = Path.Combine(stock, "catalog", "authored_sessions.json");
            string registry = Hash(Path.Combine(stock, "manifest.json"));
            string stockInventory = Hash(inventory);
            view = PreparedRuntimeScenes98.Resolve(stock, state);
            Require(view != stock && Hash(Path.Combine(stock, "manifest.json")) == registry && Hash(inventory) == stockInventory,
                "Startup did not publish the route separately from the existing stock menu catalogues.");
            string mapRoot = Path.Combine(view, "maps", Map);
            Require(File.ReadAllText(Path.Combine(mapRoot, "prepared-runtime-origin98.json")) == package,
                "Published route lost its package identity.");
            var model = new ShellMenuModel(view);
            Require(model.Routes.Single(route => route.Id == Map).SourceIdentity == Route,
                "The normal Routes registry differs from the authored route identity.");
            Pass("Normal startup publishes the independently authored route", new { package, registry, stockInventory });

            string bundle = Path.Combine(mapRoot, "surveyor", "bundles", Session);
            var wire = SurveyorEditorContent.LoadBundle(bundle).Bundle;
            var members = wire.EncodeFiles();
            Require(wire.RouteId.ToString() == Route && wire.SessionId.ToString() == Profile &&
                Hash(members["session/profile.dat"]) == dat && wire.Track.RawLinks.Count == 1 &&
                wire.SessionTrack.RawLinks.Count == 0, "The compiled original-format reader did not preserve the authored route/profile wire identities.");
            Pass("The compiled native editor codec preserves the matched session DAT", new { dat, members = members.Count });

            var row = model.Sessions(Map).SingleOrDefault(row => row.AuthoredProfileId == Session);
            if (expectForeign)
            {
                using var declaration = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapRoot, "route-catalogues.json")));
                var inventoryPin = declaration.RootElement.GetProperty("catalogues").GetProperty("authoredSessions");
                string foreignPath = Path.Combine(mapRoot, "authored", "inventory.json");
                Require(row is null && source.RootElement.GetProperty("foreignInventory").GetBoolean() &&
                    inventoryPin.GetProperty("file").GetString() == "authored/inventory.json" &&
                    inventoryPin.GetProperty("sha256").GetString() == Hash(foreignPath) &&
                    File.ReadAllText(foreignPath).Contains("\"foreign-yard\"", StringComparison.Ordinal),
                    "Expected a published hash-valid foreign inventory with no admitted authored session.");

                var baseline = new ShellMenuModel(stock);
                var siblings = baseline.Routes.Select(route => route.Id).ToArray();
                static object[] Rows(ShellMenuModel menu, string route) => menu.Sessions(route).Select(item =>
                    (object)new { item.Id, item.SourceIdentity, item.AuthoredProfileId, item.State, item.Name }).ToArray();
                foreach (string sibling in siblings)
                    Require(model.Routes.Any(route => route.Id == sibling) &&
                        Rows(model, sibling).SequenceEqual(Rows(baseline, sibling)),
                        "The foreign inventory changed sessions for sibling route " + sibling);
                var playableSiblings = siblings.Where(sibling => baseline.Sessions(sibling).Any(item =>
                    item is { Kind: "authored-profile", State: "playable" })).ToArray();
                Require(playableSiblings.Length > 0, "Isolation control needs a sibling with playable authored sessions.");
                Pass("The foreign inventory loses its own authored session and preserves the healthy siblings",
                    new { siblings, playableSiblings, sessions = model.Sessions(Map).Select(item => item.Id).ToArray() });
            }
            else if (expectMissing)
            {
                Require(row is null, "The undeclared sidecars unexpectedly appeared in Sessions.");
                Pass("Control reproduces the missing route-owned authored Sessions row", new { sessions = model.Sessions(Map).Select(item => item.Id).ToArray() });
            }
            else
            {
                Require(row is { Kind: "authored-profile", State: "playable", SourceIdentity: Profile, Name: "Miniature Yard Inspection" },
                    "The declared authored route/profile is missing from the normal Sessions menu.");
                Pass("Sessions publishes the exact independently authored profile", new { row.Id, row.SourceIdentity, row.Kind, row.State });
                var route = AssetLoader.Load(view, Map, false, state);
                var selected = AuthoredSessionPopulation.Apply(route, Session);
                Require(selected.AuthoredSession is { Kuid: Profile, Id: Session } saved && saved.SourceSha256 == dat &&
                    selected.Consists.Count == (powered ? 1 : 0) && selected.AuthoredObjects.Count == 0,
                    "The ordinary authored population reader admitted a different profile or roster.");
                Pass("Driver population binds the same authored profile DAT digest", new { selected.AuthoredSession.SourceSha256, selected.Track.VertexCount });
                if (powered)
                {
                    var lead = selected.Consists.Single().Vehicles.Single();
                    selected.NativeVehicleInitialInputs!.ValidateScene(selected);
                    var physics = lead.GetType().GetProperty("PreparedPhysics98", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(lead)
                        as VehiclePhysicsSpec;
                    Require(lead.AuthoredSeed is not null && physics is { Traincar: "8123456:193175", Powered: true },
                        "The authored vehicle lost its verified local physics.");
                    Pass("The authoring population carries exact prepared locomotive physics", new { physics!.Traincar, physics.Powered });
                }
                if (Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_UNAUTHENTICATED") == "1")
                {
                    using var evidence = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(state, "authored-driver-evidence.json")));
                    string path = evidence.RootElement.GetProperty("Path").GetString()!;
                    string digest = Hash(path);
                    Require(digest == evidence.RootElement.GetProperty("Digest").GetString(), "Negative control needs the original checkpoint.");
                    var checkpoint = SnapshotStore.Load(path, out string savedError) ??
                        throw new InvalidDataException(savedError);
                    Require(checkpoint.UserSession93?.Base.NativeProfileKuid == Profile &&
                        checkpoint.Native is { EditedDomains93: null, VehicleCount: 0 },
                        "Negative control needs the canonical empty authored overlay checkpoint.");
                    Require(SnapshotStore.ValidateIdentity(checkpoint, selected, out string identityError), identityError);
                    var network = TrackNetwork.CreateSimNetwork(selected);
                    try
                    {
                        _ = NormalSessionCandidateService.Build(selected, network, [], [], checkpoint);
                        throw new InvalidOperationException("The unauthenticated caller unexpectedly restored the native identity ceiling.");
                    }
                    catch (InvalidDataException refused) when (refused.Message == "Saved identity ceiling without saved identities")
                    {
                        Pass("The identical checkpoint refuses a caller with no verified publication",
                            new { digest, refusal = refused.Message, checkpoint.IdentityCeiling });
                    }
                }
            }
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
        }
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
        {
            passed = error is null, expectMissing, expectForeign, view, checks, error,
            assembly = Hash(typeof(AssetLoader).Assembly.Location),
        }, new JsonSerializerOptions { WriteIndented = true }));
        return error is null ? 0 : 1;
    }

    private static string Required(string key)
        => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException("Missing probe setting " + key);

    private static string Hash(string path) => Hash(File.ReadAllBytes(path));
    private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
