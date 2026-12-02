using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

string stock = Environment.GetEnvironmentVariable("B98_PROFILE_VEHICLE_STOCK")!;
string fixture = Environment.GetEnvironmentVariable("B98_PROFILE_VEHICLE_FIXTURE")!;
string sandbox = Environment.GetEnvironmentVariable("B98_PROFILE_VEHICLE_STATE")!;
string output = args[^1];
var checks = new List<object>();
string? failure = null;
try
{
    foreach (string choice in new[] { "empty", "populated" })
    {
        string prepared = Path.Combine(fixture, choice);
        string package = Path.Combine(prepared, "scene");
        using var proof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(prepared, "result.json")));
        var ids = proof.RootElement;
        string map = ids.GetProperty("map").GetString()!;
        string profile = ids.GetProperty("profileKuid").GetString()!;
        string session = ids.GetProperty("session").GetString()!;
        string sha = ids.GetProperty("datSha256").GetString()!;
        string state = Path.Combine(sandbox, choice, "UserData");
        Directory.CreateDirectory(state);
        using (var header = File.OpenRead(Path.Combine(package, PreparedRuntimeScenes98.ReceiptName)))
            Require(PreparedRuntimeScenes98.TryQueueFolder(state, header,
                member => File.OpenRead(Path.Combine(package, member)), default), "The sealed scene was refused.");
        string view = PreparedRuntimeScenes98.Resolve(stock, state);
        Require(view != stock, "Ordinary startup did not mount the prepared route.");
        var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
        startup.Invoke(null, [view, state]);
        var menu = new ShellMenuModel(view);
        var entry = menu.Sessions(map).Single(row => row.AuthoredProfileId == session);
        Require(entry.SourceIdentity == profile && entry.State == "playable" &&
            menu.Routes.Single(row => row.Id == map).SourceIdentity == ids.GetProperty("routeKuid").GetString(),
            "The normal menu lost the authored route or session identity.");
        var selected = AuthoredSessionPopulation.Apply(AssetLoader.Load(view, map, false, state), session);
        Require(selected.AuthoredSession?.SourceSha256 == sha, "The compiled profile did not retain the original DAT SHA.");
        var cars = selected.Consists.SelectMany(group => group.Vehicles).ToArray();
        bool hasTrains = choice == "populated";
        int count = hasTrains ? 2 : 0;
        Require(selected.Consists.Count == count && cars.Length == count, "The native population lost or added an authored train.");
        if (hasTrains)
        {
            var installed = ImportedContentInventory98.Read(view, state).Rows;
            Require(installed.Count(row => row.Kind == "traincar" && row.Kuid == "8123456:196461:2") == 1,
                "The ordinary companion startup did not install the single exact traincar.");
            selected.NativeVehicleInitialInputs!.ValidateScene(selected);
            Require(cars.All(car => car.AuthoredSeed is not null && car.GetType().GetProperty("PreparedPhysics98",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(car) is VehiclePhysicsSpec),
                "A native vehicle lost its original placement or exact prepared physics.");
        }
        checks.Add(new { choice, map, profile, sha, title = entry.Name, trains = selected.Consists.Count, vehicles = cars.Length });
    }
}
catch (Exception error)
{
    failure = error.ToString();
    Console.Error.WriteLine(failure);
}
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = failure is null,
    checks,
    failure,
    dllSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))).ToLowerInvariant()
}, new JsonSerializerOptions { WriteIndented = true }));
return failure is null ? 0 : 1;

static void Require(bool condition, string error)
{
    if (!condition) throw new InvalidDataException(error);
}
